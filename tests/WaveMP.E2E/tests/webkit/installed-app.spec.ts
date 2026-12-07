import { expect, test, type Page, type TestInfo } from '../helpers/test'
import { shippedThemeTargets, type ThemeTarget } from '../../screenshots/themes'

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
// bar avoids both, and the spec checks that the app asks for it.
//
// Playwright cannot start WebKit as an installed app with the safe areas of a device, so the spec
// emulates both in the stylesheets the page loads: env(safe-area-inset-*) becomes the insets of the
// device and (display-mode: standalone) matches. It also emulates the launch of an app with a
// translucent status bar, where iOS measures the dynamic viewport (100dvh) too short by the safe
// area at the top until the app is dragged. The service worker is blocked, so every stylesheet
// comes through the route. The screenshots of every screen, theme and variant are kept in the
// folder of the test under test-results and attached to the report, to compare them by eye with
// native apps.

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

/** What covers the safe area at the top: the strip of the shell, opaque and without effects. */
interface TopArea {
    /** The points of the safe area at the top whose topmost element is not the strip. */
    readonly coveredBy: readonly string[]
    /** Effects of the strip or of its ancestors that would let something show through it. */
    readonly seeThrough: readonly string[]
    /** The areas of the app (and its open overlays) that reach into the safe area at the top. */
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
        readonly color: string
        readonly position: string
    }
    readonly themeColor: string
    readonly topArea: TopArea
    readonly bottomNav: (Box & { readonly paddingBottom: number }) | null
    /** The part at the bottom edge of the screen, in the middle. */
    readonly atBottomEdge: string | null
    readonly bottomNavItems: Box | null
    readonly menuButton: Box | null
    readonly transport: Box | null
    /** The highest top edge of the visible areas of the app. */
    readonly areasTop: number
}

async function layoutOf(page: Page, insets: Insets): Promise<Layout> {
    return page.evaluate((insets) => {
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
        const backdrop = app.querySelector(":scope > [data-part='status-bar-backdrop']")!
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

        // (a) Nothing but the opaque strip lies over the safe area at the top.
        const coveredBy: string[] = []
        const seeThrough: string[] = []
        const areasAbove: string[] = []
        if (insets.top > 0) {
            const xs = [0.5, window.innerWidth / 4, window.innerWidth / 2, window.innerWidth - 0.5]
            const ys = [0.5, insets.top / 2, insets.top - 0.5]
            for (const x of xs) {
                for (const y of ys) {
                    const topmost = document.elementFromPoint(x, y)
                    if (topmost !== backdrop) {
                        coveredBy.push(`${Math.round(x)},${y}: ${describe(topmost)}`)
                    }
                }
            }
            const strip = getComputedStyle(backdrop)
            const alpha = (color: string) => {
                const match = /rgba?\(([^)]*)\)/.exec(color)
                const parts = match?.[1]?.split(/[\s,/]+/).filter(Boolean) ?? []
                return parts.length === 4 ? parseFloat(parts[3]!) : 1
            }
            if (alpha(strip.backgroundColor) !== 1) {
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
            // Glass and backgrounds of the theme start below the safe area at the top: every area
            // of the app, also the drawer and the full-screen player while they are open.
            for (const area of app.querySelectorAll(':scope > *')) {
                if (area === backdrop || !shown(area)) {
                    continue
                }
                const top = area.getBoundingClientRect().top
                if (top < insets.top - 0.5) {
                    areasAbove.push(`${describe(area)} at ${top}`)
                }
            }
        }

        const probe = document.createElement('span')
        probe.style.color = getComputedStyle(document.documentElement)
            .getPropertyValue('--wmp-theme-color')
            .trim()
        document.body.append(probe)
        const themeColor = getComputedStyle(probe).color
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
                // The theme color lies as a layer over the opaque background color.
                color:
                    /rgba?\([^)]*\)/.exec(getComputedStyle(backdrop).backgroundImage)?.[0] ??
                    getComputedStyle(backdrop).backgroundColor,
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
            atBottomEdge:
                atBottomEdge
                    ?.closest('[data-part="bottom-nav"], [data-part="transport"]')
                    ?.getAttribute('data-part') ?? null,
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
    }, insets)
}

async function openSongs(page: Page): Promise<void> {
    await page.goto('/library/songs')
    await expect(page.locator("[data-part='app'] > [data-part='header']")).toBeVisible()
    await expect(page.locator("[data-part='view']").first()).toBeVisible()
}

/** (a) Only the opaque strip of the shell shows in the safe area at the top. */
function expectCalmTopArea(layout: Layout, context: string): void {
    expect(layout.topArea, context).toEqual({
        coveredBy: [],
        seeThrough: [],
        areasAbove: [],
    })
}

/** The app fills the screen and keeps its content out of the safe areas. */
function expectFilledScreen(layout: Layout, screen: Screen, context: string): void {
    const { insets } = screen
    expect(layout.app, context).toEqual({
        top: 0,
        right: layout.width,
        bottom: layout.height,
        left: 0,
    })
    expect(layout.areasTop, context).toBeGreaterThanOrEqual(insets.top)
    expect(layout.backdrop, context).toEqual({
        top: 0,
        right: layout.width,
        bottom: insets.top,
        left: 0,
        color: layout.themeColor,
        position: 'fixed',
    })
    expectCalmTopArea(layout, context)

    if (screen.mobile) {
        // (b) The tab bar reaches the bottom edge; only its entries keep above the home indicator.
        expect(layout.header.top, context).toBe(insets.top)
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
 */
async function withOverlaysOpen<T>(page: Page, measure: () => Promise<T>): Promise<T> {
    const swap = (open: boolean) =>
        page.evaluate((open) => {
            const app = document.querySelector("[data-part='app']")!
            const set = (selector: string, from: string, to: string) => {
                const element = app.querySelector(selector)
                if (!element) {
                    return
                }
                const tokens = (element.getAttribute('data-state') ?? '').split(/\s+/)
                const next = tokens.filter((token) => token && token !== from)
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

    await swap(true)
    try {
        return await measure()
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

async function screenshot(
    page: Page,
    testInfo: TestInfo,
    screen: Screen,
    target: ThemeTarget,
): Promise<void> {
    const name =
        `${testInfo.project.name}-${screen.name}-${target.theme}-${target.variant}`.replace(
            /\s+/g,
            '-',
        ) + '.png'
    const path = testInfo.outputPath(name)
    await page.screenshot({ path, animations: 'disabled' })
    await testInfo.attach(name, { path, contentType: 'image/png' })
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

    for (const name of [
        'upright opaque',
        'sideways opaque',
        'upright translucent',
        'sideways translucent',
    ]) {
        test(`owns the safe areas ${name} in every shipped theme`, async ({ page }, testInfo) => {
            const screen = screensOf(testInfo).find((item) => item.name === name)!
            // One page shows every shipped theme and variant one after another, measures each with
            // and without the overlays and takes a screenshot: next to busy loops on every core of
            // four (and two other WebKit pages) the measuring alone took up to 66 seconds.
            test.setTimeout(240_000)
            await page.setViewportSize(screen.viewport)
            await emulate(page, { insets: screen.insets, standalone: true })
            await openSongs(page)

            for (const target of shippedThemeTargets()) {
                const context = `${screen.name}, ${target.theme} ${target.variant}`
                // The layout counts once it settled: the fonts of the theme may still arrive and
                // its transitions run (the areas take its sizes), and on a busy machine the app may
                // apply the theme of the profile again after the test showed its own (showTheme).
                await expect(async () => {
                    await showTheme(page, target)
                    const layout = await layoutOf(page, screen.insets)
                    expect(layout.theme, context).toEqual({
                        theme: target.theme,
                        variant: target.variant,
                        stylesheet: `/themes/${target.theme}/theme.css`,
                    })
                    expectFilledScreen(layout, screen, context)
                }).toPass({ timeout: 30_000 })
                await screenshot(page, testInfo, screen, target)

                if (screen.mobile) {
                    await withOverlaysOpen(page, async () => {
                        const overlays = `${context}, drawer and full-screen player open`
                        await expect(async () => {
                            expectCalmTopArea(await layoutOf(page, screen.insets), overlays)
                            for (const selector of [
                                "[data-part='app'] > [data-part='sidebar']",
                                "[data-part='app'] > [data-part='sidebar-backdrop']",
                                "[data-part='app'] > [data-part='transport']",
                            ]) {
                                const overlay = await overlayBox(page, selector)
                                expect(overlay, `${overlays}: ${selector}`).not.toBeNull()
                                expect(overlay!.top, `${overlays}: ${selector}`).toBe(
                                    screen.insets.top,
                                )
                                expect(overlay!.bottom, `${overlays}: ${selector}`).toBe(
                                    screen.viewport.height,
                                )
                            }
                        }).toPass({ timeout: 30_000 })
                        const player = { ...screen, name: `${screen.name} player` }
                        await screenshot(page, testInfo, player, target)
                    })
                }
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
                expectFilledScreen(await layoutOf(page, screen.insets), screen, screen.name)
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
            expectFilledScreen(await layoutOf(page, tab.insets), tab, 'browser tab')
        }).toPass()
        expect(
            await page.evaluate(() =>
                getComputedStyle(document.documentElement)
                    .getPropertyValue('--wmp-app-height')
                    .trim(),
            ),
        ).toBe('100dvh')
    })
})
