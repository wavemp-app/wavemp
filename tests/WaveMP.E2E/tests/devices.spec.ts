import { expect, test, type Page } from './helpers/test'
import { send, sessionHeaders } from '../screenshots/helpers'
import { createUser, deleteUser, findTrackId, uniqueSuffix } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { savePausedQueue, withoutSavedPlayback } from './helpers/player'
import { emptyStorageState } from './helpers/storage'

// Phones and tablets with their own viewports. The safe areas of an iPhone (status bar at the top,
// home indicator at the bottom) are emulated with the DevTools protocol, so the tests run in the
// project "chromium" only.
test.beforeEach(({}, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Chromium with device viewports')
})

const iPhone = { viewport: { width: 390, height: 844 }, isMobile: true, hasTouch: true }
const safeArea = { top: 47, bottom: 34, left: 0, right: 0 }

async function emulateSafeArea(page: Page): Promise<void> {
    const cdp = await page.context().newCDPSession(page)
    await cdp.send('Emulation.setSafeAreaInsetsOverride', { insets: safeArea })
}

async function rgb(page: Page, color: string): Promise<string> {
    return page.evaluate((value) => {
        const probe = document.createElement('span')
        probe.style.color = value
        document.body.append(probe)
        const result = getComputedStyle(probe).color
        probe.remove()
        return result
    }, color)
}

test.describe('status bar of an iPhone', () => {
    test.use(iPhone)

    test('gives the installed app an opaque status bar in the color of the header', async ({
        page,
    }) => {
        await page.goto('/library/songs')

        await expect(page.locator('meta[name="viewport"]')).toHaveAttribute(
            'content',
            /viewport-fit=cover/,
        )
        await expect(
            page.locator('meta[name="apple-mobile-web-app-status-bar-style"]'),
        ).toHaveAttribute('content', 'default')

        const themeColor = await page.evaluate(() =>
            getComputedStyle(document.documentElement).getPropertyValue('--wmp-theme-color').trim(),
        )
        expect(themeColor).not.toBe('')
        await expect(page.locator('meta[name="theme-color"]')).toHaveAttribute(
            'content',
            themeColor,
        )

        const expected = await rgb(page, themeColor)
        const backgrounds = await page.evaluate(() => ({
            root: getComputedStyle(document.documentElement).backgroundColor,
            app: getComputedStyle(document.querySelector("[data-part='app']")!).backgroundColor,
        }))
        expect(backgrounds).toEqual({ root: expected, app: expected })
    })

    test('keeps the content out of the safe areas', async ({ page }) => {
        await emulateSafeArea(page)
        await page.goto('/library/songs')
        const header = page.locator("[data-part='app'] > [data-part='header']")
        await expect(header).toBeVisible()

        const layout = await page.evaluate(() => {
            const app = document.querySelector<HTMLElement>("[data-part='app']")!
            const header = app.querySelector("[data-part='header']")!
            const bottomNav = app.querySelector("[data-part='bottom-nav']")!
            const underStatusBar = document.elementFromPoint(window.innerWidth / 2, 20)
            return {
                headerTop: header.getBoundingClientRect().top,
                underStatusBar:
                    underStatusBar === document.querySelector("[data-part='status-bar-backdrop']"),
                bottomNavPadding: parseFloat(getComputedStyle(bottomNav).paddingBottom),
                bottomNavEnd: bottomNav.getBoundingClientRect().bottom,
            }
        })

        expect(layout.headerTop).toBe(safeArea.top)
        expect(layout.underStatusBar).toBe(true)
        expect(layout.bottomNavPadding).toBeGreaterThanOrEqual(safeArea.bottom)
        expect(layout.bottomNavEnd).toBeCloseTo(iPhone.viewport.height, 0)
    })

    test('keeps the transport bar of the desktop layout above the home indicator', async ({
        page,
    }) => {
        await page.setViewportSize({ width: 1180, height: 820 })
        await emulateSafeArea(page)
        await page.goto('/library/songs')
        const transport = page.locator("[data-part='app'] > [data-part='transport']")
        await expect(transport).toBeVisible()

        const padding = await transport.evaluate((element) =>
            parseFloat(getComputedStyle(element).paddingBottom),
        )
        expect(padding).toBeGreaterThanOrEqual(safeArea.bottom)
    })
})

const iPadSizes = [
    { name: 'portrait', viewport: { width: 820, height: 1180 } },
    { name: 'landscape', viewport: { width: 1180, height: 820 } },
]

const pages = [
    '/',
    '/library',
    '/library/songs',
    '/library/albums',
    '/playlists',
    '/now-playing',
    '/settings',
    '/admin/library',
    '/admin/jobs',
    '/admin/users',
]

/** How a page scrolls: the page itself, and the areas inside another area or sideways. */
interface Scrolling {
    readonly pageWidth: number
    readonly pageHeight: number
    readonly scrolled: readonly number[]
    readonly nested: readonly string[]
    readonly sideways: readonly string[]
}

/**
 * Measures how the page scrolls once its view is shown. A scroll area is an element the listener
 * can scroll: shown, with overflow auto or scroll and more content than room. A hidden one, such
 * as the lyrics of a stage view that is not chosen, cannot be scrolled and is none.
 */
async function measureScrolling(page: Page): Promise<Scrolling> {
    await expect(page.locator("[data-part='app'] > [data-part='content']")).toBeVisible()
    await expect(page.locator("[data-part='view']").first()).toBeVisible()

    return page.evaluate(() => {
        const root = document.documentElement
        const scrollers = [...document.querySelectorAll<HTMLElement>('body *')].filter(
            (element) => {
                const style = getComputedStyle(element)
                return (
                    element.checkVisibility({ visibilityProperty: true }) &&
                    /auto|scroll/.test(style.overflowX + style.overflowY) &&
                    (element.scrollWidth > element.clientWidth + 1 ||
                        element.scrollHeight > element.clientHeight + 1)
                )
            },
        )
        window.scrollTo(200, 200)
        return {
            pageWidth: root.scrollWidth - root.clientWidth,
            pageHeight: root.scrollHeight - root.clientHeight,
            scrolled: [window.scrollX, window.scrollY],
            nested: scrollers
                .filter((inner) =>
                    scrollers.some((outer) => outer !== inner && outer.contains(inner)),
                )
                .map((element) => element.dataset.part ?? element.tagName),
            sideways: scrollers
                .filter((element) => element.scrollWidth > element.clientWidth + 1)
                .map((element) => element.dataset.part ?? element.tagName),
        }
    })
}

/**
 * The page never scrolls, only its areas: none sideways and none inside another one, except the
 * areas that may (mayNest), which do so only where the area around them scrolls as well.
 */
function expectOnlyAreasScroll(
    scrolling: Scrolling,
    path: string,
    mayNest: readonly string[] = [],
): void {
    expect(
        { ...scrolling, nested: scrolling.nested.filter((part) => !mayNest.includes(part)) },
        path,
    ).toEqual({
        pageWidth: 0,
        pageHeight: 0,
        scrolled: [0, 0],
        nested: [],
        sideways: [],
    })
}

// One test per page, each with its own time limit: one test that loaded all ten pages one after
// another ran out of its 30 seconds on a busy machine, where each page took seconds to show.
// The pages start with an empty player: the queue the built-in admin saved last comes from the
// tests beside them, which share the profile, and is no state of these tests. With Loose Song,
// whose lyrics stay in the page while another view of the stage is shown, Now Playing counted the
// hidden lyrics as a scroll area inside the content. Now Playing with a song is measured below.
for (const size of iPadSizes) {
    test.describe(`iPad in ${size.name}`, () => {
        test.use({ viewport: size.viewport, isMobile: true, hasTouch: true })

        for (const path of pages) {
            test(`scrolls only the areas of ${path}, never the page`, async ({ page }) => {
                await withoutSavedPlayback(page)
                await page.goto(path)

                expectOnlyAreasScroll(await measureScrolling(page), path)
            })
        }
    })
}

// Now Playing with a song, in the cover view and in the lyrics view. Loose Song of
// scripts/generate-media.sh has lyrics, so the lyrics view of the stage is in the page in both
// (THEMING.md, stage-view), in the cover view hidden. The lines of the lyrics (lyrics-lines) scroll
// in the fixed size of the stage by design, the current line in the middle, while the content of
// the page scrolls the stage and the queue below it where they need more room than the screen has
// (on the iPad in portrait): shown, they are the one area that may scroll inside another one. The
// song waits paused in the saved queue of a profile of the test, so neither its end nor the tests
// beside it change what is measured.
const stageViews = [
    { mode: 'Cover', state: 'cover', mayNest: [] },
    { mode: 'Lyrics', state: 'lyrics', mayNest: ['lyrics-lines'] },
] as const

for (const size of iPadSizes) {
    test.describe(`iPad in ${size.name} with a song`, () => {
        test.use({
            viewport: size.viewport,
            isMobile: true,
            hasTouch: true,
            storageState: emptyStorageState,
            locale: 'en-US',
        })

        for (const view of stageViews) {
            test(`scrolls only the areas of /now-playing in the ${view.state} view`, async ({
                page,
                request,
                cleanup,
            }) => {
                const user = await createUser(request, `iPad Scroll Areas ${uniqueSuffix()}`)
                cleanup(() => deleteUser(request, user.id))
                await savePausedQueue(page, request, user.id, {
                    trackIds: [await findTrackId(request, 'Loose Song')],
                })
                const headers = await sessionHeaders(request, user.id)
                await send(request, headers, 'patch', '/api/v1/me/settings', {
                    playerViewMode: view.mode,
                })
                await page.goto('/profiles')
                await profileTile(page, user.name).click()
                await expect(page).toHaveURL(homeUrl)

                await page.goto('/now-playing')
                const app = page.locator("[data-part='app']")
                await expect(app.locator("[data-part='stage']")).toHaveAttribute(
                    'data-state',
                    view.state,
                )
                const lyricsView = app.locator("[data-part='stage-view'][data-kind='lyrics']")
                await expect(lyricsView.locator("[data-part='lyrics-line']")).toHaveCount(4)
                await expect(app.locator("[data-part='queue-item']")).toHaveCount(1)

                expectOnlyAreasScroll(await measureScrolling(page), '/now-playing', view.mayNest)
            })
        }
    })
}
