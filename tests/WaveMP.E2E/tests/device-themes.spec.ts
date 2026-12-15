import { expect, test, type Browser, type Locator, type Page, type Response } from './helpers/test'
import { createUser, deleteUser, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { chooseTheme, openSettings } from './helpers/settings'
import { emptyStorageState } from './helpers/storage'

// A theme per device (WMP-232) with two browsers of one profile: two browser contexts with empty
// storage, so each one is a device of its own. The profile uses Daylight on all devices; device A
// chooses Accent (dark) for itself only, device B keeps the theme of the profile, sees A in the
// list of the devices with their own theme and resets it there, which A follows at once. The
// profile is an own one, as the devices belong to it. The spec opens its own contexts, so it runs
// in the project "chromium" only.
test.beforeEach(({}, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Two desktop browsers of their own')
})

interface DeviceThemeAnswer {
    scope: 'Profile' | 'Device'
    theme: { id: string; appearance: string }
}

function root(page: Page): Locator {
    return page.locator(':root')
}

function scopeSegment(page: Page, scope: 'profile' | 'device'): Locator {
    return page.locator(`[data-field='theme-scope'] [data-part='segment'][data-item='${scope}']`)
}

function deviceThemeItems(page: Page): Locator {
    return page.locator("[data-part='device-themes'] [data-part='device-theme-item']")
}

function savesDeviceTheme(response: Response): boolean {
    return (
        response.request().method() === 'PUT' &&
        /^\/api\/v1\/me\/devices\/[^/]+\/theme$/.test(new URL(response.url()).pathname)
    )
}

/**
 * Does something on a page that saves the theme of its device and returns what the server stored.
 * The test reads the answer of the server: the body of the request is not visible to Playwright,
 * as the request leaves through the service worker of the app.
 */
async function savedDeviceTheme(
    page: Page,
    action: () => Promise<void>,
): Promise<DeviceThemeAnswer> {
    const saved = page.waitForResponse(savesDeviceTheme)
    await action()
    const response = await saved
    expect(response.ok(), 'saving the theme of the device').toBe(true)
    return (await response.json()) as DeviceThemeAnswer
}

/** Opens a new device (browser context) of the profile and waits until it registered. */
async function newDevice(browser: Browser, user: TestUser): Promise<Page> {
    const context = await browser.newContext({
        storageState: emptyStorageState,
        locale: 'en-US',
    })
    const page = await context.newPage()
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    await expect(page).toHaveURL(homeUrl)
    await expect(page.locator("[data-part='app'] [data-part='devices']")).toHaveAttribute(
        'data-state',
        /\bconnected\b/,
    )
    return page
}

test('shows a theme only on the device that chose it, from the first paint on', async ({
    browser,
    request,
    cleanup,
}) => {
    const user = await createUser(request, `Dana ${uniqueSuffix()} Devices`)
    cleanup(() => deleteUser(request, user.id))
    const a = await newDevice(browser, user)
    cleanup(() => a.context().close())
    const b = await newDevice(browser, user)
    cleanup(() => b.context().close())

    // The theme of the profile, on all devices.
    await openSettings(a)
    await expect(scopeSegment(a, 'profile')).toHaveAttribute('aria-checked', 'true')
    await chooseTheme(a, 'daylight')
    await expect(root(a)).toHaveAttribute('data-theme', 'daylight')

    // Device A chooses a theme for itself only; it starts as a copy of the theme of the profile.
    expect(await savedDeviceTheme(a, () => scopeSegment(a, 'device').click())).toEqual({
        scope: 'Device',
        theme: { id: 'daylight', appearance: 'System' },
    })
    await expect(scopeSegment(a, 'device')).toHaveAttribute('aria-checked', 'true')
    const accent = a.locator("[data-part='theme-option'][data-item='accent']")
    expect((await savedDeviceTheme(a, () => accent.click())).theme.id).toBe('accent')
    const dark = a.locator(
        "[data-field='theme-appearance'] [data-part='segment'][data-item='dark']",
    )
    expect(await savedDeviceTheme(a, () => dark.click())).toEqual({
        scope: 'Device',
        theme: { id: 'accent', appearance: 'Dark' },
    })
    await expect(root(a)).toHaveAttribute('data-theme', 'accent')
    await expect(root(a)).toHaveAttribute('data-theme-variant', 'dark')
    await expect(deviceThemeItems(a)).toHaveCount(1)
    await expect(deviceThemeItems(a).first()).toHaveAttribute('data-state', /\bcurrent\b/)

    // Device B keeps the theme of the profile and lists A with its own theme.
    await openSettings(b)
    await expect(root(b)).toHaveAttribute('data-theme', 'daylight')
    await expect(scopeSegment(b, 'profile')).toHaveAttribute('aria-checked', 'true')
    await expect(deviceThemeItems(b)).toHaveCount(1)
    await expect(deviceThemeItems(b).locator("[data-part='device-meta']")).toHaveText(
        'Accent, Dark',
    )

    // The first paint of A after a reload shows its own theme, never the theme of the profile.
    // The server sends the page with the default theme; the app sets the theme before it shows.
    await a.addInitScript(() => {
        const seen: string[] = []
        ;(window as unknown as { __wmpThemes: string[] }).__wmpThemes = seen
        new MutationObserver(() => {
            const theme = document.documentElement.dataset.theme ?? ''
            if (seen.at(-1) !== theme) {
                seen.push(theme)
            }
        }).observe(document, { attributeFilter: ['data-theme'], subtree: true })
    })
    await a.reload()
    await expect(root(a)).toHaveAttribute('data-theme', 'accent')
    await expect(a.locator("[data-part='app']")).toBeVisible()
    expect(
        await a.evaluate(() => (window as unknown as { __wmpThemes: string[] }).__wmpThemes),
    ).toEqual(['accent'])

    // B resets A to the theme of the profile; A follows at once.
    const reset = deviceThemeItems(b).locator("[data-item='reset-device-theme']")
    expect((await savedDeviceTheme(b, () => reset.click())).scope).toBe('Profile')
    await expect(deviceThemeItems(b)).toHaveCount(0)
    await expect(root(a)).toHaveAttribute('data-theme', 'daylight')
    await openSettings(a)
    await expect(scopeSegment(a, 'profile')).toHaveAttribute('aria-checked', 'true')
})
