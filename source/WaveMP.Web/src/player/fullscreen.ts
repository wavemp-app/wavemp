// Full screen for the video and the visualization. Where the browser offers the Fullscreen API for
// the element (desktop, Android), the whole container (with its controls) goes to the full screen
// of the browser. Where it does not (the iPhone has a full screen only for video elements, with
// the controls of the system; the Home Screen app of an iPad has none for elements either), the
// app shows the container in a full screen of its own: in the top layer of the page, above
// everything else and over the whole page, beside the notch and the home indicator. The full
// screen of the system for a video element stays available there as well. Which way a container
// takes is a capability of the browser, so it is decided here, in the client, and nowhere else.

/** The full screen of the browser (Fullscreen API) or the own full screen of the app. */
export type FullscreenMode = 'api' | 'own'

/** How a container is shown in full screen right now; system: its video in the one of Safari. */
export type FullscreenShown = FullscreenMode | 'system'

/** The full screen of a video element in Safari on the iPhone. */
interface WebkitVideo {
    webkitEnterFullscreen?(): void
    webkitExitFullscreen?(): void
    readonly webkitDisplayingFullscreen?: boolean
}

/** The top layer of the page (Popover API); missing in older browsers. */
interface TopLayer {
    showPopover?(): void
    hidePopover?(): void
}

function webkit(video: HTMLVideoElement | null | undefined): WebkitVideo {
    return (video ?? {}) as unknown as WebkitVideo
}

/** The containers shown in the own full screen of the app. */
const ownFullscreen = new WeakSet<HTMLElement>()

/** Whether the browser shows the container in its full screen with the Fullscreen API. */
export function apiFullscreenAvailable(container: HTMLElement): boolean {
    return (
        container.ownerDocument.fullscreenEnabled === true &&
        typeof container.requestFullscreen === 'function'
    )
}

/**
 * How the container goes to full screen: with the Fullscreen API where the browser offers it for
 * the element, otherwise in the own full screen of the app, which every browser can show.
 */
export function fullscreenMode(container: HTMLElement): FullscreenMode {
    return apiFullscreenAvailable(container) ? 'api' : 'own'
}

/** Whether the video element has a full screen of the system with its own controls (iPhone). */
export function systemFullscreenAvailable(video: HTMLVideoElement | null | undefined): boolean {
    return typeof webkit(video).webkitEnterFullscreen === 'function'
}

/** Whether the video is shown in the full screen of the system right now. */
export function systemFullscreenShown(video: HTMLVideoElement | null | undefined): boolean {
    return webkit(video).webkitDisplayingFullscreen === true
}

/** How the container (or its video) is shown in full screen; null while it is not. */
export function shownFullscreen(
    container: HTMLElement,
    video?: HTMLVideoElement | null,
): FullscreenShown | null {
    if (container.ownerDocument.fullscreenElement === container) {
        return 'api'
    }

    if (ownFullscreen.has(container)) {
        return 'own'
    }

    return systemFullscreenShown(video) ? 'system' : null
}

/** Whether the container or its video is shown in full screen. */
export function isFullscreen(container: HTMLElement, video?: HTMLVideoElement | null): boolean {
    return shownFullscreen(container, video) !== null
}

/**
 * Lays the container into the top layer, above every other element of the page, whatever the
 * areas around it transform, filter or clip; the base CSS lets it fill the screen.
 */
function showOwn(container: HTMLElement): void {
    ownFullscreen.add(container)
    const layer = container as TopLayer
    if (typeof layer.showPopover !== 'function') {
        return
    }

    container.setAttribute('popover', 'manual')
    try {
        layer.showPopover()
    } catch {
        // Already shown or not in the document: the base CSS still lays it over the page.
    }
}

function hideOwn(container: HTMLElement): void {
    ownFullscreen.delete(container)
    if (!container.hasAttribute('popover')) {
        return
    }

    const layer = container as TopLayer
    try {
        layer.hidePopover?.()
    } catch {
        // Not shown any more.
    }
    container.removeAttribute('popover')
}

/**
 * Shows the container in full screen, by default the way the browser allows (fullscreenMode); the
 * way it took, or null where the browser refused it (e.g. without a gesture of the user).
 */
export async function enterFullscreen(
    container: HTMLElement,
    mode: FullscreenMode = fullscreenMode(container),
): Promise<FullscreenMode | null> {
    if (mode === 'own') {
        showOwn(container)
        return 'own'
    }

    try {
        await container.requestFullscreen()
        return 'api'
    } catch {
        return null
    }
}

/** Shows the video in the full screen of the system, with its controls (Safari on the iPhone). */
export function enterSystemFullscreen(video: HTMLVideoElement | null | undefined): void {
    webkit(video).webkitEnterFullscreen?.()
}

/** Leaves every full screen of the container and of its video. */
export async function exitFullscreen(
    container: HTMLElement,
    video?: HTMLVideoElement | null,
): Promise<void> {
    if (systemFullscreenShown(video)) {
        webkit(video).webkitExitFullscreen?.()
    }

    hideOwn(container)
    const document = container.ownerDocument
    if (document.fullscreenElement === container) {
        await document.exitFullscreen().catch(() => undefined)
    }
}
