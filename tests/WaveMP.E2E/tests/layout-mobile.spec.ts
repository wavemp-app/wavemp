import { expect, test, type Locator, type Page } from './helpers/test'

// Fixed mobile base (below 64rem): bottom navigation, drawer, mini player and full-screen player.
test.skip(({ isMobile }) => !isMobile, 'Mobile layout only')

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

/** The box of a visible part; measured inside toPass, so the layout may still settle. */
async function box(locator: Locator) {
    await expect(locator).toBeVisible()
    const result = await locator.boundingBox()
    expect(result).not.toBeNull()
    return result!
}

test('shows the bottom navigation instead of tabs, history and sidebar', async ({ page }) => {
    await page.goto('/library/songs')
    const viewport = page.viewportSize()!

    const bottomNav = part(page, 'bottom-nav')
    await expect(bottomNav).toBeVisible()
    await expect(part(page, 'bottom-nav-item')).toHaveCount(4)
    await expect(async () => {
        const navBox = await box(bottomNav)
        expect(navBox.y + navBox.height).toBeCloseTo(viewport.height, 0)
    }).toPass()
    await expect(part(page, 'bottom-nav-item').filter({ hasText: 'Library' })).toHaveAttribute(
        'aria-current',
        'page',
    )

    for (const name of ['tabs', 'nav-history', 'sidebar', 'breadcrumb', 'mode-switch']) {
        await expect(part(page, name), name).toBeHidden()
    }
    for (const name of [
        'btn-menu',
        'logo',
        'server-status',
        'btn-profile',
        'search',
        'content-title',
    ]) {
        await expect(part(page, name), name).toBeVisible()
    }
})

test('places the review inbox of the admin before the server status', async ({ page }) => {
    await page.goto('/library/songs')

    // Measured once the layout settled (the logo, fonts and the data of the page arrive later).
    await expect(async () => {
        const header = await box(part(page, 'header'))
        const logo = await box(part(page, 'logo'))
        const inbox = await box(part(page, 'btn-review-inbox'))
        const status = await box(part(page, 'server-status'))
        const profile = await box(part(page, 'btn-profile'))

        expect(inbox.y).toBeGreaterThanOrEqual(header.y)
        expect(inbox.y + inbox.height).toBeLessThanOrEqual(header.y + header.height)
        expect(inbox.x).toBeGreaterThanOrEqual(logo.x + logo.width)
        expect(inbox.x + inbox.width).toBeLessThanOrEqual(status.x)
        expect(status.x + status.width).toBeLessThanOrEqual(profile.x)
        expect(profile.x + profile.width).toBeLessThanOrEqual(header.x + header.width)
    }).toPass()
})

test('opens the sidebar as a drawer', async ({ page }) => {
    await page.goto('/library/songs')
    const sidebar = part(page, 'sidebar')
    const menu = part(page, 'btn-menu')

    await expect(menu).toHaveAttribute('aria-expanded', 'false')
    await menu.click()

    await expect(sidebar).toHaveAttribute('data-state', 'open expanded')
    await expect(sidebar).toBeVisible()
    await expect(part(page, 'tree')).toBeVisible()
    await expect(menu).toHaveAttribute('aria-expanded', 'true')

    const viewport = page.viewportSize()!
    await part(page, 'sidebar-backdrop').click({
        position: { x: viewport.width - 10, y: viewport.height / 2 },
    })

    await expect(sidebar).toHaveAttribute('data-state', 'closed expanded')
    await expect(sidebar).toBeHidden()

    // Choosing an entry navigates and closes the drawer.
    await menu.click()
    await page.getByRole('treeitem', { name: 'Album', exact: true }).click()
    await expect(page).toHaveURL(/\/library\/albums$/)
    await expect(sidebar).toBeHidden()
})

test('shows the transport as mini player above the bottom navigation', async ({ page }) => {
    await page.goto('/library/songs')

    await expect(async () => {
        const transport = await box(part(page, 'transport'))
        const bottomNav = await box(part(page, 'bottom-nav'))
        expect(transport.y + transport.height).toBeCloseTo(bottomNav.y, 0)
    }).toPass()

    await expect(part(page, 'now-playing-mini')).toBeVisible()
    await expect(part(page, 'btn-play')).toBeVisible()
    for (const name of ['btn-shuffle', 'btn-repeat', 'btn-stop', 'btn-prev', 'btn-next']) {
        await expect(part(page, name), name).toBeHidden()
    }
    await expect(part(page, 'btn-collapse')).toBeHidden()
})

test('expands the mini player to a full-screen player', async ({ page }) => {
    await page.goto('/library/songs')
    const viewport = page.viewportSize()!
    const transport = part(page, 'transport')

    await part(page, 'now-playing-mini').click()

    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    // In place once it has moved in.
    await expect(async () => {
        const expanded = await box(transport)
        expect(expanded.x).toBe(0)
        expect(expanded.y).toBe(0)
        expect(expanded.width).toBeCloseTo(viewport.width, 0)
        expect(expanded.height).toBeCloseTo(viewport.height, 0)
    }).toPass()
    for (const name of ['btn-collapse', 'btn-shuffle', 'btn-repeat', 'btn-prev', 'btn-next']) {
        await expect(part(page, name), name).toBeVisible()
    }
    await expect(part(page, 'volume')).toBeVisible()

    await part(page, 'btn-collapse').click()

    await expect(transport).not.toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(part(page, 'btn-collapse')).toBeHidden()
})

test('keeps the mobile base when a theme tries to change it', async ({ page }) => {
    await page.goto('/library/songs')
    const viewport = page.viewportSize()!

    // Theme rules have no cascade layer; even with !important they lose against the mobile base.
    await page.addStyleTag({
        content: `[data-part=app] { grid-template-areas: "content" !important; }
            [data-part=tabs] { display: flex !important; }
            [data-part=bottom-nav] { display: none !important; }`,
    })

    const bottomNav = part(page, 'bottom-nav')
    await expect(bottomNav).toBeVisible()
    await expect(async () => {
        const navBox = await box(bottomNav)
        expect(navBox.y + navBox.height).toBeCloseTo(viewport.height, 0)
    }).toPass()
    await expect(part(page, 'tabs')).toBeHidden()
})

test('never scrolls the app when a part of a theme reaches beyond it', async ({ page }) => {
    await page.goto('/library/songs')
    const rows = page.locator("[data-part='content'] [data-part='list-row']")
    await expect(rows.first()).toBeVisible()

    // A part of a theme that sticks out below the screen, like the indicator of the bottom
    // navigation of Accent, which once reached one pixel below it. A row near the end of the
    // content, scrolled to its start, needs more than the content can scroll; the rest moved the
    // whole app up (header, mini player and bottom navigation), as a click that Playwright retries
    // scrolls its element (block "center" or "start").
    await page.addStyleTag({
        content: `[data-part=bottom-nav] { position: relative !important; }
            [data-part=bottom-nav] > [data-part=indicator] {
                display: block !important;
                position: absolute !important;
                inset: auto 0 -2rem !important;
                block-size: 3rem !important;
            }`,
    })
    const app = page.locator("[data-part='app']")
    const header = await box(part(page, 'header'))
    await rows.last().evaluate((row) => row.scrollIntoView({ block: 'start', behavior: 'instant' }))
    await expect.poll(() => app.evaluate((element) => element.scrollTop)).toBe(0)

    // Neither does a script that scrolls the app itself.
    await app.evaluate((element) => element.scrollTo(0, 100))
    await expect.poll(() => app.evaluate((element) => element.scrollTop)).toBe(0)
    expect((await box(part(page, 'header'))).y).toBe(header.y)
})
