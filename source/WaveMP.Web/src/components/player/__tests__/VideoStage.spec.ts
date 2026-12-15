import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createWaveMpI18n } from '@/i18n'
import { doubleTapWindow, seekSeriesWindow } from '@/player/videoSeek'
import { shortcutRegistry } from '@/shortcuts/defaults'
import VideoStage from '../VideoStage.vue'

function mountStage(
    props: {
        active?: boolean
        ambient?: boolean
        seekSeconds?: number
        position?: number
        duration?: number
    } = {},
) {
    return mount(VideoStage, {
        props,
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
}

type Wrapper = ReturnType<typeof mountStage>

function ambient(wrapper: Wrapper) {
    return wrapper.get('[data-part="video-ambient"]')
}

function canvasStates(wrapper: Wrapper): (string | undefined)[] {
    return wrapper
        .findAll('[data-part="video-ambient-canvas"]')
        .map((canvas) => canvas.attributes('data-state'))
}

/** Lets the video element of the stage report a picture and whether it plays. */
async function showPicture(wrapper: Wrapper, playing: boolean): Promise<void> {
    const video = wrapper.get('[data-part="video"]').element as HTMLVideoElement
    Object.defineProperty(video, 'readyState', { configurable: true, value: 4 })
    Object.defineProperty(video, 'videoWidth', { configurable: true, value: 1280 })
    Object.defineProperty(video, 'videoHeight', { configurable: true, value: 720 })
    Object.defineProperty(video, 'paused', { configurable: true, value: !playing })
    video.dispatchEvent(new Event(playing ? 'playing' : 'loadeddata'))
    await flushPromises()
}

/** matchMedia that answers the query for reduced motion. */
function preferReducedMotion(reduced: boolean): void {
    vi.stubGlobal(
        'matchMedia',
        (query: string) =>
            ({
                matches: reduced && query.includes('prefers-reduced-motion'),
                addEventListener: () => undefined,
                removeEventListener: () => undefined,
            }) as unknown as MediaQueryList,
    )
}

describe('VideoStage ambient light', () => {
    const drawImage = vi.fn()
    let pixel = new Uint8ClampedArray([40, 80, 160, 255])

    beforeEach(() => {
        drawImage.mockReset()
        pixel = new Uint8ClampedArray([40, 80, 160, 255])
        vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockImplementation(
            () =>
                ({
                    drawImage,
                    getImageData: () => ({ data: pixel }),
                }) as unknown as CanvasRenderingContext2D,
        )
    })

    afterEach(() => {
        vi.restoreAllMocks()
        vi.unstubAllGlobals()
        document.body.innerHTML = ''
    })

    it('lies between the backdrop and the video with two hidden canvases', () => {
        const wrapper = mountStage()

        const parts = wrapper
            .get('[data-part="video-stage"]')
            .element.querySelectorAll(':scope > [data-part]')
        expect([...parts].map((element) => element.getAttribute('data-part'))).toEqual([
            'video-backdrop',
            'video-ambient',
            'video',
            'video-seek',
            'btn-fullscreen',
        ])
        expect(ambient(wrapper).attributes('aria-hidden')).toBe('true')
        expect(ambient(wrapper).attributes('data-state')).toBe('waiting')
        expect(canvasStates(wrapper)).toEqual([undefined, undefined])
    })

    it('draws the playing video and fades the newest picture in', async () => {
        const wrapper = mountStage()

        await showPicture(wrapper, true)

        expect(ambient(wrapper).attributes('data-state')).toBe('running')
        expect(drawImage).toHaveBeenCalledWith(expect.any(HTMLVideoElement), 0, 0, 32, 18)
        expect(canvasStates(wrapper)).toEqual(['current', 'previous'])
        wrapper.unmount()
    })

    it('keeps the last picture while the video is paused or its view is hidden', async () => {
        const wrapper = mountStage()
        await showPicture(wrapper, false)
        expect(ambient(wrapper).attributes('data-state')).toBe('paused')
        expect(drawImage).toHaveBeenCalledTimes(1)

        await wrapper.setProps({ active: false })
        await showPicture(wrapper, true)

        expect(ambient(wrapper).attributes('data-state')).toBe('paused')
        expect(drawImage).toHaveBeenCalledTimes(1)
        wrapper.unmount()
    })

    it('can be switched off by the profile', async () => {
        const wrapper = mountStage({ ambient: false })

        await showPicture(wrapper, true)

        expect(ambient(wrapper).attributes('data-state')).toBe('off')
        expect(drawImage).not.toHaveBeenCalled()

        await wrapper.setProps({ ambient: true })
        expect(ambient(wrapper).attributes('data-state')).toBe('running')
        wrapper.unmount()
    })

    it('shows one static color of the picture for reduced motion', async () => {
        preferReducedMotion(true)
        const wrapper = mountStage()

        await showPicture(wrapper, true)

        expect(ambient(wrapper).attributes('data-state')).toBe('static')
        const element = ambient(wrapper).element as HTMLElement
        expect(element.style.getPropertyValue('--wmp-video-ambient-color')).toBe('rgb(40 80 160)')
        expect(canvasStates(wrapper)).toEqual([undefined, undefined])
        wrapper.unmount()
    })

    it('forgets the pictures of a video when its source changes', async () => {
        const wrapper = mountStage()
        await showPicture(wrapper, true)

        const video = wrapper.get('[data-part="video"]').element as HTMLVideoElement
        Object.defineProperty(video, 'readyState', { configurable: true, value: 0 })
        video.dispatchEvent(new Event('emptied'))
        await flushPromises()

        expect(ambient(wrapper).attributes('data-state')).toBe('waiting')
        expect(canvasStates(wrapper)).toEqual([undefined, undefined])
        wrapper.unmount()
    })
})

describe('VideoStage seeking', () => {
    /** The stage is 400 pixels wide: the left half ends at 200. */
    function layOut(wrapper: Wrapper): void {
        const stage = wrapper.get('[data-part="video-stage"]').element
        vi.spyOn(stage, 'getBoundingClientRect').mockReturnValue({
            left: 0,
            top: 0,
            width: 400,
            height: 225,
            right: 400,
            bottom: 225,
            x: 0,
            y: 0,
            toJSON: () => ({}),
        })
    }

    /** A click with the mouse or a tap at the horizontal point. */
    async function click(wrapper: Wrapper, x: number, times = 1): Promise<void> {
        for (let index = 0; index < times; index++) {
            await wrapper.get('[data-part="video"]').trigger('click', { detail: 1, clientX: x })
        }
    }

    function overlay(wrapper: Wrapper) {
        return wrapper.get('[data-part="video-seek"]')
    }

    function keydown(event: KeyboardEvent): void {
        shortcutRegistry.handle(event)
    }

    beforeEach(() => {
        vi.useFakeTimers()
        document.addEventListener('keydown', keydown)
    })

    afterEach(() => {
        document.removeEventListener('keydown', keydown)
        Reflect.deleteProperty(HTMLElement.prototype, 'requestFullscreen')
        Reflect.deleteProperty(document, 'fullscreenEnabled')
        vi.useRealTimers()
        vi.restoreAllMocks()
        document.body.innerHTML = ''
    })

    it('jumps back with a double click on the left half and forward on the right half', async () => {
        const wrapper = mountStage({ position: 60, duration: 200 })
        layOut(wrapper)

        await click(wrapper, 50, 2)
        expect(overlay(wrapper).attributes()).toMatchObject({
            'data-state': 'active',
            'data-kind': 'backward',
            'data-count': '1',
            role: 'status',
        })
        expect(overlay(wrapper).get('[data-part="label"]').text()).toBe('−10 s')
        expect(overlay(wrapper).get('[data-part="icon"]').attributes('data-icon')).toBe(
            'video-seek-backward',
        )
        vi.advanceTimersByTime(seekSeriesWindow)
        await flushPromises()
        expect(wrapper.emitted('seek')).toEqual([[50]])
        expect(overlay(wrapper).attributes('data-state')).toBe('idle')

        await click(wrapper, 300, 2)
        expect(overlay(wrapper).attributes('data-kind')).toBe('forward')
        expect(overlay(wrapper).get('[data-part="label"]').text()).toBe('+10 s')
        vi.advanceTimersByTime(seekSeriesWindow)
        expect(wrapper.emitted('seek')).toEqual([[50], [70]])
        wrapper.unmount()
    })

    it('adds up further taps with the seconds of the profile and seeks once', async () => {
        const wrapper = mountStage({ position: 100, duration: 200, seekSeconds: 15 })
        layOut(wrapper)

        await click(wrapper, 350, 4)

        expect(overlay(wrapper).get('[data-part="label"]').text()).toBe('+45 s')
        expect(overlay(wrapper).attributes('data-count')).toBe('3')
        expect(wrapper.emitted('seek')).toBeUndefined()
        vi.advanceTimersByTime(seekSeriesWindow)
        expect(wrapper.emitted('seek')).toEqual([[145]])
        wrapper.unmount()
    })

    it('stops at the start and the end of the song', async () => {
        const wrapper = mountStage({ position: 4, duration: 200 })
        layOut(wrapper)

        await click(wrapper, 20, 3)
        expect(overlay(wrapper).attributes('data-state')).toBe('active limit')
        vi.advanceTimersByTime(seekSeriesWindow)
        expect(wrapper.emitted('seek')).toEqual([[0]])

        await wrapper.setProps({ position: 196 })
        await click(wrapper, 380, 2)
        vi.advanceTimersByTime(seekSeriesWindow)
        expect(wrapper.emitted('seek')).toEqual([[0], [200]])
        wrapper.unmount()
    })

    it('opens the full screen only through its button, never with a double click', async () => {
        const request = vi.fn(() => Promise.resolve())
        Object.defineProperty(document, 'fullscreenEnabled', { value: true, configurable: true })
        Object.defineProperty(HTMLElement.prototype, 'requestFullscreen', {
            value: request,
            configurable: true,
        })
        const wrapper = mountStage({ position: 60, duration: 200 })
        layOut(wrapper)

        await click(wrapper, 50, 2)
        await wrapper.get('[data-part="video-stage"]').trigger('dblclick')
        vi.advanceTimersByTime(seekSeriesWindow)
        await flushPromises()
        expect(request).not.toHaveBeenCalled()

        await wrapper.get('[data-part="btn-fullscreen"]').trigger('click')
        await flushPromises()
        expect(request).toHaveBeenCalledOnce()
        expect(wrapper.emitted('seek')).toEqual([[50]])
        wrapper.unmount()
    })

    it('keeps single clicks and the clicks of its buttons without a jump', async () => {
        const wrapper = mountStage({ position: 60, duration: 200 })
        layOut(wrapper)

        await click(wrapper, 50)
        vi.advanceTimersByTime(doubleTapWindow + 1)
        await click(wrapper, 50)
        vi.advanceTimersByTime(seekSeriesWindow)
        await wrapper.get('[data-part="btn-fullscreen"]').trigger('click', { detail: 1 })
        await wrapper.get('[data-part="btn-fullscreen"]').trigger('click', { detail: 1 })

        expect(wrapper.emitted('seek')).toBeUndefined()
        expect(overlay(wrapper).attributes('data-state')).toBe('idle')
        wrapper.unmount()
    })

    it('does not jump while its view is hidden', async () => {
        const wrapper = mountStage({ active: false, position: 60, duration: 200 })
        layOut(wrapper)

        await click(wrapper, 50, 2)
        vi.advanceTimersByTime(seekSeriesWindow)

        expect(wrapper.emitted('seek')).toBeUndefined()
        expect(wrapper.get('[data-part="video"]').attributes('tabindex')).toBe('-1')
        wrapper.unmount()
    })

    it('jumps 5 seconds with the arrows and 10 with J and L while the video has the focus', async () => {
        const wrapper = mountStage({ position: 60, duration: 200, seekSeconds: 15 })
        const video = wrapper.get('[data-part="video"]')
        expect(video.attributes('tabindex')).toBe('0')
        expect(video.attributes('aria-keyshortcuts')).toBe('ArrowLeft ArrowRight J L')
        ;(video.element as HTMLVideoElement).focus()

        await video.trigger('keydown', { key: 'ArrowLeft' })
        await wrapper.setProps({ position: 55 })
        await video.trigger('keydown', { key: 'l' })
        await wrapper.setProps({ position: 65 })
        await video.trigger('keydown', { key: 'j' })
        await video.trigger('keydown', { key: 'ArrowRight' })

        expect(wrapper.emitted('seek')).toEqual([[55], [65], [55], [70]])
        expect(overlay(wrapper).attributes('data-kind')).toBe('forward')
        expect(overlay(wrapper).get('[data-part="label"]').text()).toBe('+5 s')
        wrapper.unmount()
    })

    it('leaves the keys to the rest of the app while the focus is elsewhere', async () => {
        const wrapper = mountStage({ position: 60, duration: 200 })
        const elsewhere = document.createElement('div')
        document.body.append(elsewhere)

        const event = new KeyboardEvent('keydown', { key: 'l', bubbles: true, cancelable: true })
        elsewhere.dispatchEvent(event)
        elsewhere.dispatchEvent(
            new KeyboardEvent('keydown', { key: 'ArrowLeft', bubbles: true, cancelable: true }),
        )

        expect(wrapper.emitted('seek')).toBeUndefined()
        expect(event.defaultPrevented).toBe(false)
        wrapper.unmount()
    })
})
