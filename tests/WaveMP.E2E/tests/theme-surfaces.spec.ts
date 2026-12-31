import { expect, test, type Locator, type Page } from './helpers/test'
import { send, sessionHeaders } from '../screenshots/helpers'
import { shippedThemeTargets, targetKey } from '../screenshots/themes'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { savePausedQueue } from './helpers/player'
import { emptyStorageState } from './helpers/storage'

// In the themes whose surfaces over the page are glass (glassThemes), these surfaces (the drawer,
// the player, the tab bar, the menus) stay readable without a blur behind them, in each variant. Glass is a tint
// with a backdrop blur, but the blur is not always there: browsers without backdrop-filter draw
// none, and an element that gets no backdrop for it (an ancestor with a filter, an opacity or a
// mask) blurs nothing; in the WebKit of the Playwright image the page under the player of Petal
// showed sharp. So the tint alone must keep the page behind faint: text of the page under the
// surface may differ from the page around it at most by ghostLimit, and the text of the surface
// keeps 4.5:1 over both (WCAG 2.2, 1.4.3). A surface that lets the page through (any transparency
// in its background) also has a backdrop blur, so what shows through is soft. The check reads the
// computed colors of the surface, its text and the page, not the pixels, so it does not depend on
// the blur of the browser.
//
// Other themes draw their player and tab bar in rows of their own or paint them with the areas
// around them, so the colors of the surface alone do not tell what lies behind it; such a theme
// lists only its surfaces that are glass over the page (Accent and Clear Glass: the menus and the
// drawer), and the others join once they are glass over the page as well.

test.use({ storageState: emptyStorageState })

/** A surface over the page: the player, the tab bar of phones, a menu, the drawer of phones. */
type SurfaceName = 'transport' | 'bottom-nav' | 'context-menu' | 'drawer'

// The themes with surfaces that are glass over the page, and those surfaces.
const glassThemes: Readonly<Record<string, readonly SurfaceName[]>> = {
    accent: ['context-menu', 'drawer'],
    'clear-glass': ['context-menu', 'drawer'],
    petal: ['transport', 'bottom-nav', 'context-menu', 'drawer'],
}

// A test for every variant of these themes, one after another in one worker (see "Tests under
// load" in the README).
test.describe.configure({ mode: 'default' })

/**
 * Largest contrast between text of the page under a surface and the page around it, seen through
 * the tint of the surface: 1.25:1 keeps a line of page text a faint shadow. The player of Petal
 * reached 1.28:1 with 88 % white over black text and 1.55:1 with 86 % gray over white text, and
 * the page under it read as a second line of text.
 */
const ghostLimit = 1.25

/** Contrast of the text of a surface over the page behind it, in both colors of the page. */
const textMinimum = 4.5

interface Surface {
    /** Background color of the surface; red, green, blue from 0 to 255, alpha from 0 to 1. */
    readonly color: [number, number, number, number]
    /** Colors of the gradients of its background image, each one possibly the thinnest spot. */
    readonly stops: [number, number, number, number][]
    /** Whether a picture (url) is part of the background, whose transparency is not known. */
    readonly picture: boolean
    readonly text: [number, number, number, number]
    readonly blur: string
}

interface Reading {
    readonly surface: Surface
    /** Background and text color of the page under the surface, opaque. */
    readonly page: {
        background: [number, number, number]
        text: [number, number, number]
    }
}

/** The colors of a surface and of the page behind it. Runs in the page. */
async function readingOf(surface: Locator): Promise<Reading> {
    return surface.evaluate((element) => {
        type Rgba = [number, number, number, number]
        const probe = document.createElement('span')
        document.body.append(probe)
        // Every color the browser computes, also color(srgb ...) and color-mix(), as rgba.
        const parse = (value: string): Rgba => {
            probe.style.color = value
            const computed = getComputedStyle(probe).color
            const srgb = /color\(srgb ([^)]*)\)/.exec(computed)
            const parts = (srgb ?? /rgba?\(([^)]*)\)/.exec(computed))?.[1]
                ?.split(/[\s,/]+/)
                .filter(Boolean)
                .map(parseFloat) ?? [0, 0, 0, 0]
            const [red = 0, green = 0, blue = 0, alpha = 1] = parts
            const scale = srgb ? 255 : 1
            return [red * scale, green * scale, blue * scale, alpha]
        }
        const over = (top: Rgba, below: Rgba): Rgba => {
            const alpha = top[3] + below[3] * (1 - top[3])
            if (alpha === 0) {
                return [0, 0, 0, 0]
            }
            const mix = (index: number) =>
                (top[index]! * top[3] + below[index]! * below[3] * (1 - top[3])) / alpha
            return [mix(0), mix(1), mix(2), alpha]
        }
        // The opaque background of an element: its color over those of its ancestors.
        const opaqueBackground = (start: Element | null): Rgba => {
            let color: Rgba = [0, 0, 0, 0]
            for (let node = start; node && color[3] < 1; node = node.parentElement) {
                color = over(color, parse(getComputedStyle(node).backgroundColor))
            }
            return over(color, [255, 255, 255, 1])
        }

        const style = getComputedStyle(element)
        const image = style.backgroundImage
        const stops = image === 'none' ? [] : (image.match(/(?:rgba?|color)\([^)]*\)/g) ?? [])
        const page = document.querySelector("[data-part='app'] > [data-part='content']")
        const reading = {
            surface: {
                color: parse(style.backgroundColor),
                stops: stops.map(parse),
                picture: image.includes('url('),
                text: parse(style.color),
                blur:
                    style.backdropFilter && style.backdropFilter !== 'none'
                        ? style.backdropFilter
                        : style.getPropertyValue('-webkit-backdrop-filter') || 'none',
            },
            page: {
                background: opaqueBackground(page).slice(0, 3) as [number, number, number],
                text: parse(page ? getComputedStyle(page).color : '#000000').slice(0, 3) as [
                    number,
                    number,
                    number,
                ],
            },
        }
        probe.remove()
        return reading
    })
}

/** Relative luminance of WCAG 2 of an opaque color. */
function luminance([red, green, blue]: readonly number[]): number {
    const linear = (channel: number) => {
        const value = channel / 255
        return value <= 0.04045 ? value / 12.92 : ((value + 0.055) / 1.055) ** 2.4
    }
    return 0.2126 * linear(red!) + 0.7152 * linear(green!) + 0.0722 * linear(blue!)
}

function contrast(a: readonly number[], b: readonly number[]): number {
    const [light, dark] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number]
    return (light + 0.05) / (dark + 0.05)
}

/** A color with alpha over an opaque one. */
function over(top: readonly number[], below: readonly number[]): number[] {
    const alpha = top[3]!
    return [0, 1, 2].map((index) => top[index]! * alpha + below[index]! * (1 - alpha))
}

/** The surface over an opaque color, at each stop of its gradients (or its color alone). */
function surfaceOver(surface: Surface, below: readonly number[]): number[][] {
    const base = over(surface.color, below)
    return surface.stops.length === 0 ? [base] : surface.stops.map((stop) => over(stop, base))
}

/** Alpha of the surface where it is thinnest. */
function opacityOf(surface: Surface): number {
    const thinnest = surface.stops.length === 0 ? 0 : Math.min(...surface.stops.map((s) => s[3]))
    return 1 - (1 - surface.color[3]) * (1 - thinnest)
}

/** What is wrong with a surface over the page, or an empty list. */
function problemsOf(reading: Reading): string[] {
    const { surface, page } = reading
    if (surface.picture) {
        return []
    }

    const onBackground = surfaceOver(surface, page.background)
    const onText = surfaceOver(surface, page.text)
    const ghost = Math.max(...onBackground.map((color, index) => contrast(color, onText[index]!)))
    const text = Math.min(
        ...[...onBackground, ...onText].map((color) => contrast(over(surface.text, color), color)),
    )
    const problems: string[] = []
    if (ghost > ghostLimit) {
        problems.push(`page text shows through at ${ghost.toFixed(2)}:1 (at most ${ghostLimit}:1)`)
    }
    if (text < textMinimum) {
        problems.push(`its text reaches ${text.toFixed(2)}:1 over the page (${textMinimum}:1)`)
    }
    if (opacityOf(surface) < 0.999 && surface.blur === 'none') {
        problems.push('it lets the page through without a backdrop blur')
    }
    return problems
}

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] > [data-part='${name}']`)
}

for (const target of shippedThemeTargets().filter((item) => item.theme in glassThemes)) {
    const glass = new Set(glassThemes[target.theme])
    test(`keeps the surfaces over the page readable without blur in ${targetKey(target)}`, async ({
        page,
        request,
        isMobile,
        cleanup,
    }) => {
        let user: TestUser | undefined
        cleanup(async () => {
            if (user) {
                await deleteUser(request, user.id)
            }
        })
        user = await createUser(request, `Surfaces ${targetKey(target)} ${uniqueSuffix()}`)
        await savePausedQueue(page, request, user.id, {
            trackIds: [await findTrackId(request, 'First Song')],
        })
        await send(
            request,
            await sessionHeaders(request, user.id),
            'patch',
            '/api/v1/me/settings',
            {
                theme: {
                    id: target.theme,
                    appearance: target.variant === 'dark' ? 'Dark' : 'Light',
                },
            },
        )

        await page.goto('/profiles')
        await profileTile(page, user.name).click()
        await expect(page).toHaveURL(homeUrl)
        await expect(page.locator(':root')).toHaveAttribute('data-theme', target.theme)
        await expect(page.locator(':root')).toHaveAttribute('data-theme-variant', target.variant)
        await page.goto('/library/songs')
        const row = page.locator("[data-part='list-row']").filter({ hasText: 'Second Song' })
        await expect(row.first()).toBeVisible()
        await expect(part(page, 'transport').locator("[data-part='now-playing-title']")).toHaveText(
            'First Song',
        )

        const surfaces: [string, Locator][] = []
        if (glass.has('transport')) {
            surfaces.push(['transport', part(page, 'transport')])
        }
        if (isMobile && glass.has('bottom-nav')) {
            surfaces.push(['bottom-nav', part(page, 'bottom-nav')])
        }
        const menu = page.locator("[data-part='context-menu'][data-state='open']")
        if (isMobile) {
            await row.first().locator("[data-part='btn-item-menu']").tap()
        } else {
            await row.first().click({ button: 'right' })
        }
        await expect(menu).toBeVisible()
        if (glass.has('context-menu')) {
            surfaces.push(['context-menu', menu])
        }

        // The colors follow the theme with its transitions.
        const check = async (name: string, surface: Locator) =>
            expect
                .soft(async () => {
                    expect(problemsOf(await readingOf(surface)), `${name}`).toEqual([])
                })
                .toPass({ timeout: 5_000 })
        for (const [name, surface] of surfaces) {
            await check(name, surface)
        }
        await page.keyboard.press('Escape')
        await expect(menu).toHaveCount(0)

        if (isMobile && glass.has('drawer')) {
            await page.locator("[data-part='header'] > [data-part='btn-menu']").click()
            const drawer = part(page, 'sidebar')
            await expect(drawer).toHaveAttribute('data-state', /\bopen\b/)
            await check('sidebar (drawer)', drawer)
        }
    })
}
