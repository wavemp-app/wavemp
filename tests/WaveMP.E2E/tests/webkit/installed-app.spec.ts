import {
    expect,
    test,
    type APIRequestContext,
    type Cleanup,
    type Page,
    type TestInfo,
} from '../helpers/test'
import { shippedThemeTargets, type ThemeTarget } from '../../screenshots/themes'
import {
    adminHeaders,
    createUser,
    deleteUser,
    findTrackId,
    uniqueSuffix,
} from '../helpers/api'
import {
    expectLoadedView,
    watchViewLoads,
    type LoadedView,
    type ViewContent,
} from '../helpers/loadedView'
import { profileTile } from '../helpers/navigation'
import { savePausedQueue } from '../helpers/player'
import { emptyStorageState } from '../helpers/storage'

// The web app added to the home screen of an iPhone or iPad (display mode standalone), in WebKit
// with the screen of an iPhone and an iPad (projects "webkit-iphone" and "webkit-ipad"), in every
// shipped theme and variant. The shell owns the safe areas: the safe area at the top shows only
// the opaque strip status-bar-backdrop in the theme color, never glass or a translucent background
// of a theme, and the tab bar (bottom-nav) reaches the bottom edge with only its entries above the
// home indicator.
//
// The installed app on iOS has an opaque status bar (apple-mobile-web-app-status-bar-style
// "default"): iOS draws the status bar itself, the page starts below it and has no safe area at
// the top ("opaque" screens below, as high as the screen without the status bar). Apps installed
// before with a translucent status bar keep it until they are added to the home screen again; the
// page then reaches under the status bar ("translucent" screens, as high as the whole screen).
//
// What this spec cannot show: with a translucent status bar, iOS 26 sizes the web view of the app
// short by the status bar and blurs what lies under it. Neither is part of the page, so no test of
// a page sees them (the spec of the first fix only checked the page and passed); the opaque status
// bar avoids both, and the spec checks that the app asks for it. With the opaque status bar, iOS 27
// takes its color from the background color of a fixed element at the top edge of the page that is
// at least a few points high (4px were too few, 6px enough); without one it lays a blur of the page
// under the status bar. So the spec checks that the strip of the shell is such an element in the
// installed app: at least edgeMinimum high and the theme color as its opaque background color, not
// a background image (the strip of the second fix was 0px high and painted the color as an image;
// only the screenshots of scripts/ios-simulators.ps1 showed the blur).
//
// Playwright cannot start WebKit as an installed app with the safe areas of a device, so the spec
// emulates both in the stylesheets the page loads: env(safe-area-inset-*) becomes the insets of the
// device and (display-mode: standalone) matches. It also emulates the launch of an app with a
// translucent status bar, where iOS measures the dynamic viewport (100dvh) too short by the safe
// area at the top until the app is dragged. The service worker is blocked, so every stylesheet
// comes through the route. The screenshots of every screen, theme and variant are kept in the
// folder of the test under test-results and attached to the report, to compare them by eye with
// native apps; each is taken once its view has fully loaded (keepScreenshot).

interface Insets {
    readonly top: number
    readonly right: number
    readonly bottom: number
    readonly left: number
}

interface Screen {
    readonly name: string
    readonly viewport: { readonly width: number; readonly height: number }
    readonly insets: Insets
    /** Below 64rem: the fixed mobile base with the bottom navigation. */
    readonly mobile: boolean
}

/**
 * iPhone 13 and iPad Pro 11, held upright and sideways, with the safe areas of iOS: with the
 * opaque status bar (the viewport ends below it) and with a translucent one (the whole screen).
 */
const screens: Record<string, readonly Screen[]> = {
    'webkit-iphone': [
        {
            name: 'upright opaque',
            viewport: { width: 390, height: 797 },
            insets: { top: 0, right: 0, bottom: 34, left: 0 },
            mobile: true,
        },
        {
            name: 'sideways opaque',
            viewport: { width: 844, height: 390 },
            insets: { top: 0, right: 47, bottom: 21, left: 47 },
            mobile: true,
        },
        {
            name: 'upright translucent',
            viewport: { width: 390, height: 844 },
            insets: { top: 47, right: 0, bottom: 34, left: 0 },
            mobile: true,
        },
        {
            name: 'sideways translucent',
            viewport: { width: 844, height: 390 },
            insets: { top: 0, right: 47, bottom: 21, left: 47 },
            mobile: true,
        },
    ],
    'webkit-ipad': [
        {
            name: 'upright opaque',
            viewport: { width: 834, height: 1170 },
            insets: { top: 0, right: 0, bottom: 20, left: 0 },
            mobile: true,
        },
        {
            name: 'sideways opaque',
            viewport: { width: 1194, height: 810 },
            insets: { top: 0, right: 0, bottom: 20, left: 0 },
            mobile: false,
        },
        {
            name: 'upright translucent',
            viewport: { width: 834, height: 1194 },
            insets: { top: 24, right: 0, bottom: 20, left: 0 },
            mobile: true,
        },
        {
            name: 'sideways translucent',
            viewport: { width: 1194, height: 834 },
            insets: { top: 24, right: 0, bottom: 20, left: 0 },
            mobile: false,
        },
    ],
}

/** The lowest strip at the top edge of the page from which iOS takes the color of its status bar. */
const edgeMinimum = 6

function screensOf(testInfo: TestInfo): readonly Screen[] {
    return screens[testInfo.project.name] ?? []
}

interface Emulation {
    readonly insets: Insets
    /** The page runs as installed app (display mode standalone). */
    readonly standalone: boolean
    /** iOS measures 100dvh too short by the safe area at the top, as at the launch of the app. */
    readonly shortLaunch?: boolean
}

const envPattern =
    /env\(\s*safe-area-inset-(top|right|bottom|left)\s*(?:,[^()]*(?:\([^()]*\)[^()]*)*)?\)/g

/** The stylesheets of the page as the installed app on the device would apply them. */
async function emulate(page: Page, emulation: Emulation): Promise<void> {
    await page.route(/\.css(?:\?.*)?$/, async (route) => {
        const response = await route.fetch()
        let css = (await response.text()).replace(
            envPattern,
            (_, side: keyof Insets) => `${emulation.insets[side]}px`,
        )
        if (emulation.standalone) {
            css = css.replace(/\(\s*display-mode\s*:\s*standalone\s*\)/g, '(min-width: 0px)')
        }
        if (emulation.shortLaunch) {
            css = css.replace(/\b100dvh\b/g, `calc(100dvh - ${emulation.insets.top}px)`)
        }
        await route.fulfill({ response, body: css })
    })
}

// The app may still ask for a stylesheet when a test ends (it applies the theme of the profile
// again when its settings arrive), and closing the page then disposes the response the route of
// emulate is rewriting, which failed a test that had passed. What a page asks for after its test
// is not part of the test.
test.afterEach(async ({ page }) => {
    await page.unrouteAll({ behavior: 'ignoreErrors' })
})

/**
 * Shows a shipped theme and variant on the open page, as the theme setting does. The app applies the
 * theme of the profile again when its settings or the list of uploaded themes arrive, so a test
 * checks the theme the page shows (Layout.theme) where it measures.
 */
async function showTheme(page: Page, target: ThemeTarget): Promise<void> {
    await page.evaluate(async ({ theme, variant }) => {
        const root = document.documentElement
        const link = document.querySelector<HTMLLinkElement>('link#wavemp-theme')!
        const href = `/themes/${theme}/theme.css`
        if (link.getAttribute('href') !== href) {
            const loaded = new Promise<void>((resolve, reject) => {
                link.addEventListener('load', () => resolve(), { once: true })
                link.addEventListener('error', () => reject(new Error(`${href} did not load`)), {
                    once: true,
                })
                // The app may point the link at another stylesheet meanwhile; then the next
                // attempt of the test shows the theme again.
                setTimeout(() => reject(new Error(`${href} did not load in time`)), 10_000)
            })
            link.setAttribute('href', href)
            await loaded
        }
        root.dataset.theme = theme
        root.dataset.themeVariant = variant
    }, target)
}

interface Box {
    readonly top: number
    readonly right: number
    readonly bottom: number
    readonly left: number
}

/** What covers the area of the shell at the top: the strip of the shell, opaque, without effects. */
interface TopArea {
    /** The points of the area at the top whose topmost element is not the strip. */
    readonly coveredBy: readonly string[]
    /** Effects of the strip or of its ancestors that would let something show through it. */
    readonly seeThrough: readonly string[]
    /** The areas of the app (and its open overlays) that reach into the area at the top. */
    readonly areasAbove: readonly string[]
}

interface Layout {
    /** The theme and variant the page shows, and the stylesheet it has for them. */
    readonly theme: {
        readonly theme?: string
        readonly variant?: string
        readonly stylesheet: string | null
    }
    readonly width: number
    readonly height: number
    readonly app: Box
    readonly header: Box
    readonly backdrop: Box & {
        /** The background color, as red, green, blue and alpha from 0 to 255. */
        readonly color: readonly number[]
        readonly image: string
        readonly position: string
    }
    /** The theme color without its transparency, as the background color of the strip shows it. */
    readonly themeColor: readonly number[]
    readonly topArea: TopArea
    readonly bottomNav: (Box & { readonly paddingBottom: number }) | null
    /**
     * The bar at the bottom edge of the screen, in the middle (bottom-nav or transport), or the
     * element that lies there instead.
     */
    readonly atBottomEdge: string
    readonly bottomNavItems: Box | null
    readonly menuButton: Box | null
    readonly transport: Box | null
    /** The highest top edge of the visible areas of the app. */
    readonly areasTop: number
}

/**
 * The layout of the open page. top is the height of the area of the shell at the top the page
 * should have (Screen.insets.top in a browser tab, at least edgeMinimum in the installed app).
 */
async function layoutOf(page: Page, top: number): Promise<Layout> {
    return page.evaluate((top) => {
        const box = (element: Element | null) => {
            if (!element) {
                return null
            }
            const rect = element.getBoundingClientRect()
            return {
                top: rect.top,
                right: rect.right,
                bottom: rect.bottom,
                left: rect.left,
            }
        }
        const visible = (element: Element | null) =>
            element && getComputedStyle(element).display !== 'none' ? element : null
        const describe = (element: Element | null) =>
            element
                ? `${element.tagName.toLowerCase()}[${element.getAttribute('data-part') ?? ''}]`
                : 'nothing'
        const app = document.querySelector("[data-part='app']")!
        const backdrop = document.querySelector("[data-part='status-bar-backdrop']")!
        const bottomNav = visible(app.querySelector(":scope > [data-part='bottom-nav']"))
        const items = bottomNav
            ? [...bottomNav.querySelectorAll("[data-part='bottom-nav-item']")]
            : []
        const shown = (area: Element) => {
            const style = getComputedStyle(area)
            const rect = area.getBoundingClientRect()
            return (
                style.display !== 'none' &&
                style.visibility !== 'hidden' &&
                rect.width > 0 &&
                rect.height > 0
            )
        }
        const areas = [
            ...app.querySelectorAll(
                ':scope > :is(' +
                    "[data-part='header'], [data-part='toolbar'], [data-part='sidebar'], " +
                    "[data-part='content'], [data-part='queue-pane'], [data-part='transport'])",
            ),
        ].filter((area) => visible(area) && getComputedStyle(area).position !== 'fixed')

        // Red, green, blue and alpha of a computed color, from 0 to 255 (rgb() or color(srgb)).
        const channels = (color: string) => {
            const srgb = /color\(srgb ([^)]*)\)/.exec(color)
            const values = (srgb ?? /rgba?\(([^)]*)\)/.exec(color))?.[1]
                ?.split(/[\s,/]+/)
                .filter(Boolean)
                .map(parseFloat) ?? [0, 0, 0, 0]
            const [red = 0, green = 0, blue = 0, alpha = 1] = values
            const scale = srgb ? 255 : 1
            return [red * scale, green * scale, blue * scale, alpha * 255].map(Math.round)
        }

        // (a) Nothing but the opaque strip lies over the area at the top.
        const coveredBy: string[] = []
        const seeThrough: string[] = []
        const areasAbove: string[] = []
        if (top > 0) {
            const xs = [0.5, window.innerWidth / 4, window.innerWidth / 2, window.innerWidth - 0.5]
            const ys = [0.5, top / 2, top - 0.5]
            for (const x of xs) {
                for (const y of ys) {
                    const topmost = document.elementFromPoint(x, y)
                    if (topmost !== backdrop) {
                        coveredBy.push(`${Math.round(x)},${y}: ${describe(topmost)}`)
                    }
                }
            }
            const strip = getComputedStyle(backdrop)
            if (channels(strip.backgroundColor)[3] !== 255) {
                seeThrough.push(`background ${strip.backgroundColor}`)
            }
            for (const [name, value] of [
                ['backdrop-filter', strip.backdropFilter],
                ['-webkit-backdrop-filter', strip.getPropertyValue('-webkit-backdrop-filter')],
                ['filter', strip.filter],
                ['mix-blend-mode', strip.mixBlendMode === 'normal' ? '' : strip.mixBlendMode],
            ]) {
                if (value && value !== 'none') {
                    seeThrough.push(`${name} ${value}`)
                }
            }
            for (let element: Element | null = backdrop; element; element = element.parentElement) {
                const style = getComputedStyle(element)
                if (parseFloat(style.opacity) !== 1) {
                    seeThrough.push(`opacity ${style.opacity} of ${describe(element)}`)
                }
                if (style.filter !== 'none') {
                    seeThrough.push(`filter ${style.filter} of ${describe(element)}`)
                }
            }
            if (strip.visibility !== 'visible') {
                seeThrough.push(`visibility ${strip.visibility}`)
            }
            // Glass and backgrounds of the theme start below the area at the top: every area
            // of the app, also the drawer and the full-screen player while they are open.
            for (const area of app.querySelectorAll(':scope > *')) {
                if (area === backdrop || !shown(area)) {
                    continue
                }
                const areaTop = area.getBoundingClientRect().top
                if (areaTop < top - 0.5) {
                    areasAbove.push(`${describe(area)} at ${areaTop}`)
                }
            }
        }

        const probe = document.createElement('span')
        probe.style.color = getComputedStyle(document.documentElement)
            .getPropertyValue('--wmp-theme-color')
            .trim()
        document.body.append(probe)
        const themeColor = [...channels(getComputedStyle(probe).color).slice(0, 3), 255]
        probe.remove()
        const atBottomEdge = document.elementFromPoint(
            window.innerWidth / 2,
            window.innerHeight - 1,
        )
        return {
            theme: {
                theme: document.documentElement.dataset.theme,
                variant: document.documentElement.dataset.themeVariant,
                stylesheet: document.querySelector('link#wavemp-theme')!.getAttribute('href'),
            },
            width: window.innerWidth,
            height: window.innerHeight,
            app: box(app)!,
            header: box(app.querySelector(":scope > [data-part='header']"))!,
            backdrop: {
                ...box(backdrop)!,
                // iOS takes the color of its status bar from the background color, never from an
                // image.
                color: channels(getComputedStyle(backdrop).backgroundColor),
                image: getComputedStyle(backdrop).backgroundImage,
                position: getComputedStyle(backdrop).position,
            },
            themeColor,
            topArea: { coveredBy, seeThrough, areasAbove },
            bottomNav: bottomNav
                ? {
                      ...box(bottomNav)!,
                      paddingBottom: parseFloat(getComputedStyle(bottomNav).paddingBottom),
                  }
                : null,
            // The bar it belongs to, or what else lies there (a failed check names it).
            atBottomEdge:
                atBottomEdge
                    ?.closest('[data-part="bottom-nav"], [data-part="transport"]')
                    ?.getAttribute('data-part') ?? describe(atBottomEdge),
            bottomNavItems:
                items.length > 0
                    ? {
                          top: box(items[0]!)!.top,
                          bottom: box(items[0]!)!.bottom,
                          left: box(items[0]!)!.left,
                          right: box(items.at(-1)!)!.right,
                      }
                    : null,
            menuButton: box(visible(app.querySelector("[data-part='btn-menu']"))),
            transport: box(visible(app.querySelector(":scope > [data-part='transport']"))),
            areasTop: Math.min(...areas.map((area) => area.getBoundingClientRect().top)),
        }
    }, top)
}

async function openSongs(page: Page): Promise<void> {
    await page.goto('/library/songs')
    await expect(page.locator("[data-part='app'] > [data-part='header']")).toBeVisible()
    await expect(page.locator("[data-part='view']").first()).toBeVisible()
}

/** (a) Only the opaque strip of the shell shows in the area at the top. */
function expectCalmTopArea(layout: Layout, context: string): void {
    expect(layout.topArea, context).toEqual({
        coveredBy: [],
        seeThrough: [],
        areasAbove: [],
    })
}

/**
 * Height of the area of the shell at the top: the safe area at the top, in the installed app at
 * least 0.75rem (the root font size of every theme is 16px), so iOS takes the color of its status
 * bar from the strip.
 */
function shellTop(screen: Screen, standalone: boolean): number {
    return standalone ? Math.max(screen.insets.top, 12) : screen.insets.top
}

/** The app fills the screen and keeps its content out of the safe areas. */
function expectFilledScreen(
    layout: Layout,
    screen: Screen,
    standalone: boolean,
    context: string,
): void {
    const { insets } = screen
    const top = shellTop(screen, standalone)
    expect(layout.app, context).toEqual({
        top: 0,
        right: layout.width,
        bottom: layout.height,
        left: 0,
    })
    expect(layout.areasTop, context).toBeGreaterThanOrEqual(top)
    expect(layout.backdrop, context).toEqual({
        top: 0,
        right: layout.width,
        bottom: top,
        left: 0,
        color: layout.themeColor,
        image: 'none',
        position: 'fixed',
    })
    if (standalone) {
        expect(layout.backdrop.bottom, context).toBeGreaterThanOrEqual(edgeMinimum)
    }
    expectCalmTopArea(layout, context)

    if (screen.mobile) {
        // (b) The tab bar reaches the bottom edge; only its entries keep above the home indicator.
        expect(layout.header.top, context).toBe(top)
        expect(layout.bottomNav, context).not.toBeNull()
        expect(layout.bottomNav!.bottom, context).toBe(layout.height)
        expect(layout.atBottomEdge, context).toBe('bottom-nav')
        expect(layout.bottomNav!.left, context).toBe(0)
        expect(layout.bottomNav!.right, context).toBe(layout.width)
        expect(layout.bottomNav!.paddingBottom, context).toBe(insets.bottom)
        expect(layout.bottomNavItems!.bottom, context).toBeLessThanOrEqual(
            layout.height - insets.bottom,
        )
        expect(layout.bottomNavItems!.left, context).toBeGreaterThanOrEqual(insets.left)
        expect(layout.bottomNavItems!.right, context).toBeLessThanOrEqual(
            layout.width - insets.right,
        )
        expect(layout.header.left, context).toBe(0)
        expect(layout.header.right, context).toBe(layout.width)
        expect(layout.menuButton!.left, context).toBeGreaterThanOrEqual(insets.left)
    } else {
        // The desktop layout belongs to the theme (the transport bar may be at the top); the app
        // reaches the bottom edge (above).
        expect(layout.transport, context).not.toBeNull()
    }
}

/**
 * Shows the drawer and the full-screen player of the mobile layout as their states do (both are
 * open at once only here, to measure them together) and returns the page to its state afterwards.
 * The app sets these states itself whenever it renders the areas again (on a busy machine, for
 * example, when the settings of the profile arrive late), so measure gets reopen, which shows them
 * again, and calls it in every attempt of a measurement.
 */
async function withOverlaysOpen<T>(
    page: Page,
    measure: (reopen: () => Promise<void>) => Promise<T>,
): Promise<T> {
    const swap = (open: boolean) =>
        page.evaluate((open) => {
            const app = document.querySelector("[data-part='app']")!
            const set = (selector: string, from: string, to: string) => {
                const element = app.querySelector(selector)
                if (!element) {
                    return
                }
                const tokens = (element.getAttribute('data-state') ?? '').split(/\s+/)
                const next = tokens.filter((token) => token && token !== from && token !== to)
                if (to) {
                    next.push(to)
                }
                element.setAttribute('data-state', next.join(' '))
            }
            set(
                ":scope > [data-part='sidebar']",
                open ? 'closed' : 'open',
                open ? 'open' : 'closed',
            )
            set(
                ":scope > [data-part='sidebar-backdrop']",
                open ? 'closed' : 'open',
                open ? 'open' : 'closed',
            )
            set(":scope > [data-part='transport']", open ? '' : 'expanded', open ? 'expanded' : '')
        }, open)

    const reopen = () => swap(true)
    await reopen()
    try {
        return await measure(reopen)
    } finally {
        await swap(false)
    }
}

/** Box of a fixed overlay of the shell, or null while it is not shown. */
async function overlayBox(page: Page, selector: string): Promise<Box | null> {
    return page.evaluate((selector) => {
        const element = document.querySelector(selector)
        if (!element || getComputedStyle(element).display === 'none') {
            return null
        }
        const rect = element.getBoundingClientRect()
        return {
            top: rect.top,
            right: rect.right,
            bottom: rect.bottom,
            left: rect.left,
        }
    }, selector)
}

/**
 * How long a measurement of a screen may take until the page shows what it measures, and how long
 * its view may take to load before its screenshot.
 */
const measurementTimeout = 30_000

/**
 * Keeps a screenshot of the open page in the folder of the test and attaches it to the report,
 * once the view has fully loaded: its data, its pictures, nothing loading, indicators and
 * transitions settled (expectLoadedView). The page records its requests (watchViewLoads) from
 * before it opened the view.
 */
async function keepScreenshot(
    page: Page,
    testInfo: TestInfo,
    name: string,
    view: LoadedView,
    context: string,
): Promise<void> {
    await expectLoadedView(page, { timeout: measurementTimeout, ...view }, context)
    const file = `${testInfo.project.name}-${name}`.replace(/\s+/g, '-') + '.png'
    const path = testInfo.outputPath(file)
    await page.screenshot({ path, animations: 'disabled' })
    await testInfo.attach(file, { path, contentType: 'image/png' })
}

/** The page shows the theme and variant (the app may apply the theme of the profile again). */
function themeShown(page: Page, target: ThemeTarget): ViewContent {
    return {
        name: `the theme ${target.theme} ${target.variant}`,
        locator: page.locator(
            `:root[data-theme='${target.theme}'][data-theme-variant='${target.variant}']`,
        ),
    }
}

/** Ids of the albums of the library that have a cover. */
async function albumsWithCover(request: APIRequestContext): Promise<string[]> {
    const headers = await adminHeaders(request)
    const ids: string[] = []
    for (let offset = 0; ; offset += 100) {
        const response = await request.get(`/api/v1/albums?offset=${offset}&limit=100`, {
            headers,
        })
        expect(response.status()).toBe(200)
        const albums = (await response.json()) as {
            items: { id: string; hasCover: boolean }[]
            total: number
        }
        ids.push(...albums.items.filter((album) => album.hasCover).map((album) => album.id))
        if (albums.items.length === 0 || offset + albums.items.length >= albums.total) {
            return ids
        }
    }
}

/**
 * The songs of the library in the theme: the rows of the list, and the cover of every album with a
 * cover whose group the screen shows.
 */
function songsView(page: Page, target: ThemeTarget, albums: readonly string[]): LoadedView {
    return {
        content: [
            themeShown(page, target),
            {
                name: 'the songs of the library',
                locator: page.locator(
                    "[data-part='view'][data-view='library'] [data-part='list-row']",
                ),
            },
        ],
        pictures: albums.map((id) => ({
            name: `the cover of the album ${id}`,
            selector:
                "[data-part='list-group-info']" +
                `:has([data-field='album'] a[href='/library/albums/${id}']) > [data-part='cover']`,
        })),
    }
}

/** Names of the profiles of the profile selection. */
async function profileNames(request: APIRequestContext): Promise<string[]> {
    const response = await request.get('/api/v1/profiles?limit=100')
    expect(response.status()).toBe(200)
    return ((await response.json()).items as { name: string }[]).map((profile) => profile.name)
}

/** Whether the library has a cover for the track. */
async function trackHasCover(request: APIRequestContext, id: string): Promise<boolean> {
    const response = await request.get(`/api/v1/tracks/${id}`, {
        headers: await adminHeaders(request),
    })
    expect(response.status()).toBe(200)
    return ((await response.json()) as { hasCover: boolean }).hasCover
}

interface Strip {
    readonly count: number
    readonly top: number
    readonly height: number
    readonly width: number
    readonly position: string
    readonly image: string
    readonly topmost: boolean
    readonly color: readonly number[]
    readonly themeColor: readonly number[]
    /** The strip is the element the page kept before (window.statusBarStrip). */
    readonly same: boolean
}

/** The strip under the status bar of the open page, or null without one. */
async function stripOf(page: Page): Promise<Strip | null> {
    return page.evaluate(() => {
        const strips = document.querySelectorAll("[data-part='status-bar-backdrop']")
        const backdrop = strips[0]
        if (!backdrop) {
            return null
        }
        // Red, green, blue and alpha of a computed color, from 0 to 255.
        const channels = (color: string) => {
            const srgb = /color\(srgb ([^)]*)\)/.exec(color)
            const values = (srgb ?? /rgba?\(([^)]*)\)/.exec(color))?.[1]
                ?.split(/[\s,/]+/)
                .filter(Boolean)
                .map(parseFloat) ?? [0, 0, 0, 0]
            const [red = 0, green = 0, blue = 0, alpha = 1] = values
            const scale = srgb ? 255 : 1
            return [red * scale, green * scale, blue * scale, alpha * 255].map(Math.round)
        }
        const rect = backdrop.getBoundingClientRect()
        const style = getComputedStyle(backdrop)
        const probe = document.createElement('span')
        probe.style.color = getComputedStyle(document.documentElement)
            .getPropertyValue('--wmp-theme-color')
            .trim()
        document.body.append(probe)
        const themeColor = channels(getComputedStyle(probe).color)
        probe.remove()
        return {
            count: strips.length,
            top: rect.top,
            height: rect.height,
            width: rect.width,
            position: style.position,
            image: style.backgroundImage,
            topmost: document.elementFromPoint(window.innerWidth / 2, 1) === backdrop,
            color: channels(style.backgroundColor),
            themeColor,
            same:
                (window as unknown as { statusBarStrip?: Element | null }).statusBarStrip ===
                backdrop,
        }
    })
}

/** One strip at the top edge, high enough for iOS, with the theme color as opaque background color. */
function expectOpaqueStrip(strip: Strip | null, screen: Screen, context: string): void {
    expect(strip, context).not.toBeNull()
    expect(strip!.count, context).toBe(1)
    expect(strip!.top, context).toBe(0)
    expect(strip!.height, context).toBeGreaterThanOrEqual(edgeMinimum)
    expect(strip!.width, context).toBe(screen.viewport.width)
    expect(strip!.position, context).toBe('fixed')
    expect(strip!.image, context).toBe('none')
    expect(strip!.topmost, context).toBe(true)
    // iOS takes the color of its status bar from the background color.
    expect(strip!.color, context).toEqual([...strip!.themeColor.slice(0, 3), 255])
}

/**
 * Time limit of a test of one screen in one shipped theme and variant. WebKit of the Playwright
 * image draws a frame of a page with glass (backdrop filters) in software: a screenshot of the
 * iPad in Clear Glass took 6 to 12 seconds without load, and its test 22 seconds. Next to two busy
 * loops and the .NET data tests, with two workers, it took up to 96 seconds (all others at most
 * 60).
 */
const themeTestTimeout = 180_000

/**
 * The installed app on a screen in a shipped theme and variant: the shell owns the safe areas, also
 * with the drawer and the full-screen player open. Takes a screenshot of both.
 */
async function ownsTheSafeAreas(
    page: Page,
    request: APIRequestContext,
    testInfo: TestInfo,
    name: string,
    target: ThemeTarget,
): Promise<void> {
    const screen = screensOf(testInfo).find((item) => item.name === name)!
    const top = shellTop(screen, true)
    const songs: LoadedView = {
        ...songsView(page, target, await albumsWithCover(request)),
        // The app may apply the theme of the profile again while the view loads.
        prepare: () => showTheme(page, target),
    }
    await page.setViewportSize(screen.viewport)
    await emulate(page, { insets: screen.insets, standalone: true })
    await watchViewLoads(page)
    await openSongs(page)

    const context = `${screen.name}, ${target.theme} ${target.variant}`
    // The layout counts once it settled: the fonts of the theme may still arrive and its
    // transitions run (the areas take its sizes), and on a busy machine the app may apply the
    // theme of the profile again after the test showed its own (showTheme).
    await expect(async () => {
        await showTheme(page, target)
        const layout = await layoutOf(page, top)
        expect(layout.theme, context).toEqual({
            theme: target.theme,
            variant: target.variant,
            stylesheet: `/themes/${target.theme}/theme.css`,
        })
        expectFilledScreen(layout, screen, true, context)
    }).toPass({ timeout: measurementTimeout })
    await keepScreenshot(
        page,
        testInfo,
        `${screen.name}-${target.theme}-${target.variant}`,
        songs,
        context,
    )

    if (!screen.mobile) {
        return
    }

    await withOverlaysOpen(page, async (reopen) => {
        const overlays = `${context}, drawer and full-screen player open`
        await expect(async () => {
            await reopen()
            expectCalmTopArea(await layoutOf(page, top), overlays)
            for (const selector of [
                "[data-part='app'] > [data-part='sidebar']",
                "[data-part='app'] > [data-part='sidebar-backdrop']",
                "[data-part='app'] > [data-part='transport']",
            ]) {
                const overlay = await overlayBox(page, selector)
                expect(overlay, `${overlays}: ${selector}`).not.toBeNull()
                expect(overlay!.top, `${overlays}: ${selector}`).toBe(top)
                expect(overlay!.bottom, `${overlays}: ${selector}`).toBe(screen.viewport.height)
            }
        }).toPass({ timeout: measurementTimeout })
        const view: LoadedView = {
            ...songs,
            content: [
                ...songs.content,
                {
                    name: 'the open drawer',
                    locator: page.locator(
                        "[data-part='app'] > [data-part='sidebar'][data-state~='open']",
                    ),
                },
                {
                    name: 'the full-screen player',
                    locator: page.locator(
                        "[data-part='app'] > [data-part='transport'][data-state~='expanded']",
                    ),
                },
            ],
            prepare: async () => {
                await showTheme(page, target)
                await reopen()
            },
        }
        await keepScreenshot(
            page,
            testInfo,
            `${screen.name}-player-${target.theme}-${target.variant}`,
            view,
            overlays,
        )
    })
}

/**
 * The outer screen of the folded iPhone Duo as the installed app sees it: the page is narrower
 * than the screen by the column of the status bar beside it, and the display mode is standalone.
 * Returns the size of the page.
 */
async function emulateStatusBarBeside(page: Page): Promise<{ width: number; height: number }> {
    const outer = { width: 382, height: 678 }
    await page.setViewportSize(outer)
    await emulate(page, { insets: { top: 0, right: 0, bottom: 0, left: 0 }, standalone: true })
    await page.addInitScript(() => {
        Object.defineProperty(screen, 'width', { get: () => 466 })
        Object.defineProperty(screen, 'height', { get: () => 678 })
        const matchMedia = window.matchMedia.bind(window)
        // A whole MediaQueryList: the app also listens to changes of the display mode.
        window.matchMedia = (query: string) =>
            /display-mode:\s*standalone/.test(query)
                ? ({
                      matches: true,
                      media: query,
                      onchange: null,
                      addEventListener: () => {},
                      removeEventListener: () => {},
                      addListener: () => {},
                      removeListener: () => {},
                      dispatchEvent: () => false,
                  } as MediaQueryList)
                : matchMedia(query)
    })
    return outer
}

/** What a screenshot shows of the strip beside the page and of the page left of it. */
interface SideSeam {
    /** Color of the strip, as #rrggbb. */
    readonly strip: string
    /** Color of the last column of the page left of the strip, halfway down. */
    readonly edge: string
    /** Largest difference per channel between the strip and the last column of the page. */
    readonly edgeDifference: number
    /** Largest difference per channel between the strip and the last 0.5rem of the page. */
    readonly bandDifference: number
}

/**
 * Measures the strip beside the page (status-bar-side) and the right edge of the profile
 * selection left of it, without the content of the page, at four heights below its top.
 */
async function sideSeamOf(page: Page): Promise<SideSeam> {
    const style = await page.addStyleTag({
        content:
            "[data-part='profile-select'] *, [data-part='profile-select']::before, " +
            "[data-part='profile-select']::after { visibility: hidden !important; }",
    })
    try {
        const shot = await page.screenshot({ animations: 'disabled', caret: 'hide' })
        return await page.evaluate(async (base64) => {
            const strip = document.querySelector("[data-part='status-bar-side']")!
            const rect = strip.getBoundingClientRect()
            const bytes = Uint8Array.from(atob(base64), (char) => char.charCodeAt(0))
            const bitmap = await createImageBitmap(new Blob([bytes], { type: 'image/png' }))
            const canvas = document.createElement('canvas')
            canvas.width = bitmap.width
            canvas.height = bitmap.height
            const context = canvas.getContext('2d', { willReadFrequently: true })!
            context.drawImage(bitmap, 0, 0)
            const data = context.getImageData(0, 0, bitmap.width, bitmap.height).data
            const scale = bitmap.width / window.innerWidth
            const at = (x: number, y: number) => {
                const index = (y * bitmap.width + x) * 4
                return [data[index]!, data[index + 1]!, data[index + 2]!]
            }
            const difference = (a: number[], b: number[]) =>
                Math.max(...a.map((channel, index) => Math.abs(channel - b[index]!)))
            const hex = (color: number[]) =>
                `#${color.map((channel) => channel.toString(16).padStart(2, '0')).join('')}`
            const stripX = Math.round(((rect.left + rect.right) / 2) * scale)
            const edgeX = Math.round(rect.left * scale) - 1
            const bandX = Math.round((rect.left - 8) * scale)
            let edgeDifference = 0
            let bandDifference = 0
            let stripColor = [0, 0, 0]
            let edgeColor = [0, 0, 0]
            for (const share of [0.3, 0.5, 0.7, 0.9]) {
                const y = Math.round(window.innerHeight * share * scale)
                const stripAt = at(stripX, y)
                edgeDifference = Math.max(edgeDifference, difference(stripAt, at(edgeX, y)))
                for (let x = bandX; x <= edgeX; x++) {
                    bandDifference = Math.max(bandDifference, difference(stripAt, at(x, y)))
                }
                if (share === 0.5) {
                    stripColor = stripAt
                    edgeColor = at(edgeX, y)
                }
            }
            return { strip: hex(stripColor), edge: hex(edgeColor), edgeDifference, bandDifference }
        }, shot.toString('base64'))
    } finally {
        await style.evaluate((element) => (element as Element).remove())
    }
}

test.describe('installed app on the home screen', () => {
    test.use({ serviceWorkers: 'block' })

    test.beforeEach(({}, testInfo) => {
        test.skip(screensOf(testInfo).length === 0, 'WebKit with an iPhone or iPad')
    })

    test('asks iOS for an opaque status bar in the theme color and a standalone app', async ({
        page,
        request,
    }) => {
        await page.goto('/library/songs')
        await expect(page.locator('meta[name="viewport"]')).toHaveAttribute(
            'content',
            /viewport-fit=cover/,
        )
        // black-translucent let iOS 26 size the web view short and blur the status bar.
        await expect(
            page.locator('meta[name="apple-mobile-web-app-status-bar-style"]'),
        ).toHaveAttribute('content', 'default')
        const themeColor = await page.evaluate(() =>
            getComputedStyle(document.documentElement).getPropertyValue('--wmp-theme-color').trim(),
        )
        await expect(page.locator('meta[name="theme-color"]')).toHaveAttribute(
            'content',
            themeColor,
        )

        const href = await page.locator('link[rel="manifest"]').getAttribute('href')
        expect(href).not.toBeNull()
        const manifest = (await (await request.get(href!)).json()) as {
            display?: string
        }
        expect(manifest.display).toBe('standalone')
    })

    // One test per screen, theme and variant, each on a page of its own with a time limit of its
    // own (themeTestTimeout). One page that showed every theme one after another ran out of 240 seconds next to busy
    // loops on every core, and the drawer and the full-screen player it closed after a theme were
    // still closing when it measured the next one: WebKit draws a frame of a page with glass
    // (backdrop filters) in software, which took seconds per frame, so the fade of 250 ms of the
    // backdrop of the drawer lasted 4 to 9 seconds without load, 17 to 20 seconds next to three
    // busy loops and in a full run under load longer than the 30 seconds of a measurement (Clear
    // Glass dark after light: the backdrop still covered the bottom navigation). The tests of a
    // screen run one after another in one worker (heavy group).
    for (const name of [
        'upright opaque',
        'sideways opaque',
        'upright translucent',
        'sideways translucent',
    ]) {
        test.describe(`owns the safe areas ${name}`, () => {
            test.describe.configure({ mode: 'default' })

            for (const target of shippedThemeTargets()) {
                test(`in ${target.name} ${target.variant}`, async ({
                    page,
                    request,
                }, testInfo) => {
                    test.setTimeout(themeTestTimeout)
                    await ownsTheSafeAreas(page, request, testInfo, name, target)
                })
            }
        })
    }

    test('reaches the bottom edge when iOS measures the screen too short at launch', async ({
        page,
    }, testInfo) => {
        for (const screen of screensOf(testInfo).filter((item) => item.insets.top > 0)) {
            await page.setViewportSize(screen.viewport)
            await page.unrouteAll()
            await emulate(page, {
                insets: screen.insets,
                standalone: true,
                shortLaunch: true,
            })
            await openSongs(page)

            await expect(async () => {
                expectFilledScreen(
                    await layoutOf(page, shellTop(screen, true)),
                    screen,
                    true,
                    screen.name,
                )
            }).toPass()
        }
    })

    test('keeps the page of a browser tab as high as its viewport', async ({ page }, testInfo) => {
        const [screen] = screensOf(testInfo)
        const tab = {
            ...screen!,
            insets: { top: 0, right: 0, bottom: 0, left: 0 },
        }
        await page.setViewportSize(tab.viewport)
        await emulate(page, { insets: tab.insets, standalone: false })
        await openSongs(page)

        await expect(async () => {
            expectFilledScreen(await layoutOf(page, 0), tab, false, 'browser tab')
        }).toPass()
        expect(
            await page.evaluate(() =>
                getComputedStyle(document.documentElement)
                    .getPropertyValue('--wmp-app-height')
                    .trim(),
            ),
        ).toBe('100dvh')
    })

    // Selecting another profile ends the session of the device, which the other tests share
    // (storageState): this test starts on a device of its own.
    test.describe('on a device of its own', () => {
        test.use({ storageState: emptyStorageState })

        test('keeps one strip in the theme color from the profile selection into the app', async ({
            page,
            request,
            cleanup,
        }, testInfo) => {
            const screen = screensOf(testInfo).find((item) => item.name === 'upright opaque')!
            const user = await createUser(request, `Status Bar ${uniqueSuffix()}`)
            cleanup(() => deleteUser(request, user.id))
            const token = (
                await (
                    await request.post('/api/v1/sessions', { data: { profileId: user.id } })
                ).json()
            ).token as string
            const settings = await request.patch('/api/v1/me/settings', {
                data: { theme: { id: 'daylight', appearance: 'Light' } },
                headers: { Authorization: `Bearer ${token}` },
            })
            expect(settings.ok(), await settings.text()).toBe(true)

            await page.setViewportSize(screen.viewport)
            await emulate(page, { insets: screen.insets, standalone: true })
            await page.goto('/profiles')
            await expect(page.locator("main[data-part='profile-select']")).toBeVisible()
            await expect(async () => {
                expectOpaqueStrip(await stripOf(page), screen, 'profile selection')
            }).toPass()

            // iOS on the iPad kept the blur under the status bar when the strip of the profile
            // selection was replaced by another one in the app: the page keeps one strip.
            await page.evaluate(() => {
                const strip = document.querySelector("[data-part='status-bar-backdrop']")
                ;(window as unknown as { statusBarStrip?: Element | null }).statusBarStrip =
                    strip
            })
            await profileTile(page, user.name).click()
            await expect(page.locator("[data-part='app'] > [data-part='header']")).toBeVisible()
            await expect(page.locator(':root')).toHaveAttribute('data-theme', 'daylight')
            await expect(async () => {
                const strip = await stripOf(page)
                expectOpaqueStrip(strip, screen, 'app')
                expect(strip!.same).toBe(true)
            }).toPass()
        })
    })

    // On the outer screen of the folded iPhone Duo the status bar is a column right of the page:
    // iOS narrows the page from 466 to 382 points, reports no safe area for it and paints the column
    // in the background color of a strip along the right edge, else in the color of whatever lies
    // there (white beside the dark header of Midnight).
    test('paints a status bar beside the page in the theme color', async ({ page }) => {
        const outer = await emulateStatusBarBeside(page)
        await openSongs(page)
        await expect(page.locator(':root')).toHaveAttribute('data-status-bar-side', 'right')

        await expect(async () => {
            const side = await page.evaluate(() => {
                const strip = document.querySelector<HTMLElement>("[data-part='status-bar-side']")!
                const rect = strip.getBoundingClientRect()
                const probe = document.createElement('span')
                probe.style.color = getComputedStyle(document.documentElement)
                    .getPropertyValue('--wmp-theme-color')
                    .trim()
                document.body.append(probe)
                const themeColor = getComputedStyle(probe).color
                probe.remove()
                const profile = document
                    .querySelector("[data-part='header'] > [data-part='btn-profile']")!
                    .getBoundingClientRect()
                return {
                    left: rect.left,
                    right: rect.right,
                    top: rect.top,
                    bottom: rect.bottom,
                    color: getComputedStyle(strip).backgroundColor,
                    image: getComputedStyle(strip).backgroundImage,
                    themeColor,
                    topmost: [10, 300, 670].every(
                        (y) => document.elementFromPoint(window.innerWidth - 2, y) === strip,
                    ),
                    profileRight: profile.right,
                }
            })
            expect(side.right).toBe(outer.width)
            expect(side.right - side.left).toBeGreaterThanOrEqual(6)
            expect(side.top).toBe(0)
            expect(side.bottom).toBe(outer.height)
            expect(side.image).toBe('none')
            expect(side.topmost).toBe(true)
            expect(parseColor(side.color)).toEqual([
                ...parseColor(side.themeColor).slice(0, 3),
                255,
            ])
            // The areas reach under the strip, their content stays beside it.
            expect(side.profileRight).toBeLessThanOrEqual(side.left)
        }).toPass()
    })

    // The profile selection has no header and no areas of its own along the right edge: its page
    // fades in from the color of the strip at the side, as it does below the strip at the top.
    test.describe('beside the profile selection', () => {
        test.use({ storageState: emptyStorageState })

        for (const target of shippedThemeTargets().filter((item) =>
            ['midnight', 'daylight'].includes(item.theme),
        )) {
            test(`lets the profile selection continue a status bar beside it in ${target.name}`, async ({
                page,
            }) => {
                await emulateStatusBarBeside(page)
                await page.goto('/profiles')
                await expect(page.locator(':root')).toHaveAttribute('data-status-bar-side', 'right')
                await expect(page.locator("[data-part='profile-tile']").first()).toBeVisible()
                await expect(async () => {
                    await showTheme(page, target)
                    const seam = await sideSeamOf(page)
                    const described =
                        `${target.theme} ${target.variant}: strip ${seam.strip}, ` +
                        `right edge of the page ${seam.edge}`
                    expect(seam.edgeDifference, `${described}, last column`).toBeLessThanOrEqual(
                        seamTolerance,
                    )
                    expect(seam.bandDifference, `${described}, last 0.5rem`).toBeLessThanOrEqual(
                        edgeTolerance,
                    )
                }).toPass({ timeout: measurementTimeout })
            })
        }
    })

    test('has no strip at the side while the status bar is above the page', async ({
        page,
    }, testInfo) => {
        const screen = screensOf(testInfo).find((item) => item.name === 'upright opaque')!
        await page.setViewportSize(screen.viewport)
        await emulate(page, { insets: screen.insets, standalone: true })
        await openSongs(page)
        await expect(page.locator(':root')).not.toHaveAttribute('data-status-bar-side', /.*/)
        await expect(page.locator("[data-part='status-bar-side']")).toBeHidden()
    })
})

// The status bar and the bar at the top of the app are one surface (THEMING.md, "Status bar and
// header"): iOS paints the opaque status bar of the installed app in the plain color of the strip
// status-bar-backdrop, directly on top of the area at the top of the app (the header, or the area
// a desktop layout puts there). The test compares the pixels a screenshot shows: the strip with
// the top row of that area and with its top 0.5rem (no edge, highlight line or gloss right under
// the status bar), and the background of its upper half without its content and its pseudo
// elements (no band of another color under the status bar, as the light top of a glossy black
// header made it). It changes the theme and the variant the way a profile does, on the settings
// page without a reload, and checks each shipped theme and variant right after the change.

/** Largest difference per channel between the strip and the top row of the area at the top. */
const seamTolerance = 2
/** Largest difference per channel between the strip and the top 0.5rem of that area. */
const edgeTolerance = 6
/** Largest difference per channel between the strip and the background of its upper half. */
const bandTolerance = 24

/** What a screenshot shows of the strip and of the area right below it, in device pixels. */
interface Seam {
    /** The part of the area at the top. */
    readonly area: string | null
    /** Color of the strip, as #rrggbb. */
    readonly strip: string
    /** Color of the top row of the area. */
    readonly top: string
    readonly topDifference: number
    readonly edgeDifference: number
    readonly bandDifference: number
}

/** Hex of red, green and blue. */
function hex(color: readonly number[]): string {
    return `#${color
        .slice(0, 3)
        .map((channel) => channel.toString(16).padStart(2, '0'))
        .join('')}`
}

/**
 * Measures the strip and the area at the top in two screenshots: without the content of the area
 * (its decorations stay) and without its pseudo elements as well (its background only), at five
 * points across the width. kept names content of the area that belongs to its background and
 * stays in the first screenshot (the blurred artwork of the full-screen player). The area is a
 * child of app, or the page of the profile selection, which lies behind the strip as well: its
 * top counts from the lower edge of the strip.
 */
async function seamOf(page: Page, kept?: string): Promise<Seam> {
    const probe = await page.evaluate(() => {
        const strip = document.querySelector("[data-part='status-bar-backdrop']")!
        const app = document.querySelector("[data-part='app']")
        const bottom = strip.getBoundingClientRect().bottom
        let area = document.elementFromPoint(window.innerWidth / 2, bottom + 0.5)
        while (
            area &&
            area.parentElement !== app &&
            area.getAttribute('data-part') !== 'profile-select'
        ) {
            area = area.parentElement
        }
        area?.setAttribute('data-seam-probe', '')
        const rect = area?.getBoundingClientRect()
        return {
            area: area?.getAttribute('data-part') ?? null,
            stripBottom: bottom,
            top: Math.max(rect?.top ?? bottom, bottom),
            bottom: rect?.bottom ?? bottom,
            width: window.innerWidth,
        }
    })
    const hide = (css: string) => page.addStyleTag({ content: css })
    // Only the rows the measurement reads, from the strip down to the middle of the area (or its
    // top 0.5rem): two shots of the whole screen of an iPad took up to 30 seconds on a busy machine,
    // as long as the measurement of a theme may take.
    const clip = {
        x: 0,
        y: 0,
        width: probe.width,
        height: Math.min(
            Math.ceil(Math.max((probe.top + probe.bottom) / 2, probe.top + 8)) + 1,
            page.viewportSize()!.height,
        ),
    }
    try {
        const content = kept ? `*:not(${kept}, ${kept} *)` : '*'
        await hide(`[data-seam-probe] ${content} { visibility: hidden !important; }`)
        const decorated = await page.screenshot({ animations: 'disabled', caret: 'hide', clip })
        await hide(
            '[data-seam-probe]::before, [data-seam-probe]::after { visibility: hidden !important; }',
        )
        const bare = await page.screenshot({ animations: 'disabled', caret: 'hide', clip })
        const pixels = await page.evaluate(
            async ({ images, probe }) => {
                const read = async (base64: string) => {
                    const bytes = Uint8Array.from(atob(base64), (char) => char.charCodeAt(0))
                    const bitmap = await createImageBitmap(new Blob([bytes], { type: 'image/png' }))
                    const canvas = document.createElement('canvas')
                    canvas.width = bitmap.width
                    canvas.height = bitmap.height
                    const context = canvas.getContext('2d', { willReadFrequently: true })!
                    context.drawImage(bitmap, 0, 0)
                    const data = context.getImageData(0, 0, bitmap.width, bitmap.height)
                    return {
                        scale: bitmap.width / probe.width,
                        at: (x: number, y: number) => {
                            const index = (y * data.width + x) * 4
                            return [data.data[index]!, data.data[index + 1]!, data.data[index + 2]!]
                        },
                    }
                }
                const decorated = await read(images[0]!)
                const bare = await read(images[1]!)
                const scale = decorated.scale
                const top = Math.round(probe.top * scale)
                const middle = Math.round(((probe.top + probe.bottom) / 2) * scale)
                const edge = top + Math.round(8 * scale)
                const difference = (a: number[], b: number[]) =>
                    Math.max(...a.map((channel, index) => Math.abs(channel - b[index]!)))
                let topDifference = 0
                let edgeDifference = 0
                let bandDifference = 0
                let strip = [0, 0, 0]
                let topColor = [0, 0, 0]
                for (const share of [0.1, 0.25, 0.5, 0.75, 0.9]) {
                    const x = Math.round(probe.width * share * scale)
                    // The middle row of the strip, where nothing of the area can reach.
                    const stripColor = decorated.at(x, Math.floor((probe.stripBottom * scale) / 2))
                    topDifference = Math.max(
                        topDifference,
                        difference(stripColor, decorated.at(x, top)),
                    )
                    for (let y = top; y < edge; y++) {
                        edgeDifference = Math.max(
                            edgeDifference,
                            difference(stripColor, decorated.at(x, y)),
                        )
                    }
                    for (let y = top; y <= middle; y++) {
                        bandDifference = Math.max(
                            bandDifference,
                            difference(stripColor, bare.at(x, y)),
                        )
                    }
                    if (share === 0.5) {
                        strip = stripColor
                        topColor = decorated.at(x, top)
                    }
                }
                return { strip, topColor, topDifference, edgeDifference, bandDifference }
            },
            { images: [decorated.toString('base64'), bare.toString('base64')], probe },
        )
        return {
            area: probe.area,
            strip: hex(pixels.strip),
            top: hex(pixels.topColor),
            topDifference: pixels.topDifference,
            edgeDifference: pixels.edgeDifference,
            bandDifference: pixels.bandDifference,
        }
    } finally {
        await page.evaluate(() => {
            for (const style of document.querySelectorAll('style')) {
                if (style.textContent?.includes('[data-seam-probe]')) {
                    style.remove()
                }
            }
            document.querySelector('[data-seam-probe]')?.removeAttribute('data-seam-probe')
        })
    }
}

/** The strip and the area at the top look like one surface. */
function expectSeamless(seam: Seam, context: string): void {
    const described = `${context}: strip ${seam.strip}, top of ${seam.area} ${seam.top}`
    expect(seam.area, described).not.toBeNull()
    expect(seam.topDifference, `${described}, top row`).toBeLessThanOrEqual(seamTolerance)
    expect(seam.edgeDifference, `${described}, top 0.5rem`).toBeLessThanOrEqual(edgeTolerance)
    expect(seam.bandDifference, `${described}, upper half`).toBeLessThanOrEqual(bandTolerance)
}

/**
 * Shows a shipped theme and variant the way a profile chooses them on the settings page: the theme
 * tile, then the light or dark appearance for a theme with both variants. The page is not reloaded.
 */
async function chooseOnSettingsPage(page: Page, target: ThemeTarget): Promise<void> {
    await page.locator(`[data-part='theme-option'][data-item='${target.theme}']`).click()
    await expect(page.locator(':root')).toHaveAttribute('data-theme', target.theme)
    const appearance = page.locator(
        "[data-part='segmented-control'][data-item='theme-appearance'] " +
            `[data-part='segment'][data-item='${target.variant}']`,
    )
    if ((await appearance.getAttribute('aria-disabled')) !== 'true') {
        await appearance.click()
    }
    await expect(page.locator(':root')).toHaveAttribute('data-theme-variant', target.variant)
}

/**
 * The strip and the area at the top are one surface on a screen right after the settings page
 * changed the theme of a profile from one shipped theme and variant to another.
 */
async function areOneSurface(
    page: Page,
    request: APIRequestContext,
    cleanup: Cleanup,
    testInfo: TestInfo,
    name: string,
    before: ThemeTarget,
    target: ThemeTarget,
): Promise<void> {
    const screen = screensOf(testInfo).find((item) => item.name === name)!
    // A profile of its own: the test changes its theme, and selecting it ends no session of the
    // other tests.
    const user = await createUser(request, `Status Bar Seam ${uniqueSuffix()}`)
    cleanup(() => deleteUser(request, user.id))
    const token = (
        await (await request.post('/api/v1/sessions', { data: { profileId: user.id } })).json()
    ).token as string
    const appearance = before.variant === 'dark' ? 'Dark' : 'Light'
    const settings = await request.patch('/api/v1/me/settings', {
        data: { theme: { id: before.theme, appearance }, language: 'en' },
        headers: { Authorization: `Bearer ${token}` },
    })
    expect(settings.ok(), await settings.text()).toBe(true)

    await page.setViewportSize(screen.viewport)
    await emulate(page, { insets: screen.insets, standalone: true })
    await watchViewLoads(page)
    await page.goto('/profiles?redirect=/settings')
    await profileTile(page, user.name).click()
    await expect(page.locator("[data-part='theme-option']").first()).toBeVisible()
    await expect(page.locator(':root')).toHaveAttribute('data-theme', before.theme)
    await expect(page.locator(':root')).toHaveAttribute('data-theme-variant', before.variant)

    const context = `${screen.name}, ${target.theme} ${target.variant}`
    await chooseOnSettingsPage(page, target)
    // The stylesheet of the theme arrives, its fonts load and its transitions run; the
    // measurement counts once it shows the new theme.
    await expect(async () => {
        expect(
            await page.evaluate(() =>
                document.querySelector('link#wavemp-theme')!.getAttribute('href'),
            ),
        ).toBe(`/themes/${target.theme}/theme.css`)
        expectSeamless(await seamOf(page), context)
    }).toPass({ timeout: measurementTimeout })
    const shippedThemes = [...new Set(shippedThemeTargets().map((item) => item.theme))]
    const shippedOptions = shippedThemes
        .map((theme) => `[data-part='theme-option'][data-item='${theme}']`)
        .join(', ')
    await keepScreenshot(
        page,
        testInfo,
        `${screen.name}-seam-${target.theme}-${target.variant}`,
        {
            content: [
                themeShown(page, target),
                {
                    name: 'the shipped themes',
                    locator: page.locator(shippedOptions),
                    minimum: shippedThemes.length,
                },
                {
                    name: `the theme ${target.theme} chosen`,
                    locator: page.locator(
                        `[data-part='theme-option'][data-item='${target.theme}']` +
                            "[aria-checked='true']",
                    ),
                },
            ],
            absent: [
                {
                    name: 'previews of shipped themes that could not be loaded',
                    locator: page
                        .locator(shippedOptions)
                        .locator("[data-part='theme-preview'][data-state='missing']"),
                },
            ],
        },
        context,
    )
}

test.describe('status bar and header of the installed app', () => {
    test.use({ serviceWorkers: 'block', storageState: emptyStorageState })

    test.beforeEach(({}, testInfo) => {
        test.skip(screensOf(testInfo).length === 0, 'WebKit with an iPhone or iPad')
    })

    // One test per screen, theme and variant, each with a time limit of its own (one test for all
    // of them ran 2.2 of its 4 minutes next to busy loops). Each changes from the theme before
    // it in the list (the first from the last), the change a test of all themes in a row made.
    // The tests of a screen run one after another in one worker (heavy group).
    const targets = shippedThemeTargets()
    for (const name of ['upright opaque', 'sideways opaque']) {
        test.describe(`are one surface ${name} right after a change`, () => {
            test.describe.configure({ mode: 'default' })

            for (const [index, target] of targets.entries()) {
                const before = targets.at(index - 1)!
                test(`to ${target.name} ${target.variant}`, async ({
                    page,
                    request,
                    cleanup,
                }, testInfo) => {
                    test.setTimeout(themeTestTimeout)
                    await areOneSurface(page, request, cleanup, testInfo, name, before, target)
                })
            }
        })
    }
})

// While the full-screen player is open on a phone, the status bar continues the top of the player
// instead of the header, as in native apps (THEMING.md, "Status bar and header"): the strip shows
// --wmp-player-theme-color and the app hands it to the browser as <meta name="theme-color">; once
// the player closes, the theme color is back in both. The song has a cover, so themes that mix the
// cover color into the top of their player are checked with it. The test compares the strip with
// the top row and the top 0.5rem of the player; further down the player may change its color.

/** Red, green and blue of a CSS color as the page computes it, from 0 to 255. */
async function computedColor(page: Page, color: string): Promise<number[]> {
    const computed = await page.evaluate((color) => {
        const probe = document.createElement('span')
        probe.style.color = color
        document.body.append(probe)
        const value = getComputedStyle(probe).color
        probe.remove()
        return value
    }, color)
    return parseColor(computed).slice(0, 3)
}

/** Red, green and blue of the strip under the status bar, as its computed background color. */
async function stripColor(page: Page): Promise<number[]> {
    const color = await page.evaluate(
        () =>
            getComputedStyle(document.querySelector("[data-part='status-bar-backdrop']")!)
                .backgroundColor,
    )
    return parseColor(color).slice(0, 3)
}

/** The largest difference of two colors per channel. */
function channelDifference(first: readonly number[], second: readonly number[]): number {
    return Math.max(...first.map((channel, index) => Math.abs(channel - (second[index] ?? 0))))
}

/** The content of the color meta element of the page. */
function themeColorMeta(page: Page): Promise<string | null> {
    return page.locator('meta[name="theme-color"]').getAttribute('content')
}

/**
 * The status bar and the top of the open full-screen player are one surface on a screen in a
 * shipped theme and variant, and the status bar takes the theme color again once it closes.
 */
async function continuesThePlayer(
    page: Page,
    request: APIRequestContext,
    cleanup: Cleanup,
    testInfo: TestInfo,
    name: string,
    target: ThemeTarget,
): Promise<void> {
    const screen = screensOf(testInfo).find((item) => item.name === name)!
    const user = await createUser(request, `Player Status Bar ${uniqueSuffix()}`)
    cleanup(() => deleteUser(request, user.id))
    // First Song has the cover of its album; the player waits paused at it.
    const trackId = await findTrackId(request, 'First Song')
    await savePausedQueue(page, request, user.id, { trackIds: [trackId] })
    const token = (
        await (await request.post('/api/v1/sessions', { data: { profileId: user.id } })).json()
    ).token as string
    const appearance = target.variant === 'dark' ? 'Dark' : 'Light'
    const settings = await request.patch('/api/v1/me/settings', {
        data: { theme: { id: target.theme, appearance } },
        headers: { Authorization: `Bearer ${token}` },
    })
    expect(settings.ok(), await settings.text()).toBe(true)

    await page.setViewportSize(screen.viewport)
    await emulate(page, { insets: screen.insets, standalone: true })
    await watchViewLoads(page)
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    const root = page.locator(':root')
    await expect(root).toHaveAttribute('data-theme', target.theme)
    await expect(root).toHaveAttribute('data-theme-variant', target.variant)
    const transport = page.locator("[data-part='app'] > [data-part='transport']")
    await expect(transport.locator("[data-part='now-playing-title']")).toHaveText('First Song')

    const context = `${screen.name}, ${target.theme} ${target.variant}, full-screen player open`
    await transport.locator("[data-part='now-playing-mini']").click()
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(root).toHaveAttribute('data-full-player', 'open')
    // The stylesheet of the theme, its fonts, the cover color and the opening of the player
    // settle; the measurement counts once the strip continues the player.
    await expect(async () => {
        expect(
            await page.evaluate(
                () => document.querySelector('link#wavemp-theme')!.getAttribute('href'),
            ),
        ).toBe(`/themes/${target.theme}/theme.css`)
        expect(await transport.evaluate((element) => element.getBoundingClientRect().top)).toBe(
            shellTop(screen, true),
        )
        const seam = await seamOf(page, "[data-part='artwork-backdrop']")
        const described = `${context}: strip ${seam.strip}, top of ${seam.area} ${seam.top}`
        expect(seam.area, described).toBe('transport')
        expect(seam.topDifference, `${described}, top row`).toBeLessThanOrEqual(seamTolerance)
        expect(seam.edgeDifference, `${described}, top 0.5rem`).toBeLessThanOrEqual(edgeTolerance)
        // The browser gets the color the strip shows.
        const meta = await themeColorMeta(page)
        expect(meta, context).not.toBeNull()
        expect(
            channelDifference(await computedColor(page, meta!), await stripColor(page)),
            `${context}: <meta name="theme-color"> ${meta}`,
        ).toBeLessThanOrEqual(1)
    }).toPass({ timeout: measurementTimeout })
    const player = "[data-part='app'] > [data-part='transport']"
    await keepScreenshot(
        page,
        testInfo,
        `${screen.name}-player-${target.theme}-${target.variant}`,
        {
            content: [
                themeShown(page, target),
                {
                    name: 'the full-screen player with First Song',
                    locator: page.locator(
                        `${player}[data-state~='expanded'] [data-part='now-playing-title']`,
                    ),
                    texts: ['First Song'],
                },
            ],
            pictures: (await trackHasCover(request, trackId))
                ? [
                      {
                          name: 'the cover of First Song',
                          selector: `${player} [data-part='player-media'] > [data-part='cover']`,
                      },
                      {
                          name: 'the cover of First Song behind the player',
                          selector: `${player} > [data-part='artwork-backdrop']`,
                      },
                  ]
                : [],
        },
        context,
    )

    // Closed, the status bar continues the header again.
    await transport.locator("[data-part='btn-collapse']").click()
    await expect(transport).not.toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(root).not.toHaveAttribute('data-full-player', /.*/)
    const themeColor = await page.evaluate(() =>
        getComputedStyle(document.documentElement).getPropertyValue('--wmp-theme-color').trim(),
    )
    await expect(page.locator('meta[name="theme-color"]')).toHaveAttribute('content', themeColor)
    expect(
        channelDifference(await computedColor(page, themeColor), await stripColor(page)),
        `${screen.name}, ${target.theme} ${target.variant}, player closed`,
    ).toBeLessThanOrEqual(1)
}

test.describe('status bar and full-screen player of the installed app', () => {
    test.use({ serviceWorkers: 'block', storageState: emptyStorageState })

    test.beforeEach(({}, testInfo) => {
        test.skip(screensOf(testInfo).length === 0, 'WebKit with an iPhone or iPad')
    })

    // One test per theme and variant on the screen held upright, where both devices show the
    // full-screen player; they run one after another in one worker (heavy group).
    test.describe('are one surface upright opaque', () => {
        test.describe.configure({ mode: 'default' })

        for (const target of shippedThemeTargets()) {
            test(`in ${target.name} ${target.variant}`, async ({
                page,
                request,
                cleanup,
            }, testInfo) => {
                test.setTimeout(themeTestTimeout)
                await continuesThePlayer(page, request, cleanup, testInfo, 'upright opaque', target)
            })
        }
    })
})

// The profile selection has no header: in the installed app its page starts in the color of the
// status bar and fades into the background of the theme below it (THEMING.md, "Status bar and
// header"). The status bar keeps the theme color there, as the iPad keeps the color of the launch
// while the app runs. The test compares the strip with the top row and the top 0.5rem of the page
// right below it; further down the page changes into the background of the theme.

/** The status bar and the top of the profile selection are one surface in a shipped theme. */
async function startsTheProfileSelection(
    page: Page,
    request: APIRequestContext,
    testInfo: TestInfo,
    name: string,
    target: ThemeTarget,
): Promise<void> {
    const screen = screensOf(testInfo).find((item) => item.name === name)!
    await page.setViewportSize(screen.viewport)
    await emulate(page, { insets: screen.insets, standalone: true })
    const before = await profileNames(request)
    await watchViewLoads(page)
    await page.goto('/profiles')
    await expect(page.locator("main[data-part='profile-select']")).toHaveAttribute(
        'data-state',
        'ready',
    )
    await expect(page.locator("[data-part='profile-tile']").first()).toBeVisible()

    const context = `${screen.name}, ${target.theme} ${target.variant}, profile selection`
    // The stylesheet of the theme arrives and its fonts load; the measurement counts once the
    // page shows the theme.
    await expect(async () => {
        await showTheme(page, target)
        const seam = await seamOf(page)
        const described = `${context}: strip ${seam.strip}, top of ${seam.area} ${seam.top}`
        expect(seam.area, described).toBe('profile-select')
        expect(seam.topDifference, `${described}, top row`).toBeLessThanOrEqual(seamTolerance)
        expect(seam.edgeDifference, `${described}, top 0.5rem`).toBeLessThanOrEqual(edgeTolerance)
        // The status bar keeps the theme color.
        const themeColor = await page.evaluate(() =>
            getComputedStyle(document.documentElement).getPropertyValue('--wmp-theme-color').trim(),
        )
        expect(
            channelDifference(await computedColor(page, themeColor), await stripColor(page)),
            `${context}: strip and theme color ${themeColor}`,
        ).toBeLessThanOrEqual(1)
    }).toPass({ timeout: measurementTimeout })
    await keepScreenshot(
        page,
        testInfo,
        `${screen.name}-profiles-${target.theme}-${target.variant}`,
        {
            content: [
                themeShown(page, target),
                {
                    // Other tests create and delete profiles meanwhile: the page shows every
                    // profile that the server had before it opened and still has.
                    name: 'the profiles of the server',
                    locator: page.locator("[data-part='profile-tile'] > [data-part='label']"),
                    texts: async () => {
                        const now = await profileNames(request)
                        return before.filter((profile) => now.includes(profile))
                    },
                },
            ],
            prepare: () => showTheme(page, target),
        },
        context,
    )
}

test.describe('status bar and profile selection of the installed app', () => {
    test.use({ serviceWorkers: 'block', storageState: emptyStorageState })

    test.beforeEach(({}, testInfo) => {
        test.skip(screensOf(testInfo).length === 0, 'WebKit with an iPhone or iPad')
    })

    // One test per screen, theme and variant; the tests of a screen run one after another in one
    // worker (heavy group).
    for (const name of ['upright opaque', 'sideways opaque']) {
        test.describe(`are one surface ${name}`, () => {
            test.describe.configure({ mode: 'default' })

            for (const target of shippedThemeTargets()) {
                test(`in ${target.name} ${target.variant}`, async ({
                    page,
                    request,
                }, testInfo) => {
                    test.setTimeout(themeTestTimeout)
                    await startsTheProfileSelection(page, request, testInfo, name, target)
                })
            }
        })
    }
})

/** Red, green, blue and alpha (0 to 255) of a computed color, rgb() or color(srgb). */
function parseColor(color: string): number[] {
    const srgb = /color\(srgb ([^)]*)\)/.exec(color)
    const values = (srgb ?? /rgba?\(([^)]*)\)/.exec(color))?.[1]
        ?.split(/[\s,/]+/)
        .filter(Boolean)
        .map(parseFloat) ?? [0, 0, 0, 0]
    const [red = 0, green = 0, blue = 0, alpha = 1] = values
    const scale = srgb ? 255 : 1
    return [red * scale, green * scale, blue * scale, alpha * 255].map(Math.round)
}
