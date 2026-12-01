import { expect, test, type Page } from './helpers/test'
import { send, sessionHeaders } from '../screenshots/helpers'
import {
    shippedThemeTargets,
    themeContextOptions,
    targetKey,
    type ThemeDevice,
} from '../screenshots/themes'
import { adminToken, deleteUser, uniqueSuffix } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'

// The indicator of the administration navigation lies on the current page in every shipped theme
// that shows it, on the desktop and on a phone. On the phone the navigation wraps onto several
// rows; the indicator must then sit on the row of the current page, not at the foot of the whole
// navigation (below another entry of the last row).

// The spec opens a desktop and a phone context of its own, so it runs in one project only.
test.skip(({ isMobile }) => isMobile, 'Opens its own desktop and phone contexts')

/** Pages of the administration on the first, the second and the last row of a phone. */
const pages = ['admin-library', 'admin-organize', 'admin-jobs', 'admin-users'] as const

interface Placement {
    /** Whether the theme shows the indicator at all. */
    readonly shown: boolean
    /** Number of rows the entries take. */
    readonly rows: number
    readonly indicator: { left: number; right: number; top: number; bottom: number }
    readonly entry: { left: number; right: number; top: number; bottom: number }
}

async function placement(page: Page): Promise<Placement> {
    return page.locator("[data-part='admin-nav']").evaluate((nav) => {
        const box = (element: Element) => {
            const rect = element.getBoundingClientRect()
            return { left: rect.left, right: rect.right, top: rect.top, bottom: rect.bottom }
        }
        const indicator = nav.querySelector(":scope > [data-part='indicator']")!
        const entry = nav.querySelector("[aria-current='page']")!
        const items = [...nav.querySelectorAll(":scope > [data-part='admin-nav-item']")]
        const rows = new Set(items.map((item) => Math.round(item.getBoundingClientRect().top)))
        return {
            shown: getComputedStyle(indicator).display !== 'none',
            rows: rows.size,
            indicator: box(indicator),
            entry: box(entry),
        }
    })
}

/** Whether the indicator lies on the entry: its middle within the entry, its height inside it. */
function onEntry({ indicator, entry }: Placement): boolean {
    const middle = (indicator.left + indicator.right) / 2
    return (
        indicator.right > indicator.left &&
        middle >= entry.left &&
        middle <= entry.right &&
        indicator.top >= entry.top - 1 &&
        indicator.bottom <= entry.bottom + 1
    )
}

for (const target of shippedThemeTargets()) {
    const title =
        'places the indicator of the administration navigation on the current page in ' +
        `${target.name} (${target.variant})`
    test(title, async ({ browser, request }) => {
        test.setTimeout(120_000)
        // Not the name of the theme profile at the start, which the theme regression looks for.
        const name = `Nav Indicator ${targetKey(target)} ${uniqueSuffix()}`
        const created = await request.post('/api/v1/users', {
            data: { name, role: 'Admin' },
            headers: { Authorization: `Bearer ${await adminToken(request)}` },
        })
        expect(created.status(), await created.text()).toBe(201)
        const id = (await created.json()).id as string
        try {
            const headers = await sessionHeaders(request, id)
            await send(request, headers, 'patch', '/api/v1/me/settings', {
                language: 'en',
                theme: {
                    id: target.theme,
                    appearance: target.variant === 'dark' ? 'Dark' : 'Light',
                },
            })

            for (const device of ['desktop', 'phone'] as ThemeDevice[]) {
                const context = await browser.newContext(
                    themeContextOptions(device, target.variant),
                )
                try {
                    const page = await context.newPage()
                    await page.goto('/profiles')
                    await profileTile(page, name).click()
                    await expect(page).toHaveURL(homeUrl)
                    await expect(page.locator(':root')).toHaveAttribute('data-theme', target.theme)
                    await page.goto('/admin/library')
                    await page.evaluate(() => document.fonts.ready)

                    const navigation = page.locator("[data-part='admin-nav']")
                    const label = `${target.theme} ${target.variant} ${device}`
                    if (device === 'phone') {
                        // The case of the fault: the navigation wraps onto several rows.
                        await expect
                            .poll(async () => (await placement(page)).rows, label)
                            .toBeGreaterThan(1)
                    }

                    for (const item of pages) {
                        await navigation.locator(`[data-item='${item}']`).click()
                        await expect(navigation.locator("[aria-current='page']")).toHaveAttribute(
                            'data-item',
                            item,
                        )
                        if (!(await placement(page)).shown) {
                            continue
                        }

                        await expect
                            .poll(async () => {
                                const current = await placement(page)
                                return onEntry(current) ? 'on the entry' : JSON.stringify(current)
                            }, `${label} ${item}`)
                            .toBe('on the entry')
                    }
                } finally {
                    await context.close()
                }
            }
        } finally {
            await deleteUser(request, id)
        }
    })
}
