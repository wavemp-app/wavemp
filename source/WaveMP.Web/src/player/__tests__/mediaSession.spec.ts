import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
    connectMediaSession,
    keepPlaybackState,
    pauseMediaElement,
    playMediaElement,
    refreshMediaSession,
    updateMediaSession,
    watchMediaElement,
    type MediaSessionHandlers,
    type MediaSessionState,
} from '../mediaSession'

class FakeMetadata {
    title: string
    artist: string
    album: string
    artwork: { src: string; sizes?: string }[]

    constructor(init: {
        title: string
        artist: string
        album: string
        artwork: { src: string; sizes?: string }[]
    }) {
        this.title = init.title
        this.artist = init.artist
        this.album = init.album
        this.artwork = init.artwork
    }
}

function fakeSession() {
    const handlers = new Map<string, MediaSessionActionHandler | null>()
    return {
        handlers,
        metadata: null as FakeMetadata | null,
        playbackState: 'none' as MediaSessionPlaybackState,
        setActionHandler: vi.fn((action: string, handler: MediaSessionActionHandler | null) => {
            if (action === 'stop') {
                throw new TypeError('unsupported')
            }
            handlers.set(action, handler)
        }),
        setPositionState: vi.fn(),
    }
}

/**
 * A media element as WebKit treats it: a pause writes the playback state of the session at once,
 * even on an element that is paused already (then without a pause event), a play once the element
 * starts. The system may start or pause it by itself.
 */
class WebKitElement extends EventTarget {
    paused = true

    constructor(private readonly session: { playbackState: MediaSessionPlaybackState }) {
        super()
    }

    play(): Promise<void> {
        return Promise.resolve().then(() => this.start())
    }

    pause(): void {
        this.session.playbackState = 'paused'
        if (!this.paused) {
            this.paused = true
            this.dispatchEvent(new Event('pause'))
        }
    }

    /** The element starts, on a play or by the system (e.g. at the end of an interruption). */
    start(): void {
        this.session.playbackState = 'playing'
        this.paused = false
        this.dispatchEvent(new Event('play'))
        this.dispatchEvent(new Event('playing'))
    }

    /** The system pauses the element (e.g. the headphones are taken out). */
    pauseBySystem(): void {
        this.session.playbackState = 'paused'
        this.paused = true
        this.dispatchEvent(new Event('pause'))
    }
}

describe('media session', () => {
    beforeEach(() => {
        vi.stubGlobal('MediaMetadata', FakeMetadata)
    })

    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('passes the buttons to the player and removes them again', () => {
        const session = fakeSession()
        const handlers: MediaSessionHandlers = {
            play: vi.fn(),
            pause: vi.fn(),
            stop: vi.fn(),
            previous: vi.fn(),
            next: vi.fn(),
            seekTo: vi.fn(),
        }

        const disconnect = connectMediaSession(handlers, session as unknown as MediaSession)
        session.handlers.get('play')?.({ action: 'play' })
        session.handlers.get('nexttrack')?.({ action: 'nexttrack' })
        session.handlers.get('seekto')?.({ action: 'seekto', seekTime: 12 })
        disconnect()

        expect(handlers.play).toHaveBeenCalledOnce()
        expect(handlers.next).toHaveBeenCalledOnce()
        expect(handlers.seekTo).toHaveBeenCalledWith(12)
        expect([...session.handlers.values()].every((handler) => handler === null)).toBe(true)
    })

    it('offers play, pause, previous, next and seeking, but no skipping by seconds', () => {
        const session = fakeSession()
        const handlers: MediaSessionHandlers = {
            play: vi.fn(),
            pause: vi.fn(),
            stop: vi.fn(),
            previous: vi.fn(),
            next: vi.fn(),
            seekTo: vi.fn(),
        }

        connectMediaSession(handlers, session as unknown as MediaSession)
        session.handlers.get('previoustrack')?.({ action: 'previoustrack' })
        session.handlers.get('pause')?.({ action: 'pause' })
        session.handlers.get('seekto')?.({ action: 'seekto' })

        expect([...session.handlers.keys()]).toEqual([
            'play',
            'pause',
            'previoustrack',
            'nexttrack',
            'seekto',
        ])
        expect(session.handlers.has('seekbackward')).toBe(false)
        expect(session.handlers.has('seekforward')).toBe(false)
        expect(handlers.previous).toHaveBeenCalledOnce()
        expect(handlers.pause).toHaveBeenCalledOnce()
        expect(handlers.seekTo).not.toHaveBeenCalled()
    })

    it('shows a new cover once its sizes are loaded', () => {
        const session = fakeSession()
        const state = { playback: 'playing', title: 'Song', position: 1, duration: 10 } as const

        updateMediaSession(state, session as unknown as MediaSession)
        const without = session.metadata
        updateMediaSession(
            { ...state, artwork: [{ src: 'blob:cover-96', sizes: '96x96' }] },
            session as unknown as MediaSession,
        )

        expect(without?.artwork).toEqual([])
        expect(session.metadata).not.toBe(without)
        expect(session.metadata?.artwork).toEqual([{ src: 'blob:cover-96', sizes: '96x96' }])
    })

    it('does nothing without the API', () => {
        expect(() => connectMediaSession({} as MediaSessionHandlers, null)()).not.toThrow()
        expect(() =>
            updateMediaSession({ playback: 'idle', position: 0, duration: 0 }, null),
        ).not.toThrow()
    })

    it('shows the track, its state and position', () => {
        const session = fakeSession()

        updateMediaSession(
            {
                playback: 'playing',
                title: 'Song',
                artist: 'Band',
                album: 'Album',
                artwork: [
                    { src: 'blob:cover-96', sizes: '96x96' },
                    { src: 'blob:cover-192', sizes: '192x192' },
                    { src: 'blob:cover-300', sizes: '300x300' },
                    { src: 'blob:cover-600', sizes: '600x600' },
                ],
                position: 12,
                duration: 10,
            },
            session as unknown as MediaSession,
        )

        expect(session.playbackState).toBe('playing')
        expect(session.metadata).toMatchObject({
            title: 'Song',
            artist: 'Band',
            album: 'Album',
            artwork: [
                { src: 'blob:cover-96', sizes: '96x96' },
                { src: 'blob:cover-192', sizes: '192x192' },
                { src: 'blob:cover-300', sizes: '300x300' },
                { src: 'blob:cover-600', sizes: '600x600' },
            ],
        })
        expect(session.setPositionState).toHaveBeenCalledWith({
            duration: 10,
            position: 10,
            playbackRate: 1,
        })
    })

    it('keeps the metadata while the track stays and clears it when idle', () => {
        const session = fakeSession()
        const state = { playback: 'paused', title: 'Song', position: 1, duration: 10 } as const

        updateMediaSession(state, session as unknown as MediaSession)
        const first = session.metadata
        updateMediaSession({ ...state, position: 2 }, session as unknown as MediaSession)
        expect(session.metadata).toBe(first)

        updateMediaSession(
            { playback: 'idle', position: 0, duration: 0 },
            session as unknown as MediaSession,
        )
        expect(session.metadata).toBeNull()
        expect(session.playbackState).toBe('none')
    })

    it('shows the state and the metadata again after the full screen of a video', () => {
        const session = fakeSession()
        const state = { playback: 'playing', title: 'Song', position: 1, duration: 10 } as const
        updateMediaSession(state, session as unknown as MediaSession)
        const first = session.metadata
        // The native full screen of the video showed its own state meanwhile.
        session.metadata = new FakeMetadata({ title: 'Video', artist: '', album: '', artwork: [] })
        session.playbackState = 'paused'

        refreshMediaSession(state, session as unknown as MediaSession)

        expect(session.metadata).not.toBe(first)
        expect(session.metadata.title).toBe('Song')
        expect(session.playbackState).toBe('playing')
    })

    describe('with WebKit, which writes the playback state on each play and pause', () => {
        let stop = (): void => undefined

        afterEach(() => {
            stop()
        })

        function keep(playback: () => MediaSessionState['playback']) {
            const session = fakeSession()
            stop = keepPlaybackState(playback, session as unknown as MediaSession)
            const element = new WebKitElement(session)
            return { session, element, media: element as unknown as HTMLMediaElement }
        }

        it('shows playing after the player pauses an element that is paused already', () => {
            const { session, media } = keep(() => 'playing')
            session.playbackState = 'playing'

            pauseMediaElement(media)

            expect(session.playbackState).toBe('playing')
        })

        it('shows paused after an element the player started while it was paused', async () => {
            let playback: MediaSessionState['playback'] = 'playing'
            const { session, media } = keep(() => playback)
            const played = playMediaElement(media)
            // Paused before the element started, e.g. a start within a tap that ends at once.
            playback = 'paused'
            session.playbackState = 'paused'

            await played

            expect(media.paused).toBe(false)
            expect(session.playbackState).toBe('paused')
        })

        it('shows paused after a failed play', async () => {
            const { session, element, media } = keep(() => 'paused')
            element.play = () => {
                session.playbackState = 'playing'
                return Promise.reject(new DOMException('aborted', 'AbortError'))
            }

            await expect(playMediaElement(media)).rejects.toThrow('aborted')

            expect(session.playbackState).toBe('paused')
        })

        it('shows the player after the system starts or pauses a watched element', () => {
            let playback: MediaSessionState['playback'] = 'paused'
            const { session, element } = keep(() => playback)
            watchMediaElement(element)

            element.start()
            expect(session.playbackState).toBe('paused')

            playback = 'playing'
            element.pauseBySystem()
            expect(session.playbackState).toBe('playing')

            playback = 'idle'
            element.start()
            expect(session.playbackState).toBe('none')
        })

        it('stops writing once it is stopped, and for an element once its listeners go', () => {
            const { session, element, media } = keep(() => 'playing')
            const listeners = new AbortController()
            watchMediaElement(element, listeners.signal)

            listeners.abort()
            element.start()
            element.pauseBySystem()
            expect(session.playbackState).toBe('paused')

            stop()
            session.playbackState = 'playing'
            pauseMediaElement(media)
            expect(session.playbackState).toBe('paused')
            expect(keepPlaybackState(() => 'playing', null)).not.toThrow()
        })
    })
})
