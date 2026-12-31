import { expect, test, type Page } from './helpers/test'
import {
    createThemeProfile,
    deleteThemeProfile,
    shippedThemeTargets,
    visitThemeViews,
    type ThemeProfile,
    type ThemeView,
} from '../screenshots/themes'

// The parts of the transport bar never run into each other in any shipped theme, at any window
// width between a phone and a wide desktop: heart, thumbs down and stars of the current song
// (now-playing-actions) used to share the cell of the mode switch and ran under its buttons in
// narrow desktop windows. The test loads a song, so the actions show, and measures the parts at
// widths around the desktop breakpoint (64rem) and up to a wide screen, once with a mouse and once
// as on an iPad: a touch screen, which shows the button "More options" of the song, and AirPlay,
// which shows the cast button. With all of its buttons the bar of Petal on the iPad held upright
// (1032px) needed more room than there was and ran off the left edge of the screen; the bar must
// stay inside the app, inside its padding, unless it reaches from edge to edge of the window by
// design.

// The spec opens a desktop context of its own per theme, so it runs in one project only.
test.skip(({ isMobile }) => isMobile, 'Opens its own desktop context')

test.describe.configure({ mode: 'parallel' })

/** Window widths from a phone to a wide desktop, dense around the desktop breakpoint. */
const widths = [360, 412, 768, 1023, 1024, 1050, 1080, 1120, 1152, 1200, 1280, 1366, 1600, 1920]

/** Width from which the desktop layout of the theme applies (64rem). */
const desktopWidth = 1024

/** Parts of the transport bar that must not overlap each other. */
const measuredParts = [
    'now-playing-mini',
    'now-playing-actions',
    'transport-controls',
    'mode-switch',
    'seek',
    'transport-time',
    'time-elapsed',
    'time-duration',
] as const

/** Groups of the bar whose content must fit into their box. */
const groups = ['now-playing-mini', 'now-playing-actions', 'transport-controls', 'mode-switch']

interface PartBox {
    readonly part: string
    readonly left: number
    readonly right: number
    readonly top: number
    readonly bottom: number
    /** How far the shown children of the part reach beyond its box at the start or the end. */
    readonly spill: number
}

interface TransportLayout {
    readonly transport: { left: number; right: number }
    /** The content box of the app (inside its padding). */
    readonly app: { left: number; right: number }
    /** The width of the window without its scroll bar. */
    readonly window: number
    readonly boxes: PartBox[]
}

/**
 * The boxes of the parts of the transport bar that take room in its layout: shown, in the flow of
 * the bar (an absolutely placed seek line on a phone lies over it by design) and not a mere
 * wrapper without a box of its own (display: contents). A part squeezed to no width at all still
 * counts, by the content that spills out of it.
 */
async function measure(page: Page): Promise<TransportLayout> {
    return page
        .locator("[data-part='app'] > [data-part='transport']")
        .evaluate((transport, names) => {
            const boxes: PartBox[] = []
            for (const name of names) {
                const element = transport.querySelector(`[data-part='${name}']`)
                if (!element) {
                    continue
                }
                const style = getComputedStyle(element)
                const rect = element.getBoundingClientRect()
                if (
                    style.display === 'none' ||
                    style.display === 'contents' ||
                    style.visibility === 'hidden' ||
                    style.position === 'absolute' ||
                    style.position === 'fixed' ||
                    rect.height === 0
                ) {
                    continue
                }
                boxes.push({
                    part: name,
                    left: rect.left,
                    right: rect.right,
                    top: rect.top,
                    bottom: rect.bottom,
                    spill: Math.max(
                        0,
                        ...[...element.children]
                            .filter((child) => getComputedStyle(child).visibility !== 'hidden')
                            .map((child) => child.getBoundingClientRect())
                            // Not the labels kept for assistive technology only (1px).
                            .filter((child) => child.width > 2 && child.height > 2)
                            .map((child) => Math.max(rect.left - child.left, child.right - rect.right)),
                    ),
                })
            }
            const bar = transport.getBoundingClientRect()
            const app = transport.parentElement!
            const appBox = app.getBoundingClientRect()
            const appStyle = getComputedStyle(app)
            return {
                transport: { left: bar.left, right: bar.right },
                app: {
                    left: appBox.left + parseFloat(appStyle.paddingLeft),
                    right: appBox.right - parseFloat(appStyle.paddingRight),
                },
                window: document.documentElement.clientWidth,
                boxes,
            }
        }, measuredParts)
}

/** Whether one box contains the other (a part inside another one, e.g. the time in its group). */
function contains(outer: PartBox, inner: PartBox): boolean {
    return (
        inner.left >= outer.left &&
        inner.right <= outer.right &&
        inner.top >= outer.top &&
        inner.bottom <= outer.bottom
    )
}

/**
 * Overlap of more than a few pixels in both directions; themes may tuck a thin seek line closely
 * under the title of the song.
 */
function overlaps(a: PartBox, b: PartBox): boolean {
    const width = Math.min(a.right, b.right) - Math.max(a.left, b.left)
    const height = Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top)
    return width > 4 && height > 4
}

/**
 * The problems of a layout: overlapping parts, content spilling out, parts outside the bar and the
 * bar outside the app (unless it reaches from edge to edge of the window).
 */
function problemsOf(layout: TransportLayout, width: number): string[] {
    const problems: string[] = []
    const { app, boxes, transport } = layout
    const edgeToEdge = Math.abs(transport.left) <= 1 && Math.abs(layout.window - transport.right) <= 1
    if (!edgeToEdge && (transport.left < app.left - 1 || transport.right > app.right + 1)) {
        problems.push(
            `${width}px: the transport bar (${Math.round(transport.left)} to ` +
                `${Math.round(transport.right)}px) leaves the app (${Math.round(app.left)} to ` +
                `${Math.round(app.right)}px)`,
        )
    }
    for (const [index, a] of boxes.entries()) {
        if (groups.includes(a.part) && a.spill > 1) {
            problems.push(`${width}px: the content of ${a.part} spills out by ${a.spill}px`)
        }
        for (const b of boxes.slice(index + 1)) {
            if (overlaps(a, b) && !contains(a, b) && !contains(b, a)) {
                problems.push(`${width}px: ${a.part} overlaps ${b.part}`)
            }
        }
        if (a.left < transport.left - 1 || a.right > transport.right + 1) {
            problems.push(`${width}px: ${a.part} leaves the transport bar`)
        }
    }
    if (width >= desktopWidth && !boxes.some((box) => box.part === 'now-playing-actions')) {
        problems.push(`${width}px: now-playing-actions is not shown`)
    }
    return problems
}

/** How the page is used: with a mouse, or as on an iPad, with all the buttons of the bar. */
const pointings = [
    { name: 'a mouse', touch: false },
    { name: 'a touch screen and AirPlay', touch: true },
] as const

function transportView(touch: boolean): ThemeView {
    return {
        name: 'transport-layout',
        device: 'desktop',
        stable: true,
        async open(page) {
            if (touch) {
                // No hover and a coarse pointer, and what Safari offers for AirPlay.
                const session = await page.context().newCDPSession(page)
                await session.send('Emulation.setTouchEmulationEnabled', {
                    enabled: true,
                    maxTouchPoints: 5,
                })
                await page.addInitScript(() => {
                    Object.defineProperty(window, 'WebKitPlaybackTargetAvailabilityEvent', {
                        value: class extends Event {},
                    })
                })
            }
            await page.goto('/library/songs')
            await expect(page.locator("[data-part='list-row']").first()).toBeVisible()
            if (touch) {
                const transport = page.locator("[data-part='app'] > [data-part='transport']")
                await expect(transport.locator("[data-part='btn-cast']")).toBeVisible()
                await expect(transport.locator("[data-part='btn-item-menu']")).toBeVisible()
            }
        },
    }
}

for (const target of shippedThemeTargets()) {
    for (const pointing of pointings) {
        const title = `${target.name} (${target.variant}) with ${pointing.name}`
        test(`keeps the parts of the transport bar apart in ${title}`, async ({ browser, request, cleanup }) => {
            test.fixme(
                pointing.touch && target.theme === 'backstage',
                'The modes of Backstage run out of the bar at 1024 to 1080px with all buttons (#419)',
            )
            test.setTimeout(180_000)
            let profile: ThemeProfile | undefined
            cleanup(() => deleteThemeProfile(request, profile))
            profile = await createThemeProfile(
                request,
                target,
                pointing.touch ? 'transport-touch' : 'transport',
            )
            const views = [transportView(pointing.touch)]
            await visitThemeViews(browser, request, target, profile, views, async (page) => {
                const actions = page.locator(
                    "[data-part='app'] > [data-part='transport'] > [data-part='now-playing-actions']",
                )
                await expect(actions).not.toHaveAttribute('data-state', /\bempty\b/)

                const problems: string[] = []
                for (const width of widths) {
                    await page.setViewportSize({ width, height: 800 })
                    // Measured until the layout of the new width settled (fonts, the marquee).
                    let found: string[] = []
                    await expect
                        .poll(async () => {
                            found = problemsOf(await measure(page), width)
                            return found
                        }, `${target.theme} ${target.variant} at ${width}px`)
                        .toEqual([])
                        .catch(() => problems.push(...found))
                }
                expect(problems, `${target.theme} ${target.variant}`).toEqual([])
            })
        })
    }
}

/** Desktop widths at which the bar shows "Nothing playing" in full while nothing plays. */
const idleWidths = [1024, 1194, 1280, 1440, 1920]

const idleView: ThemeView = {
    name: 'transport-idle',
    device: 'desktop',
    stable: true,
    player: 'none',
    async open(page) {
        await page.goto('/settings')
        await expect(page.locator("[data-part='theme-option']").first()).toBeVisible()
    },
}

/**
 * State of the marquee of a title once it measured the window width: the marquee measures in a
 * ResizeObserver after the layout of a frame and until then keeps the state of the previous width.
 * Waits for the width, then for two frames (the layout with the observer, then the update).
 */
function readMarquee(
    title: Element,
    width: number,
): Promise<{ state: string; text: number; box: number }> {
    const marquee = title.querySelector<HTMLElement>("[data-part='marquee']")
    return new Promise((resolve) => {
        const frames = (count: number) =>
            requestAnimationFrame(() => {
                if (window.innerWidth !== width) {
                    frames(2)
                } else if (count > 1) {
                    frames(count - 1)
                } else {
                    resolve({
                        state: marquee?.dataset.state ?? '',
                        text: marquee?.scrollWidth ?? 0,
                        box: title.clientWidth,
                    })
                }
            })
        frames(2)
    })
}

// While nothing plays, heart and stars of the bar are gone and "Nothing playing" is all the bar
// tells about the song: it shows in full on the desktop (the marquee of the title fits), instead
// of resting cut off before it scrolls, as in Backstage on the iPad held sideways (1194px).
for (const target of shippedThemeTargets()) {
    test(`shows that nothing plays in full in ${target.name} (${target.variant})`, async ({
        browser,
        request,
        cleanup,
    }) => {
        test.setTimeout(120_000)
        let profile: ThemeProfile | undefined
        cleanup(() => deleteThemeProfile(request, profile))
        profile = await createThemeProfile(request, target, 'idle')
        await visitThemeViews(browser, request, target, profile, [idleView], async (page) => {
            const title = page.locator(
                "[data-part='app'] > [data-part='transport'] [data-part='now-playing-title']",
            )
            await expect(title).toHaveText('Nothing playing')
            // The text has its final width only with the fonts of the theme.
            await page.evaluate(async () => {
                await document.fonts.ready
            })
            const cut: string[] = []
            for (const width of idleWidths) {
                await page.setViewportSize({ width, height: 800 })
                const reading = await title.evaluate(readMarquee, width)
                if (!/\bfit\b/.test(reading.state)) {
                    cut.push(
                        `${width}px (${reading.state}, text ${reading.text}px in ${reading.box}px)`,
                    )
                }
            }
            expect(cut, `${target.theme} ${target.variant}: "Nothing playing" cut at`).toEqual([])
        })
    })
}
