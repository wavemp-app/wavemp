import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick, ref } from 'vue'
import { flushPromises, mount } from '@vue/test-utils'
import { fullscreenControlsDuration, useFullscreen } from '../useFullscreen'

type Fullscreen = ReturnType<typeof useFullscreen>

/** Mounts a container with a video and the full screen of it. */
function mountFullscreen(options: { active?: boolean; system?: boolean } = {}) {
    const active = ref(options.active ?? true)
    const changes: boolean[] = []
    let fullscreen!: Fullscreen
    const Host = defineComponent({
        setup() {
            const container = ref<HTMLElement | null>(null)
            const video = ref<HTMLVideoElement | null>(null)
            fullscreen = useFullscreen(container, {
                active: () => active.value,
                video: () => video.value,
                onChange: (shown) => changes.push(shown),
            })
            return () => h('div', { ref: container }, [h('video', { ref: video })])
        },
    })
    const wrapper = mount(Host, { attachTo: document.body })
    const video = wrapper.get('video').element as HTMLVideoElement
    if (options.system) {
        let displaying = false
        Object.assign(video, {
            webkitEnterFullscreen: vi.fn(() => {
                displaying = true
                video.dispatchEvent(new Event('webkitbeginfullscreen'))
            }),
            webkitExitFullscreen: vi.fn(() => {
                displaying = false
                video.dispatchEvent(new Event('webkitendfullscreen'))
            }),
        })
        Object.defineProperty(video, 'webkitDisplayingFullscreen', { get: () => displaying })
    }
    return { wrapper, fullscreen, active, changes, container: wrapper.element as HTMLElement }
}

/** The Fullscreen API of the browser for every element; leave() is the browser leaving it. */
function withFullscreenApi() {
    const shown: Element[] = []
    Object.defineProperty(document, 'fullscreenEnabled', { value: true, configurable: true })
    Object.defineProperty(document, 'fullscreenElement', {
        get: () => shown[0] ?? null,
        configurable: true,
    })
    Object.defineProperty(HTMLElement.prototype, 'requestFullscreen', {
        value(this: HTMLElement) {
            shown.splice(0, shown.length, this)
            return Promise.resolve()
        },
        configurable: true,
    })
    document.exitFullscreen = vi.fn(() => {
        shown.length = 0
        return Promise.resolve()
    })
    return {
        leave() {
            shown.length = 0
            document.dispatchEvent(new Event('fullscreenchange'))
        },
    }
}

beforeEach(() => {
    vi.useFakeTimers()
})

afterEach(() => {
    Reflect.deleteProperty(HTMLElement.prototype, 'requestFullscreen')
    Reflect.deleteProperty(document, 'fullscreenEnabled')
    Reflect.deleteProperty(document, 'fullscreenElement')
    vi.useRealTimers()
    document.body.innerHTML = ''
})

describe('useFullscreen', () => {
    it('shows the container in the own full screen where the browser has none', async () => {
        const { wrapper, fullscreen, changes } = mountFullscreen()

        expect(fullscreen.available.value).toBe(true)
        await expect(fullscreen.enter()).resolves.toBe(true)

        expect(fullscreen.shown.value).toBe('own')
        expect(fullscreen.fullscreen.value).toBe(true)
        expect(changes).toEqual([true])
        wrapper.unmount()
    })

    it('uses the full screen of the browser where it has one', async () => {
        withFullscreenApi()
        const { wrapper, fullscreen, container } = mountFullscreen()

        await fullscreen.enter()

        expect(fullscreen.shown.value).toBe('api')
        expect(document.fullscreenElement).toBe(container)
        wrapper.unmount()
    })

    it('shows the controls for a few seconds after entering and after a tap', async () => {
        const { wrapper, fullscreen } = mountFullscreen()
        fullscreen.revealControls()
        expect(fullscreen.controlsShown.value).toBe(false)

        await fullscreen.enter()
        expect(fullscreen.controlsShown.value).toBe(true)
        vi.advanceTimersByTime(fullscreenControlsDuration - 1)
        expect(fullscreen.controlsShown.value).toBe(true)
        vi.advanceTimersByTime(1)
        expect(fullscreen.controlsShown.value).toBe(false)

        fullscreen.revealControls()
        expect(fullscreen.controlsShown.value).toBe(true)
        vi.advanceTimersByTime(fullscreenControlsDuration / 2)
        // A further tap starts the time anew.
        fullscreen.revealControls()
        vi.advanceTimersByTime(fullscreenControlsDuration - 1)
        expect(fullscreen.controlsShown.value).toBe(true)
        vi.advanceTimersByTime(1)
        expect(fullscreen.controlsShown.value).toBe(false)
        wrapper.unmount()
    })

    it('leaves with Escape before the app takes the key, and shows the controls with others', async () => {
        const { wrapper, fullscreen, changes } = mountFullscreen()
        const appKeys = vi.fn()
        document.addEventListener('keydown', appKeys)
        await fullscreen.enter()
        vi.advanceTimersByTime(fullscreenControlsDuration)

        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'k', bubbles: true }))
        expect(fullscreen.controlsShown.value).toBe(true)
        expect(appKeys).toHaveBeenCalledOnce()

        const escape = new KeyboardEvent('keydown', {
            key: 'Escape',
            bubbles: true,
            cancelable: true,
        })
        document.dispatchEvent(escape)
        await flushPromises()

        expect(escape.defaultPrevented).toBe(true)
        expect(appKeys).toHaveBeenCalledOnce()
        expect(fullscreen.fullscreen.value).toBe(false)
        expect(fullscreen.controlsShown.value).toBe(false)
        expect(changes).toEqual([true, false])

        // Outside the full screen Escape belongs to the app again.
        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
        expect(appKeys).toHaveBeenCalledTimes(2)
        document.removeEventListener('keydown', appKeys)
        wrapper.unmount()
    })

    it('toggles the full screen and never enters while the view is hidden', async () => {
        const { wrapper, fullscreen, active } = mountFullscreen({ active: false })

        await fullscreen.toggle()
        expect(fullscreen.fullscreen.value).toBe(false)

        active.value = true
        await fullscreen.toggle()
        expect(fullscreen.fullscreen.value).toBe(true)
        await fullscreen.toggle()
        expect(fullscreen.fullscreen.value).toBe(false)
        wrapper.unmount()
    })

    it('leaves the full screen when its view is no longer shown', async () => {
        const { wrapper, fullscreen, active, changes } = mountFullscreen()
        await fullscreen.enter()

        active.value = false
        await nextTick()
        await flushPromises()

        expect(fullscreen.fullscreen.value).toBe(false)
        expect(changes).toEqual([true, false])
        wrapper.unmount()
    })

    it('follows the browser when it leaves its full screen by itself', async () => {
        const api = withFullscreenApi()
        const { wrapper, fullscreen, changes } = mountFullscreen()
        await fullscreen.enter()

        api.leave()

        expect(fullscreen.fullscreen.value).toBe(false)
        expect(changes).toEqual([true, false])
        wrapper.unmount()
    })

    it('leaves the full screen when the container closes', async () => {
        withFullscreenApi()
        const { wrapper, fullscreen } = mountFullscreen()
        await fullscreen.enter()

        wrapper.unmount()

        expect(document.exitFullscreen).toHaveBeenCalledOnce()
    })

    it('hands the video to the full screen of the system from the own one (iPhone)', async () => {
        const { wrapper, fullscreen } = mountFullscreen({ system: true })
        expect(fullscreen.systemAvailable.value).toBe(false)

        await fullscreen.enter()
        expect(fullscreen.systemAvailable.value).toBe(true)

        fullscreen.enterSystem()
        expect(fullscreen.shown.value).toBe('own')
        // Escape belongs to the full screen of the system meanwhile.
        document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }))
        await flushPromises()
        expect(fullscreen.fullscreen.value).toBe(true)

        await fullscreen.exit()
        expect(fullscreen.fullscreen.value).toBe(false)
        wrapper.unmount()
    })
})
