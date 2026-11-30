import { existsSync, readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'
import { expect, test, type Page } from '../helpers/test'
import {
    createThemeProfile,
    deleteThemeProfile,
    enterAs,
    shippedThemeTargets,
    targetKey,
    themeContextOptions,
    type ThemeProfile,
    type ThemeTarget,
} from '../../screenshots/themes'
import { mockLongTrackList } from '../helpers/groupJump'

// The scrollbars of the shipped themes (THEMING.md, "Scrollbars"): with a mouse, every theme draws
// its own scrollbars, as wide as its ::-webkit-scrollbar rule says, on a scrolled list of songs;
// on a phone the overlay scrollbars of the system stay. A box with both bars and the corner is
// photographed at rest and with the pointer on the thumb and compared with its baselines in
// tests/themes/baselines (in the Playwright image of the CI only, like themes.spec.ts).
//
// Playwright starts Chromium with --hide-scrollbars, which hides the scrollbars of a theme as well,
// so this spec starts it without that switch.

test.use({ launchOptions: { ignoreDefaultArgs: ['--hide-scrollbars'] } })

const compare = !!process.env.CI || process.env.E2E_VISUAL === '1'

// A heavy group: a long list drawn without the hidden scrollbars for every shipped theme. They run
// one after another in one worker, not side by side in all of them, so together they do not take
// the machine from the tests next to them (see "Tests under load" in the README).
test.describe.configure({ mode: 'default' })

/** The width of the scrollbars of a theme, from its ::-webkit-scrollbar rule. */
function scrollbarWidth(target: ThemeTarget): number {
    const file = fileURLToPath(
        new URL(`../../../../assets/web/themes/${target.theme}/theme.css`, import.meta.url),
    )
    const css = readFileSync(file, 'utf8')
    const rule = /(?:^|[\s,}])::-webkit-scrollbar \{([^}]*)\}/.exec(css)?.[1] ?? ''
    const width = /\bwidth: (\d+)px;/.exec(rule)?.[1]
    expect(width, `width of ::-webkit-scrollbar in ${target.theme}`).toBeDefined()
    return Number(width)
}

/** The width the vertical scrollbar of the content takes. */
async function contentScrollbarWidth(page: Page): Promise<number> {
    const content = page.locator("[data-part='app'] > [data-part='content']")
    return content.evaluate((element: HTMLElement) => {
        const style = getComputedStyle(element)
        const borders = parseFloat(style.borderLeftWidth) + parseFloat(style.borderRightWidth)
        return element.offsetWidth - element.clientWidth - borders
    })
}

/**
 * How long the long list of songs may take to show and to reach its full height. The page parses
 * and lays out 6000 songs in 900 groups; on a busy machine its frames then take one to two seconds
 * each, and the list shows its first rows and its full height some seconds later than the default
 * five allow.
 */
const longListTimeout = 20_000

/** Opens the long list of songs and scrolls its content down a bit. */
async function openScrolledList(page: Page): Promise<void> {
    await mockLongTrackList(page)
    await page.goto('/library/songs')
    await expect(page.locator("[data-part='list-row']").first()).toBeVisible({
        timeout: longListTimeout,
    })
    const content = page.locator("[data-part='app'] > [data-part='content']")
    await expect
        .poll(() => content.evaluate((element) => element.scrollHeight > element.clientHeight), {
            timeout: longListTimeout,
        })
        .toBe(true)
    await content.evaluate((element) => element.scrollTo(0, element.clientHeight))
}

/** Where the box with both scrollbars lies on the page; the screenshots show the box only. */
const box = { x: 320, y: 200, size: 200 }
const shot = { x: box.x, y: box.y, width: box.size, height: box.size }

/**
 * Puts a box above the page that scrolls both ways with half of its content visible, at the start,
 * so its thumbs lie at the start of their tracks and the corner shows. It is filled with the plain
 * color of the page of the variant (Canvas), so nothing of the page shines through bars of glass.
 */
async function addScrollBox(page: Page): Promise<void> {
    await page.evaluate((area) => {
        const outer = document.createElement('div')
        outer.dataset.test = 'scroll-box'
        outer.style.cssText =
            `position: fixed; left: ${area.x}px; top: ${area.y}px; z-index: 2147483647; ` +
            `width: ${area.size}px; height: ${area.size}px; overflow: scroll; ` +
            'background: Canvas'
        const inner = document.createElement('div')
        inner.style.cssText = `width: ${area.size * 2}px; height: ${area.size * 2}px`
        outer.append(inner)
        document.body.append(outer)
    }, box)
}

for (const target of shippedThemeTargets()) {
    test(`scrollbars of ${target.theme} (${target.variant})`, async ({
        browser,
        request,
    }, testInfo) => {
        test.setTimeout(120_000)
        const updating =
            testInfo.config.updateSnapshots === 'all' ||
            testInfo.config.updateSnapshots === 'changed'
        const width = scrollbarWidth(target)
        let profile: ThemeProfile | undefined
        try {
            profile = await createThemeProfile(request, target, 'scrollbars')

            const desktop = await browser.newContext(themeContextOptions('desktop', target.variant))
            try {
                const page = await desktop.newPage()
                await enterAs(page, profile)
                await openScrolledList(page)
                await expect(page.locator(':root')).toHaveAttribute('data-theme', target.theme)
                expect(await contentScrollbarWidth(page), 'scrollbar of the content').toBe(width)

                await addScrollBox(page)
                await page.mouse.move(0, 0)
                const shots = [
                    { name: `${targetKey(target)}-scrollbars.png`, pointer: undefined },
                    {
                        // The pointer on the thumb of the vertical bar, which starts below the
                        // button at the top of the track (or the margin of the track).
                        name: `${targetKey(target)}-scrollbars-thumb-hover.png`,
                        pointer: { x: box.x + box.size - width / 2, y: box.y + box.size * 0.3 },
                    },
                ]
                for (const { name, pointer } of shots) {
                    await page.mouse.move(pointer?.x ?? 0, pointer?.y ?? 0)
                    const path = testInfo.snapshotPath(name, { kind: 'screenshot' })
                    if (updating || (compare && existsSync(path))) {
                        await expect
                            .soft(page)
                            .toHaveScreenshot(name, { clip: shot, maxDiffPixelRatio: 0.005 })
                    }
                }
            } finally {
                await desktop.close()
            }

            // Touch devices keep the overlay scrollbars of the system, which take no room.
            const phone = await browser.newContext(themeContextOptions('phone', target.variant))
            try {
                const page = await phone.newPage()
                await enterAs(page, profile)
                await openScrolledList(page)
                await expect(page.locator(':root')).toHaveAttribute('data-theme', target.theme)
                expect(await contentScrollbarWidth(page), 'scrollbar on a phone').toBe(0)
            } finally {
                await phone.close()
            }
        } finally {
            await deleteThemeProfile(request, profile)
        }
    })
}
