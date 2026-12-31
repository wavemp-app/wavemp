import { expect, type Locator, type Page, type Request } from '@playwright/test'

// A screenshot that is kept for checking by eye (attached to the report and opened in the review)
// shows a view only once it has fully loaded. A view that is still loading shows empty lists,
// missing covers or moving indicators that tell nothing about the change under review, and can
// hide a real defect. expectLoadedView waits until the view shows its data, every picture it shows
// has loaded, nothing is loading or busy any more, the indicators lie on their active entries and
// no transition or animation runs. A view that never gets there fails the test with what is
// missing.
//
// The pictures of the API (covers, avatars, pictures of artists) need the session token, so the
// app loads them with fetch and shows them from a blob; until then, and when the server has none,
// the cover shows the placeholder of the theme. So the page tells no cover that is still loading
// from one the server has none for: watchViewLoads records the requests of the page from its start,
// and the view counts as loaded only while none of them is open. A picture whose request failed
// stays a placeholder and fails the wait.
//
// A picture of CSS (a mask or background, e.g. every icon) counts as loaded once the page has its
// response: the resource timing of the page has an entry for its address, or Playwright saw the
// response of a request of the page for it in the open document. The resource timing alone is not
// enough: once the service worker of the app controls the page (it installs and takes over during
// the test), Chromium records no entry for some of the requests that it answers from its cache.

/** What a view shows of the data of the server. */
export interface ViewContent {
    /** What the elements show, named in the message of a view that does not load. */
    readonly name: string
    /** The elements that show it. */
    readonly locator: Locator
    /** How many of them are visible at least; 1 if not given. */
    readonly minimum?: number
    /**
     * Texts that the visible elements show, each as the whole text of one of them; a function
     * gives them anew for every check (e.g. what the server has while other tests change it).
     */
    readonly texts?: readonly string[] | (() => Promise<readonly string[]>)
}

/** What a view that has loaded does not show, e.g. a preview that could not be loaded. */
export interface ViewAbsence {
    readonly name: string
    readonly locator: Locator
}

/**
 * Covers or other pictures that the server has for what the view shows: every element of the
 * selector that the screenshot shows holds a loaded picture, not the placeholder.
 */
export interface ViewPicture {
    readonly name: string
    /** CSS selector of the element of the picture (e.g. a cover part). */
    readonly selector: string
}

export interface LoadedView {
    /** The data the view shows; every entry must be visible. */
    readonly content: readonly ViewContent[]
    readonly absent?: readonly ViewAbsence[]
    readonly pictures?: readonly ViewPicture[]
    /**
     * Brings the page back to the state of the screenshot before every check, where the app may
     * change it while the view loads (e.g. it applies the theme of the profile again).
     */
    readonly prepare?: () => Promise<void>
    /** How long the view may take to load; the timeout of expect if not given. */
    readonly timeout?: number
}

/** The requests of a page that a loaded view no longer waits for, and those that failed. */
interface Loads {
    readonly open: Set<Request>
    readonly failed: string[]
    /** Addresses (without fragment) of the pictures that the open document has a response for. */
    readonly pictures: Set<string>
    /** The document of the page a request belongs to: the number of documents before it. */
    readonly documents: WeakMap<Request, number>
    document: number
}

const watched = new WeakMap<Page, Loads>()

/** Requests for pictures of the API (covers, avatars, pictures of artists and presets). */
const picturePath = /\/(?:cover|own-cover|avatar|picture|online-picture|uploaded-picture|preview)$/

/**
 * Data and pictures the app reads from the API: GET requests of scripts. Media of the player and
 * the connection of the devices (hubs) stay open as long as they run and are not part of a view.
 */
function isViewLoad(request: Request): boolean {
    return (
        request.method() === 'GET' &&
        ['fetch', 'xhr'].includes(request.resourceType()) &&
        new URL(request.url()).pathname.startsWith('/api/')
    )
}

/** The address of a request without its fragment, as the pictures of CSS are compared. */
function withoutFragment(address: string): string {
    const url = new URL(address)
    url.hash = ''
    return url.href
}

/** Whether a request loads a new document into the page (not a navigation inside the app). */
function isDocumentLoad(page: Page, request: Request): boolean {
    try {
        return request.isNavigationRequest() && request.frame() === page.mainFrame()
    } catch {
        // A request without a frame (of a service worker) loads no document.
        return false
    }
}

function pathOf(request: Request): string {
    const url = new URL(request.url())
    return url.pathname + url.search
}

/**
 * Records the requests of the page that a view loads its data and pictures with, from now on.
 * Call it before the page opens the view (page.goto), so expectLoadedView sees every request.
 */
export async function watchViewLoads(page: Page): Promise<void> {
    if (watched.has(page)) {
        return
    }

    const loads: Loads = {
        open: new Set(),
        failed: [],
        pictures: new Set(),
        documents: new WeakMap(),
        document: 0,
    }
    watched.set(page, loads)
    // The resource timing tells which pictures of CSS the page has loaded (unsettledPage); it keeps
    // 250 entries unless told otherwise, fewer than the icons, pictures and requests of a view.
    await page.addInitScript(() => performance.setResourceTimingBufferSize(100_000))
    page.on('request', (request) => {
        if (isDocumentLoad(page, request)) {
            // The pictures of the document before are not loaded in the new one.
            loads.document++
            loads.pictures.clear()
        }
        loads.documents.set(request, loads.document)
        if (isViewLoad(request)) {
            loads.open.add(request)
        }
    })
    page.on('requestfinished', async (request) => {
        if (request.method() === 'GET' && request.resourceType() === 'image') {
            // A response of any status counts, as in the resource timing: the page shows what
            // the server answered, also for a picture it has not.
            const response = await request.response().catch(() => null)
            if (response && loads.documents.get(request) === loads.document) {
                loads.pictures.add(withoutFragment(request.url()))
            }
        }
        if (!loads.open.has(request)) {
            return
        }

        const response = await request.response().catch(() => null)
        // A missing picture (404) is the answer that the server has none: the view shows the
        // placeholder.
        const picture = picturePath.test(new URL(request.url()).pathname)
        if (picture && response && response.status() >= 500) {
            loads.failed.push(`picture ${pathOf(request)} answered ${response.status()}`)
        }
        loads.open.delete(request)
    })
    page.on('requestfailed', (request) => {
        if (!loads.open.delete(request)) {
            return
        }

        if (picturePath.test(new URL(request.url()).pathname)) {
            loads.failed.push(`picture ${pathOf(request)} failed: ${request.failure()?.errorText}`)
        }
    })
}

/** Why the content of the view is not shown yet (Playwright side). */
async function missingContent(view: LoadedView): Promise<string[]> {
    const missing: string[] = []
    for (const content of view.content) {
        const visible = content.locator.filter({ visible: true })
        const count = await visible.count()
        const minimum = content.minimum ?? 1
        if (count < minimum) {
            missing.push(`${content.name}: ${count} of at least ${minimum} shown`)
            continue
        }

        if (content.texts) {
            const texts = typeof content.texts === 'function' ? await content.texts() : content.texts
            // The text of the elements, as a theme that writes it in capitals still has it.
            const shown = (await visible.allTextContents()).map((text) => text.trim())
            const absent = texts.filter((text) => !shown.includes(text))
            if (absent.length > 0) {
                missing.push(`${content.name}: ${absent.join(', ')} not shown`)
            }
        }
    }

    for (const absence of view.absent ?? []) {
        const count = await absence.locator.filter({ visible: true }).count()
        if (count > 0) {
            missing.push(`${absence.name}: ${count} shown`)
        }
    }

    return missing
}

/**
 * Why the open page has not settled yet (page side): the stylesheet of the theme or its fonts
 * still load; an element is busy or shows a loading indicator; a shown picture (an image, or a
 * background or mask picture of CSS) has not loaded; an indicator does not lie on the active entry
 * of its group; a transition or animation runs; or the layout still changes from frame to frame.
 */
function unsettledPage({
    required,
    fetched,
}: {
    /** The pictures the view must show (LoadedView.pictures). */
    readonly required: readonly ViewPicture[]
    /** Addresses of the pictures Playwright saw a response for in the open document. */
    readonly fetched: readonly string[]
}): Promise<string[]> {
    return (async () => {
        const reasons: string[] = []
        const describe = (element: Element, pseudo = '') => {
            const part = element.getAttribute('data-part')
            const item = element.getAttribute('data-item') ?? element.getAttribute('data-field')
            return (
                element.tagName.toLowerCase() +
                (part ? `[data-part=${part}]` : '') +
                (item ? `[${item}]` : '') +
                pseudo
            )
        }

        // The part of an element that is shown: inside the viewport and inside every ancestor
        // that clips its content (a scroll area). Elements outside are not in the screenshot.
        interface Area {
            readonly left: number
            readonly top: number
            readonly right: number
            readonly bottom: number
        }
        const viewport: Area = {
            left: 0,
            top: 0,
            right: window.innerWidth,
            bottom: window.innerHeight,
        }
        const clips = new Map<Element, Area>()
        // The area in which the content of an element can be seen.
        const clipOf = (element: Element | null): Area => {
            if (!element) {
                return viewport
            }
            let area = clips.get(element)
            if (!area) {
                const outer = clipOf(element.parentElement)
                const style = getComputedStyle(element)
                const clipsX = style.display !== 'contents' && style.overflowX !== 'visible'
                const clipsY = style.display !== 'contents' && style.overflowY !== 'visible'
                const box = element.getBoundingClientRect()
                area = {
                    left: clipsX ? Math.max(outer.left, box.left) : outer.left,
                    top: clipsY ? Math.max(outer.top, box.top) : outer.top,
                    right: clipsX ? Math.min(outer.right, box.right) : outer.right,
                    bottom: clipsY ? Math.min(outer.bottom, box.bottom) : outer.bottom,
                }
                clips.set(element, area)
            }
            return area
        }
        const shown = (element: Element) => {
            const box = element.getBoundingClientRect()
            if (box.width === 0 && box.height === 0) {
                return false
            }
            const clip = clipOf(element.parentElement)
            return (
                Math.min(box.right, clip.right) > Math.max(box.left, clip.left) &&
                Math.min(box.bottom, clip.bottom) > Math.max(box.top, clip.top) &&
                getComputedStyle(element).visibility === 'visible'
            )
        }

        const link = document.querySelector<HTMLLinkElement>('link#wavemp-theme')
        if (link && link.sheet?.href !== link.href) {
            reasons.push(`the stylesheet ${link.getAttribute('href')} has not loaded`)
        }
        if (document.fonts.status !== 'loaded') {
            reasons.push('fonts are still loading')
        }

        const elements = [...document.body.querySelectorAll('*')].filter(
            (element) => element.getClientRects().length > 0,
        )
        const inView = elements.filter(shown)

        for (const element of inView) {
            if (element.getAttribute('aria-busy') === 'true') {
                reasons.push(`${describe(element)} is busy`)
            }
            const states = (element.getAttribute('data-state') ?? '').split(/\s+/)
            if (states.includes('loading')) {
                reasons.push(`${describe(element)} is loading`)
            }
            if (element.getAttribute('role') === 'progressbar') {
                reasons.push(`${describe(element)} shows a progress`)
            }
        }

        for (const image of inView.filter((element) => element instanceof HTMLImageElement)) {
            if (!image.complete) {
                reasons.push(`${describe(image)} ${image.currentSrc || image.src} is still loading`)
            } else if (image.naturalWidth === 0) {
                reasons.push(`${describe(image)} ${image.currentSrc || image.src} did not load`)
            }
        }

        for (const picture of required) {
            for (const element of document.querySelectorAll(picture.selector)) {
                if (!shown(element)) {
                    continue
                }
                const image = element.querySelector('img')
                if (!image) {
                    reasons.push(`${picture.name}: ${describe(element)} shows no picture`)
                }
            }
        }

        // Pictures of CSS (backgrounds and masks of the element and its ::before and ::after):
        // the page has loaded each address once the resource timing of the page or Playwright has
        // its response (see the top of this file). Loading the address once more in an image of
        // its own is no check: in WebKit, the masks and backgrounds that share the picture with
        // that image were not painted any more.
        const withoutFragment = (url: URL) => url.href.slice(0, url.href.length - url.hash.length)
        const loaded = new Set([
            ...fetched,
            ...performance
                .getEntriesByType('resource')
                .filter((entry) => (entry as PerformanceResourceTiming).responseEnd > 0)
                .map((entry) => withoutFragment(new URL(entry.name))),
        ])
        const urlPattern = /url\(\s*(?:"([^"]*)"|'([^']*)'|([^)"']*))\s*\)/g
        for (const element of inView) {
            for (const pseudo of ['', '::before', '::after']) {
                const style = getComputedStyle(element, pseudo || null)
                if (pseudo && (style.content === 'none' || style.content === 'normal')) {
                    continue
                }
                const values = [
                    style.backgroundImage,
                    style.getPropertyValue('mask-image'),
                    style.getPropertyValue('-webkit-mask-image'),
                ]
                for (const value of values) {
                    for (const match of value.matchAll(urlPattern)) {
                        const address = match[1] ?? match[2] ?? match[3] ?? ''
                        const url = new URL(address, document.baseURI)
                        const inline = ['data:', 'blob:'].includes(url.protocol)
                        if (inline || loaded.has(withoutFragment(url))) {
                            continue
                        }
                        const of = describe(element, pseudo)
                        reasons.push(`picture ${url.pathname} of ${of} has not loaded`)
                    }
                }
            }
        }

        // The indicator of a group with one active entry lies on it (THEMING.md, "Active element
        // of a group"): the box in its runtime variables is the box of the active entry now, from
        // the inner edge of the border of the group (where the indicator is placed from).
        for (const group of inView) {
            const style = (group as HTMLElement).style
            if (!style?.getPropertyValue('--wmp-indicator-x')) {
                continue
            }
            const active = group.querySelector(
                "[aria-current='page'], [aria-checked='true'], [data-state~='current']",
            )
            const outer = group.getBoundingClientRect()
            const inner = active?.getBoundingClientRect()
            const round = (value: number) => Math.round(value * 100) / 100
            const expected =
                inner && (inner.width > 0 || inner.height > 0)
                    ? [
                          round(inner.left - outer.left - group.clientLeft + group.scrollLeft),
                          round(inner.top - outer.top - group.clientTop + group.scrollTop),
                          round(inner.width),
                          round(inner.height),
                      ]
                    : [0, 0, 0, 0]
            const actual = ['x', 'y', 'width', 'height'].map((name) =>
                parseFloat(style.getPropertyValue(`--wmp-indicator-${name}`)),
            )
            if (actual.some((value, index) => !(Math.abs(value - expected[index]!) <= 0.5))) {
                reasons.push(
                    `the indicator of ${describe(group)} is at ${actual.join(' ')}, ` +
                        `its active entry at ${expected.join(' ')}`,
                )
            }
        }

        for (const animation of document.getAnimations()) {
            const timing = animation.effect?.getComputedTiming()
            const finite = timing?.endTime !== undefined && Number(timing.endTime) !== Infinity
            if (finite && (animation.playState === 'running' || animation.pending)) {
                const effect = animation.effect as KeyframeEffect | null
                const target = effect?.target
                const name =
                    animation instanceof CSSTransition
                        ? `transition of ${animation.transitionProperty}`
                        : animation instanceof CSSAnimation
                          ? `animation ${animation.animationName}`
                          : 'animation'
                const of = target ? ` of ${describe(target, effect?.pseudoElement ?? '')}` : ''
                reasons.push(`${name}${of} still runs`)
            }
        }

        if (reasons.length > 0) {
            return reasons
        }

        // The layout keeps still for a few frames.
        const layout = () =>
            [...document.querySelectorAll('[data-part]')]
                .map((element) => {
                    const box = element.getBoundingClientRect()
                    return `${box.left},${box.top},${box.width},${box.height}`
                })
                .join(' ')
        const frame = () => new Promise((resolve) => requestAnimationFrame(resolve))
        const before = layout()
        for (let frames = 0; frames < 3; frames++) {
            await frame()
            if (layout() !== before) {
                return ['the layout still changes']
            }
        }
        return []
    })()
}

/**
 * Waits until the open page shows the view fully loaded (see the top of this file), before a
 * screenshot that is kept for checking by eye. The page records its requests with watchViewLoads
 * from before it opened the view. Fails with what is missing when the view does not load in time.
 */
export async function expectLoadedView(
    page: Page,
    view: LoadedView,
    context: string,
): Promise<void> {
    const loads = watched.get(page)
    if (!loads) {
        throw new Error('expectLoadedView needs watchViewLoads before the page opens the view.')
    }

    await expect
        .poll(
            async () => {
                const prepared = await view.prepare?.().then(
                    () => null,
                    (error: unknown) => `the page could not be prepared: ${String(error)}`,
                )
                if (prepared) {
                    return [prepared]
                }

                const reasons = [...loads.failed, ...(await missingContent(view))]
                for (const request of loads.open) {
                    reasons.push(`${pathOf(request)} is still loading`)
                }
                if (reasons.length > 0) {
                    return reasons
                }

                // A navigation (the installed app on the iPad starts once more after a change of
                // the theme) destroys the page the check runs in; the next check runs in the new
                // one.
                const unsettled = await page
                    .evaluate(unsettledPage, {
                        required: view.pictures ?? [],
                        fetched: [...loads.pictures],
                    })
                    .catch((error: unknown) => [`the page could not be checked: ${String(error)}`])
                if (unsettled.length > 0 || loads.open.size === 0) {
                    return unsettled
                }

                // A request started while the page was checked.
                return [...loads.open].map((request) => `${pathOf(request)} is still loading`)
            },
            {
                message: `${context}: the view has not loaded before its screenshot`,
                timeout: view.timeout,
            },
        )
        .toEqual([])
}
