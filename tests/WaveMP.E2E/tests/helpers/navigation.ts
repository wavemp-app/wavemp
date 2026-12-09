import { expect, type Locator, type Page } from '@playwright/test'

/** Address of the home page, the start page after the profile selection. */
export const homeUrl = /^https?:\/\/[^/]+\/$/

/**
 * Full names of the entries of the main navigation: tabs on the desktop, bottom navigation on
 * mobile. An entry with a short label in the bottom navigation carries its full name as tooltip.
 */
export async function navigationLabels(page: Page): Promise<string[]> {
    const entries = page
        .locator("[data-part='tab'], [data-part='bottom-nav-item']")
        .filter({ visible: true })
    await expect(entries).toHaveCount(4)
    return entries.evaluateAll((items) =>
        items.map(
            (item) =>
                item.getAttribute('title') ??
                item.querySelector(":scope > [data-part='label']")?.textContent ??
                '',
        ),
    )
}

/** The profile button in the header of the app. */
export function profileButton(page: Page): Locator {
    return page.locator("[data-part='app'] [data-part='btn-profile']")
}

/** Opens the profile menu and chooses an entry (settings, administration, switch-profile). */
export async function chooseFromProfileMenu(page: Page, item: string): Promise<void> {
    await profileButton(page).click()
    await page.locator(`[data-part='context-menu'] [data-item='${item}']`).click()
}

/**
 * The tile of a profile on the profile selection, found by its whole name: a profile of another
 * test whose name starts with the same words (the theme regression's "Backstage Dark" and the
 * bottom navigation's "Backstage Dark Bar 1x2y3z") is never a second match.
 */
export function profileTile(page: Page, name: string): Locator {
    const whole = new RegExp(`^\\s*${name.replace(/[.*+?^${}()|[\]\\]/g, '\\$&')}\\s*$`)
    return page.locator("[data-part='profile-tile']").filter({
        has: page.locator("[data-part='label']", { hasText: whole }),
    })
}

export function builtInAdminTile(page: Page): Locator {
    return page.locator("[data-part='profile-tile'][data-state~='built-in']")
}

/** The navigation of the administration. */
export function adminNavItem(page: Page, item: string): Locator {
    return page.locator(`[data-part='admin-nav'] [data-item='${item}']`)
}
