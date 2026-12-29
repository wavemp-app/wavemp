import { afterEach, describe, expect, it, vi } from 'vitest'
import {
    apiFullscreenAvailable,
    enterFullscreen,
    enterSystemFullscreen,
    exitFullscreen,
    fullscreenMode,
    isFullscreen,
    shownFullscreen,
    systemFullscreenAvailable,
} from '../fullscreen'

/** A container with a video in the page; enabled: whether the browser has the Fullscreen API. */
function stage(enabled: boolean) {
    const container = document.createElement('div')
    const video = document.createElement('video')
    container.append(video)
    document.body.append(container)
    Object.defineProperty(document, 'fullscreenEnabled', { value: enabled, configurable: true })
    return { container, video }
}

/** The Fullscreen API of a desktop browser, Android or the iPad. */
function withFullscreenApi(container: HTMLElement, refuse = false) {
    let current: Element | null = null
    Object.defineProperty(document, 'fullscreenElement', {
        get: () => current,
        configurable: true,
    })
    container.requestFullscreen = vi.fn(() => {
        if (refuse) {
            return Promise.reject(new TypeError('Permissions check failed'))
        }

        current = container
        return Promise.resolve()
    })
    document.exitFullscreen = vi.fn(() => {
        current = null
        return Promise.resolve()
    })
}

/** The full screen of the system for video elements of Safari on the iPhone. */
function withSystemFullscreen(video: HTMLVideoElement) {
    let displaying = false
    Object.assign(video, {
        webkitEnterFullscreen: vi.fn(() => (displaying = true)),
        webkitExitFullscreen: vi.fn(() => (displaying = false)),
    })
    Object.defineProperty(video, 'webkitDisplayingFullscreen', { get: () => displaying })
}

/** Whether the video is shown in the full screen of the system. */
function systemShown(video: HTMLVideoElement): boolean {
    return (video as unknown as { webkitDisplayingFullscreen: boolean }).webkitDisplayingFullscreen
}

/** The top layer of the page (Popover API), which jsdom does not have. */
function withTopLayer(container: HTMLElement) {
    let open = false
    const show = vi.fn(() => {
        if (!container.hasAttribute('popover')) {
            throw new DOMException('Not a popover', 'NotSupportedError')
        }
        open = true
    })
    const hide = vi.fn(() => {
        open = false
    })
    Object.assign(container, { showPopover: show, hidePopover: hide })
    return { show, hide, isOpen: () => open }
}

afterEach(() => {
    Reflect.deleteProperty(document, 'fullscreenEnabled')
    Reflect.deleteProperty(document, 'fullscreenElement')
    document.body.innerHTML = ''
})

describe('the choice of the full screen', () => {
    it('takes the Fullscreen API where the browser offers it for the element', () => {
        const { container } = stage(true)
        container.requestFullscreen = vi.fn(() => Promise.resolve())

        expect(apiFullscreenAvailable(container)).toBe(true)
        expect(fullscreenMode(container)).toBe('api')
    })

    it('takes the own full screen where the browser has none for the element (iPhone)', () => {
        const { container, video } = stage(false)
        withSystemFullscreen(video)

        expect(apiFullscreenAvailable(container)).toBe(false)
        expect(fullscreenMode(container)).toBe('own')
        expect(systemFullscreenAvailable(video)).toBe(true)
    })

    it('takes the own full screen where the API is switched off or missing', () => {
        const { container } = stage(true)
        Reflect.deleteProperty(container, 'requestFullscreen')
        expect(typeof container.requestFullscreen).not.toBe('function')
        expect(fullscreenMode(container)).toBe('own')

        Object.defineProperty(document, 'fullscreenEnabled', { value: false, configurable: true })
        container.requestFullscreen = vi.fn(() => Promise.resolve())
        expect(fullscreenMode(container)).toBe('own')
    })

    it('knows no full screen of the system without it', () => {
        const { video } = stage(true)

        expect(systemFullscreenAvailable(video)).toBe(false)
        expect(systemFullscreenAvailable(null)).toBe(false)
    })
})

describe('the full screen of the browser', () => {
    it('shows the whole container and leaves it again', async () => {
        const { container, video } = stage(true)
        withFullscreenApi(container)

        await expect(enterFullscreen(container)).resolves.toBe('api')
        expect(shownFullscreen(container, video)).toBe('api')
        expect(isFullscreen(container, video)).toBe(true)

        await exitFullscreen(container, video)
        expect(document.exitFullscreen).toHaveBeenCalledOnce()
        expect(isFullscreen(container, video)).toBe(false)
    })

    it('stays on the page where the browser refuses it', async () => {
        const { container } = stage(true)
        withFullscreenApi(container, true)

        await expect(enterFullscreen(container)).resolves.toBeNull()
        expect(isFullscreen(container)).toBe(false)
    })
})

describe('the own full screen', () => {
    it('lays the container into the top layer and takes it out again', async () => {
        const { container, video } = stage(false)
        const layer = withTopLayer(container)

        await expect(enterFullscreen(container)).resolves.toBe('own')
        expect(container.getAttribute('popover')).toBe('manual')
        expect(layer.isOpen()).toBe(true)
        expect(shownFullscreen(container, video)).toBe('own')

        await exitFullscreen(container, video)
        expect(layer.hide).toHaveBeenCalledOnce()
        expect(layer.isOpen()).toBe(false)
        expect(container.hasAttribute('popover')).toBe(false)
        expect(isFullscreen(container, video)).toBe(false)
    })

    it('also works without a top layer in the browser', async () => {
        const { container } = stage(false)

        await expect(enterFullscreen(container)).resolves.toBe('own')
        expect(container.hasAttribute('popover')).toBe(false)
        expect(isFullscreen(container)).toBe(true)

        await exitFullscreen(container)
        expect(isFullscreen(container)).toBe(false)
    })

    it('is chosen for the video on the iPhone, not the full screen of the system', async () => {
        const { container, video } = stage(false)
        withSystemFullscreen(video)

        await enterFullscreen(container)

        expect(shownFullscreen(container, video)).toBe('own')
        expect(systemShown(video)).toBe(false)
    })

    it('can hand the video to the full screen of the system and leaves both', async () => {
        const { container, video } = stage(false)
        withSystemFullscreen(video)
        await enterFullscreen(container)

        enterSystemFullscreen(video)
        expect(systemShown(video)).toBe(true)

        await exitFullscreen(container, video)
        expect(systemShown(video)).toBe(false)
        expect(isFullscreen(container, video)).toBe(false)
    })

    it('knows a full screen of the system the video went to by itself', () => {
        const { container, video } = stage(false)
        withSystemFullscreen(video)

        enterSystemFullscreen(video)

        expect(shownFullscreen(container, video)).toBe('system')
    })
})
