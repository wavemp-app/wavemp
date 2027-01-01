import { expect, test, type Page } from '../helpers/test'
import {
    createThemeProfile,
    deleteThemeProfile,
    enterAs,
    settle,
    shippedThemeTargets,
    targetKey,
    themeContextOptions,
    type ThemeProfile,
} from '../../screenshots/themes'

// The notice "Continue listening from" another device floats over the page in every shipped theme,
// on the desktop and on a phone: while it shows, the end of every page can be scrolled clear of
// it, and it covers no control of the header and the toolbar, which do not scroll at all.
// Pinstripe and Skinned once showed it below their transport bar at the top of the window, over
// the toolbar and over the start of the page, where the room at the end of the page did not help.

/** Pages with much content on both devices; the notice once covered the end of the last two. */
const pages = ['/library', '/settings', '/admin/import-folder']

/** Key of the id of the device in the local storage of the web app (src/player/device.ts). */
const deviceIdKey = 'wavemp.device-id'

test.describe.configure({ mode: 'parallel' })

for (const target of shippedThemeTargets()) {
    test(`resume notice of ${target.theme} (${target.variant}) leaves the page reachable`, async ({
        browser,
        request,
        cleanup,
    }) => {
        test.setTimeout(300_000)
        let profile: ThemeProfile | undefined
        cleanup(() => deleteThemeProfile(request, profile))
        profile = await createThemeProfile(request, target, 'resume room')
        const saved = profile
        for (const device of ['desktop', 'phone'] as const) {
            const context = await browser.newContext(themeContextOptions(device, target.variant))
            try {
                // The pages never change the saved state, so each page finds the one set below.
                await context.route('**/api/v1/me/playback-state', (route) =>
                    route.request().method() === 'GET'
                        ? route.fallback()
                        : route.fulfill({ status: 204 }),
                )
                const page = await context.newPage()
                await enterAs(page, saved)
                // Another device of the profile saved the state, so this one shows the notice.
                await page.evaluate(
                    (key) => localStorage.setItem(key, 'resume-room-device'),
                    deviceIdKey,
                )
                for (const path of pages) {
                    const where = `${targetKey(target)} on the ${device} at ${path}`
                    const put = await request.put('/api/v1/me/playback-state', {
                        headers: saved.headers,
                        data: saved.playbackState,
                    })
                    expect(put.status(), await put.text()).toBe(204)
                    await page.goto('about:blank')
                    await page.goto(path)
                    await expect(page.locator("[data-part='resume-notice']"), where).toBeVisible()
                    await settle(page)

                    expect(
                        await coveredControls(page),
                        `Controls under the notice, ${where}`,
                    ).toEqual([])
                    const end = await endOfPage(page)
                    expect(
                        end.overlap,
                        `${end.last} ends ${end.overlap} px below the top of the notice, ${where}`,
                    ).toBeLessThanOrEqual(0.5)
                }
            } finally {
                await context.close()
            }
        }
    })
}

/**
 * The visible controls of the header and the toolbar (e.g. search, sort and view options) that lie
 * under the notice, named by their parts. (That the notice can cover the end of the sidebar is #420.)
 */
function coveredControls(page: Page): Promise<string[]> {
    return page.evaluate(() => {
        const notice = document.querySelector("[data-part='resume-notice']")!.getBoundingClientRect()
        const covered: string[] = []
        for (const control of document.querySelectorAll(
            "[data-part='app'] > :is([data-part='header'], [data-part='toolbar']) " +
                ':is(button, input, select, textarea, a)',
        )) {
            if (!control.checkVisibility({ visibilityProperty: true, opacityProperty: true })) {
                continue
            }
            const box = control.getBoundingClientRect()
            if (
                box.width >= 1 &&
                box.height >= 1 &&
                box.right > notice.left &&
                box.left < notice.right &&
                box.bottom > notice.top &&
                box.top < notice.bottom
            ) {
                covered.push(control.getAttribute('data-part') ?? control.tagName.toLowerCase())
            }
        }
        return covered
    })
}

/**
 * Scrolls the page and every scrolling area in it to its end and measures how far the lowest
 * visible content (text, controls, pictures) under the width of the notice reaches below the top
 * edge of the notice; negative while it ends above it.
 */
function endOfPage(page: Page): Promise<{ overlap: number; last: string }> {
    return page.evaluate(async () => {
        const content = document.querySelector("[data-part='content']")!
        const space = content.querySelector("[data-part='resume-notice-space']")
        const scrolls = (element: Element) => {
            const overflow = getComputedStyle(element).overflowY
            return (
                element.scrollHeight > element.clientHeight + 1 &&
                (overflow === 'auto' || overflow === 'scroll')
            )
        }
        // Twice, as a list may get further rows at its end.
        for (let round = 0; round < 2; round++) {
            for (const element of [document.scrollingElement!, ...document.querySelectorAll('*')]) {
                if (element === document.scrollingElement || scrolls(element)) {
                    element.scrollTop = element.scrollHeight
                }
            }
            await new Promise((resolve) => setTimeout(resolve, 300))
        }

        const notice = document.querySelector("[data-part='resume-notice']")!.getBoundingClientRect()
        let lowest = -Infinity
        let last = 'nothing'
        for (const element of content.querySelectorAll('*')) {
            if (space?.contains(element)) {
                continue
            }
            const leaf =
                [...element.childNodes].some(
                    (node) => node.nodeType === Node.TEXT_NODE && node.textContent!.trim() !== '',
                ) ||
                element.matches('img, svg, input, select, textarea, button, canvas, video') ||
                element.children.length === 0
            const visible = element.checkVisibility({
                visibilityProperty: true,
                opacityProperty: true,
            })
            if (!leaf || !visible) {
                continue
            }
            const box = element.getBoundingClientRect()
            if (
                box.width < 1 ||
                box.height < 1 ||
                box.right <= notice.left ||
                box.left >= notice.right
            ) {
                continue
            }
            // What an area that clips its content hides is not visible.
            let top = box.top
            let bottom = box.bottom
            for (let area = element.parentElement; area; area = area.parentElement) {
                if (getComputedStyle(area).overflowY !== 'visible') {
                    const clip = area.getBoundingClientRect()
                    top = Math.max(top, clip.top)
                    bottom = Math.min(bottom, clip.bottom)
                }
                if (area === content) {
                    break
                }
            }
            if (bottom > top && bottom > lowest) {
                lowest = bottom
                const parts =
                    element.getAttribute('data-part') ??
                    element.parentElement?.getAttribute('data-part')
                last = `${element.tagName.toLowerCase()} (${parts ?? 'no part'})`
            }
        }
        return { overlap: Math.round((lowest - notice.top) * 10) / 10, last }
    })
}
