import { expect, test, type Page, type TestInfo } from '../helpers/test'
import { shippedThemeTargets, type ThemeTarget } from '../../screenshots/themes'

// The web app added to the home screen of an iPhone or iPad (display mode standalone), in WebKit
// with the screen of an iPhone and an iPad (projects "webkit-iphone" and "webkit-ipad"). The
// installed app reaches under the status bar and down to the home indicator: the header and its
// strip behind the status bar show the solid theme color (no blurred band), and the bottom
// navigation reaches the bottom edge with only its content above the home indicator (no gap).
//
// Playwright cannot start WebKit as an installed app with the safe areas of a device, so the spec
// emulates both in the stylesheets the page loads: env(safe-area-inset-*) becomes the insets of the
// device and (display-mode: standalone) matches. It also emulates the launch of the installed app
// on iOS, which measures the dynamic viewport (100dvh) too short by the safe area at the top until
// the app is dragged. The service worker is blocked, so every stylesheet comes through the route.
// The page is as high as the whole screen, since the installed app has no bars of a browser.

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

/** iPhone 13 and iPad Pro 11, held upright and sideways, with the safe areas of iOS. */
const screens: Record<string, readonly Screen[]> = {
    'webkit-iphone': [
        {
            name: 'upright',
            viewport: { width: 390, height: 844 },
            insets: { top: 47, right: 0, bottom: 34, left: 0 },
            mobile: true,
        },
        {
            name: 'sideways',
            viewport: { width: 844, height: 390 },
            insets: { top: 0, right: 47, bottom: 21, left: 47 },
            mobile: true,
        },
    ],
    'webkit-ipad': [
        {
            name: 'upright',
            viewport: { width: 834, height: 1194 },
            insets: { top: 24, right: 0, bottom: 20, left: 0 },
            mobile: true,
        },
        {
            name: 'sideways',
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
    readonly backdrop: Box & { readonly color: string; readonly position: string }
    /** The element at the top edge, where iOS takes the color of its status bar from. */
    readonly atTopEdge: string | null
    readonly themeColor: string
    readonly bottomNav: (Box & { readonly paddingBottom: number }) | null
    readonly bottomNavItems: Box | null
    readonly menuButton: Box | null
    readonly drawer: Box | null
    /** The highest top edge of the visible areas of the app. */
    readonly areasTop: number
}

async function layoutOf(page: Page): Promise<Layout> {
    return page.evaluate(() => {
        const box = (element: Element | null) => {
            if (!element) {
                return null
            }
            const rect = element.getBoundingClientRect()
            return { top: rect.top, right: rect.right, bottom: rect.bottom, left: rect.left }
        }
        const visible = (element: Element | null) =>
            element && getComputedStyle(element).display !== 'none' ? element : null
        const app = document.querySelector("[data-part='app']")!
        const backdrop = app.querySelector(":scope > [data-part='status-bar-backdrop']")!
        const bottomNav = visible(app.querySelector(":scope > [data-part='bottom-nav']"))
        const items = bottomNav ? [...bottomNav.querySelectorAll("[data-part='bottom-nav-item']")] : []
        const areas = [
            ...app.querySelectorAll(
                ':scope > :is(' +
                    "[data-part='header'], [data-part='toolbar'], [data-part='sidebar'], " +
                    "[data-part='content'], [data-part='queue-pane'], [data-part='transport'])",
            ),
        ].filter((area) => visible(area) && getComputedStyle(area).position !== 'fixed')
        const probe = document.createElement('span')
        probe.style.color = getComputedStyle(document.documentElement)
            .getPropertyValue('--wmp-theme-color')
            .trim()
        document.body.append(probe)
        const themeColor = getComputedStyle(probe).color
        probe.remove()
        const atTopEdge = document.elementFromPoint(window.innerWidth / 2, 4)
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
                color: getComputedStyle(backdrop).backgroundColor,
                position: getComputedStyle(backdrop).position,
            },
            atTopEdge: atTopEdge?.getAttribute('data-part') ?? null,
            themeColor,
            bottomNav: bottomNav
                ? {
                      ...box(bottomNav)!,
                      paddingBottom: parseFloat(getComputedStyle(bottomNav).paddingBottom),
                  }
                : null,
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
            drawer: box(visible(app.querySelector(":scope > [data-part='sidebar']"))),
            areasTop: Math.min(...areas.map((area) => area.getBoundingClientRect().top)),
        }
    })
}

async function openSongs(page: Page): Promise<void> {
    await page.goto('/library/songs')
    await expect(page.locator("[data-part='app'] > [data-part='header']")).toBeVisible()
    await expect(page.locator("[data-part='view']").first()).toBeVisible()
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

    if (screen.mobile) {
        expect(layout.header.top, context).toBe(insets.top)
        expect(layout.bottomNav, context).not.toBeNull()
        expect(layout.bottomNav!.bottom, context).toBe(layout.height)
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
        expect(layout.drawer!.bottom, context).toBe(layout.height)
    }
}

test.describe('installed app on the home screen', () => {
    test.use({ serviceWorkers: 'block' })

    test.beforeEach(({}, testInfo) => {
        test.skip(screensOf(testInfo).length === 0, 'WebKit with an iPhone or iPad')
    })

    for (const name of ['upright', 'sideways']) {
        test(`fills the screen ${name} in every shipped theme`, async ({ page }, testInfo) => {
            const screen = screensOf(testInfo).find((item) => item.name === name)!
            // One page shows every shipped theme and variant one after another and measures each:
            // next to busy loops on every core of four (and two other WebKit pages) that took up
            // to 66 seconds, so the test gets twice that.
            test.setTimeout(180_000)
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
                    const layout = await layoutOf(page)
                    expect(layout.theme, context).toEqual({
                        theme: target.theme,
                        variant: target.variant,
                        stylesheet: `/themes/${target.theme}/theme.css`,
                    })
                    expectFilledScreen(layout, screen, context)
                    if (screen.insets.top > 0) {
                        expect(layout.atTopEdge, context).toBe('status-bar-backdrop')
                    }
                }).toPass({ timeout: 30_000 })
            }
        })
    }

    test('reaches the bottom edge when iOS measures the screen too short at launch', async ({
        page,
    }, testInfo) => {
        for (const screen of screensOf(testInfo).filter((item) => item.insets.top > 0)) {
            await page.setViewportSize(screen.viewport)
            await page.unrouteAll()
            await emulate(page, { insets: screen.insets, standalone: true, shortLaunch: true })
            await openSongs(page)

            expectFilledScreen(await layoutOf(page), screen, screen.name)
        }
    })

    test('keeps the page of a browser tab as high as its viewport', async ({ page }, testInfo) => {
        const [screen] = screensOf(testInfo)
        const tab = { ...screen!, insets: { top: 0, right: 0, bottom: 0, left: 0 } }
        await page.setViewportSize(tab.viewport)
        await emulate(page, { insets: tab.insets, standalone: false })
        await openSongs(page)

        const layout = await layoutOf(page)
        expectFilledScreen(layout, tab, 'browser tab')
        expect(
            await page.evaluate(() =>
                getComputedStyle(document.documentElement)
                    .getPropertyValue('--wmp-app-height')
                    .trim(),
            ),
        ).toBe('100dvh')
    })
})
