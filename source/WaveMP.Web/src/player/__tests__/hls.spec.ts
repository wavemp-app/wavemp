import { beforeEach, describe, expect, it, vi } from 'vitest'
import {
    browserHlsSupport,
    hlsContentType,
    MediaSourceSlot,
    type HlsAttachment,
    type HlsSupport,
} from '../hls'

/** An hls.js instance of the fake below. */
interface FakeHlsInstance {
    /** The configuration the instance was created with. */
    readonly config: unknown
    readonly handlers: Map<string, (event: string, data: unknown) => void>
    readonly loadSource: ReturnType<typeof vi.fn>
    readonly attachMedia: ReturnType<typeof vi.fn>
    readonly destroy: ReturnType<typeof vi.fn>
}

const fake = vi.hoisted(() => {
    const state = { supported: true, instances: [] as FakeHlsInstance[] }

    /** The src that the media source of an instance gives the element. */
    const objectUrl = 'blob:hls-media-source'

    class Hls {
        static Events = { ERROR: 'hlsError' }
        static isSupported = () => state.supported
        readonly handlers = new Map<string, (event: string, data: unknown) => void>()
        readonly loadSource = vi.fn()
        private media: HTMLMediaElement | null = null

        /** Like hls.js: the element gets the src of the media source, which loads it anew. */
        readonly attachMedia = vi.fn((media: HTMLMediaElement) => {
            this.media = media
            media.setAttribute('src', objectUrl)
            media.load()
        })

        /** Like hls.js: detaches the element and removes the src of its media source if it still has it. */
        readonly destroy = vi.fn(() => {
            const media = this.media
            this.media = null
            if (media?.getAttribute('src') === objectUrl) {
                media.removeAttribute('src')
                media.load()
            }
        })

        constructor(readonly config: unknown) {
            state.instances.push(this)
        }

        on(event: string, handler: (event: string, data: unknown) => void): void {
            this.handlers.set(event, handler)
        }
    }

    return { state, Hls }
})

vi.mock('hls.js', () => ({ default: fake.Hls }))

function media(canPlay = ''): HTMLMediaElement {
    const element = document.createElement('video')
    element.canPlayType = vi.fn(() => canPlay as CanPlayTypeResult)
    element.load = vi.fn()
    return element
}

/** The outcome of a play of the element: like a browser, a load of the element aborts a running play. */
function playing(element: HTMLMediaElement): { aborted: boolean } {
    const outcome = { aborted: false }
    element.load = vi.fn(() => {
        outcome.aborted = true
    })
    return outcome
}

/** A promise that the test resolves. */
function deferred(): { promise: Promise<void>; resolve: () => void } {
    let resolve!: () => void
    const promise = new Promise<void>((done) => {
        resolve = done
    })
    return { promise, resolve }
}

describe('browserHlsSupport', () => {
    beforeEach(() => {
        fake.state.supported = true
        fake.state.instances.length = 0
    })

    it('plays through hls.js where Media Source Extensions exist', async () => {
        const element = media()
        const onError = vi.fn()

        const attachment = await browserHlsSupport.attach(element, '/master.m3u8', onError)

        const hls = fake.state.instances[0]!
        expect(hls.loadSource).toHaveBeenCalledWith('/master.m3u8')
        expect(hls.attachMedia).toHaveBeenCalledWith(element)
        attachment.destroy()
        expect(hls.destroy).toHaveBeenCalledOnce()
    })

    it('turns off the interstitial playback, which would start a paused element again', async () => {
        await browserHlsSupport.attach(media(), '/master.m3u8', vi.fn())

        expect(fake.state.instances[0]!.config).toMatchObject({ enableInterstitialPlayback: false })
    })

    it('reports fatal errors only', async () => {
        const onError = vi.fn()
        await browserHlsSupport.attach(media(), '/master.m3u8', onError)
        const handler = fake.state.instances[0]!.handlers.get('hlsError')!

        handler('hlsError', { fatal: false, details: 'fragLoadError' })
        expect(onError).not.toHaveBeenCalled()
        handler('hlsError', { fatal: true, details: 'manifestLoadError' })
        expect(onError).toHaveBeenCalledOnce()
    })

    it('falls back to native HLS', async () => {
        fake.state.supported = false
        const element = media('maybe')

        const attachment = await browserHlsSupport.attach(element, '/master.m3u8', vi.fn())

        expect(element.canPlayType).toHaveBeenCalledWith(hlsContentType)
        expect(element.getAttribute('src')).toBe('/master.m3u8')
        attachment.destroy()
        expect(element.getAttribute('src')).toBeNull()
    })

    it('fails without any HLS support', async () => {
        fake.state.supported = false

        await expect(browserHlsSupport.attach(media(), '/master.m3u8', vi.fn())).rejects.toThrow()
    })

    it('leaves the element alone when the attachment was aborted during the import of hls.js', async () => {
        const element = media()
        const abort = new AbortController()

        const attaching = browserHlsSupport.attach(element, '/master.m3u8', vi.fn(), abort.signal)
        abort.abort()

        await expect(attaching).rejects.toMatchObject({ name: 'AbortError' })
        expect(fake.state.instances).toHaveLength(0)
        expect(element.getAttribute('src')).toBeNull()
        expect(element.load).not.toHaveBeenCalled()
    })

    it('leaves the element alone with native HLS when the attachment was aborted', async () => {
        fake.state.supported = false
        const element = media('maybe')
        const abort = new AbortController()

        const attaching = browserHlsSupport.attach(element, '/master.m3u8', vi.fn(), abort.signal)
        abort.abort()

        await expect(attaching).rejects.toMatchObject({ name: 'AbortError' })
        expect(element.getAttribute('src')).toBeNull()
    })
})

describe('MediaSourceSlot with hls.js loaded on first use', () => {
    beforeEach(() => {
        fake.state.supported = true
        fake.state.instances.length = 0
    })

    it('keeps a file that was set while the stream before it still attached', async () => {
        // A fresh module graph, so hls.js is imported again and its import waits for the test.
        vi.resetModules()
        const imported = deferred()
        vi.doMock('hls.js', async () => {
            await imported.promise
            return { default: fake.Hls }
        })
        try {
            const hls = await import('../hls')
            const element = media()
            const slot = new hls.MediaSourceSlot(element, hls.browserHlsSupport)
            const onError = vi.fn()

            // The restore of the queue sets the video sound as a stream; before hls.js is loaded, the
            // player starts a song from a file and plays it.
            slot.set('/video-sound.m3u8', true, onError)
            slot.set('/song.mp3', false, onError)
            const play = playing(element)
            imported.resolve()
            await expect(slot.ready()).resolves.toBe(true)
            await vi.dynamicImportSettled()
            await new Promise((resolve) => setTimeout(resolve, 0))

            expect(element.getAttribute('src')).toBe('/song.mp3')
            expect(play.aborted).toBe(false)
            for (const instance of fake.state.instances) {
                expect(instance.attachMedia).not.toHaveBeenCalled()
            }
            expect(onError).not.toHaveBeenCalled()
        } finally {
            vi.doMock('hls.js', () => ({ default: fake.Hls }))
        }
    })
})

/** HLS support whose attachments the tests complete or fail. */
class ControlledHls implements HlsSupport {
    readonly attachments: {
        resolve: (attachment: HlsAttachment) => void
        reject: (error: unknown) => void
        destroy: ReturnType<typeof vi.fn<() => void>>
    }[] = []

    readonly signals: (AbortSignal | undefined)[] = []

    attach(
        _media: HTMLMediaElement,
        _url: string,
        _onFatalError: (error: unknown) => void,
        signal?: AbortSignal,
    ): Promise<HlsAttachment> {
        this.signals.push(signal)
        return new Promise((resolve, reject) => {
            this.attachments.push({ resolve, reject, destroy: vi.fn<() => void>() })
        })
    }

    complete(index: number): void {
        const entry = this.attachments[index]!
        entry.resolve({ destroy: entry.destroy })
    }
}

describe('MediaSourceSlot', () => {
    let element: HTMLMediaElement
    let hls: ControlledHls
    let slot: MediaSourceSlot

    beforeEach(() => {
        element = media()
        element.load = vi.fn()
        hls = new ControlledHls()
        slot = new MediaSourceSlot(element, hls)
    })

    it('is ready at once for a file', async () => {
        slot.set('/song.mp3', false, vi.fn())

        expect(slot.pending).toBe(false)
        await expect(slot.ready()).resolves.toBe(true)
        expect(element.getAttribute('src')).toBe('/song.mp3')
    })

    it('removes the previous file while a stream attaches and is ready once it is attached', async () => {
        slot.set('/song.mp3', false, vi.fn())
        slot.set('/master.m3u8', true, vi.fn())

        expect(element.getAttribute('src')).toBeNull()
        expect(slot.pending).toBe(true)
        const ready = slot.ready()
        hls.complete(0)

        await expect(ready).resolves.toBe(true)
        expect(slot.pending).toBe(false)
    })

    it('is not ready when the stream fails to attach', async () => {
        const onError = vi.fn()
        slot.set('/master.m3u8', true, onError)
        const ready = slot.ready()
        hls.attachments[0]!.reject(new Error('no HLS'))

        await expect(ready).resolves.toBe(false)
        await expect(slot.ready()).resolves.toBe(false)
        expect(onError).toHaveBeenCalledOnce()
    })

    it('waits for the source that replaced the one it waited for', async () => {
        slot.set('/a.m3u8', true, vi.fn())
        const ready = slot.ready()
        slot.set('/b.m3u8', true, vi.fn())
        hls.complete(0)
        let settled = false
        void ready.then(() => {
            settled = true
        })
        await Promise.resolve()
        await Promise.resolve()
        expect(settled).toBe(false)
        expect(hls.attachments[0]!.destroy).toHaveBeenCalledOnce()

        hls.complete(1)

        await expect(ready).resolves.toBe(true)
    })

    it('aborts the attachment of a stream that a newer source replaced', async () => {
        const onError = vi.fn()
        slot.set('/a.m3u8', true, onError)
        slot.set('/song.mp3', false, onError)

        expect(hls.signals[0]!.aborted).toBe(true)
        hls.attachments[0]!.reject(new DOMException('aborted', 'AbortError'))
        await expect(slot.ready()).resolves.toBe(true)
        expect(onError).not.toHaveBeenCalled()
        expect(element.getAttribute('src')).toBe('/song.mp3')
    })

    it('does not abort the attachment of the current stream', async () => {
        slot.set('/a.m3u8', true, vi.fn())
        const ready = slot.ready()
        hls.complete(0)

        await expect(ready).resolves.toBe(true)
        expect(hls.signals[0]!.aborted).toBe(false)
    })
})
