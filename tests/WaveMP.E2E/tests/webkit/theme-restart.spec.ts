import { expect, test, type APIRequestContext, type Cleanup, type Page } from '../helpers/test'
import { createUser, deleteUser, findTrackId, uniqueSuffix } from '../helpers/api'
import { profileTile } from '../helpers/navigation'
import { savePausedQueue } from '../helpers/player'
import { chooseTheme } from '../helpers/settings'
import { emptyStorageState } from '../helpers/storage'

// The installed app on the iPad keeps the color of its status bar from its start while it runs,
// so the app starts once more by itself after the theme was changed on the settings page
// (src/themes/launchStatusBar.ts); the iPhone repaints its status bar at once and a tab of Safari
// has no status bar of the app, so there nothing restarts. In WebKit with the screen of an iPhone
// and an iPad (projects "webkit-iphone" and "webkit-ipad"; their user agents name the device).
// Playwright cannot start WebKit as installed app, so an init script reports it as iOS does
// (navigator.standalone). Whether the restart really repaints the status bar can only be seen in
// iOS itself: scripts/ios-simulators.ps1 photographs it (README, "iOS simulators").
//
// Each test has a profile of its own in Midnight Dark, with a queue that waits paused on the
// device of the page; a marker on the window tells whether the page was loaded again. That the
// page is not loaded again is checked after more than the pause the app waits after a change
// (restartSettleMilliseconds, one second) and the save of the change; the restart itself is
// awaited as a state of the page.

test.use({ serviceWorkers: 'block', storageState: emptyStorageState, locale: 'en-US' })

/** Longer than the pause after a change before the app starts again, and its saves. */
const restartWindow = 4_000

/** Reports the page as installed app, as iOS does for a web app on the Home Screen. */
async function emulateInstalledApp(page: Page): Promise<void> {
    await page.addInitScript(() => {
        Object.defineProperty(Navigator.prototype, 'standalone', {
            configurable: true,
            get: () => true,
        })
    })
}

/** Opens the settings page with a profile of its own, whose queue waits paused at First Song. */
async function openSettings(
    page: Page,
    request: APIRequestContext,
    cleanup: Cleanup,
): Promise<string> {
    const user = await createUser(request, `Theme Restart ${uniqueSuffix()}`)
    cleanup(() => deleteUser(request, user.id))
    await savePausedQueue(page, request, user.id, {
        trackIds: [await findTrackId(request, 'First Song')],
    })
    const token = (
        await (await request.post('/api/v1/sessions', { data: { profileId: user.id } })).json()
    ).token as string
    const settings = await request.patch('/api/v1/me/settings', {
        data: { theme: { id: 'midnight', appearance: 'Dark' } },
        headers: { Authorization: `Bearer ${token}` },
    })
    expect(settings.ok(), await settings.text()).toBe(true)

    await page.goto('/profiles?redirect=/settings')
    await profileTile(page, user.name).click()
    await expect(page.locator("[data-part='theme-option']").first()).toBeVisible()
    await expect(page.locator(':root')).toHaveAttribute('data-theme', 'midnight')
    await expect(page.locator("[data-part='now-playing-title']").first()).toHaveText('First Song')
    return token
}

/** Marks the page, so a load of it again is seen: the marker is gone then. */
async function markPage(page: Page): Promise<void> {
    await page.evaluate(() => {
        ;(window as Window & { wavempMarker?: boolean }).wavempMarker = true
    })
}

/**
 * Whether the marker is still on the page. A load of the page again while the marker is read
 * destroys the context of the reading; the page was loaded again then, so the marker is gone.
 * Every other error fails the test.
 */
async function isMarked(page: Page): Promise<boolean> {
    try {
        return await page.evaluate(
            () => (window as Window & { wavempMarker?: boolean }).wavempMarker === true,
        )
    } catch (error) {
        if (error instanceof Error && error.message.includes('Execution context was destroyed')) {
            return false
        }
        throw error
    }
}

test.describe('restart of the installed app after a change of the theme', () => {
    test('starts the app on the iPad once and keeps page, theme and queue', async ({
        page,
        request,
        cleanup,
    }, testInfo) => {
        test.skip(testInfo.project.name !== 'webkit-ipad', 'the installed app on the iPad')
        await emulateInstalledApp(page)
        const token = await openSettings(page, request, cleanup)
        let loads = 0
        page.on('load', () => loads++)
        await markPage(page)

        await chooseTheme(page, 'daylight')

        await expect.poll(() => isMarked(page), { timeout: 15_000 }).toBe(false)
        await expect(page).toHaveURL(/\/settings$/)
        await expect(page.locator(':root')).toHaveAttribute('data-theme', 'daylight')
        await expect(
            page.locator("[data-part='theme-option'][data-item='daylight']"),
        ).toHaveAttribute('aria-checked', 'true')
        await expect(page.locator("[data-part='now-playing-title']").first()).toHaveText(
            'First Song',
        )
        const saved = await request.get('/api/v1/me/settings', {
            headers: { Authorization: `Bearer ${token}` },
        })
        expect((await saved.json()).theme.id).toBe('daylight')

        // Once: the app started with the new theme does not start again by itself.
        await markPage(page)
        await page.waitForTimeout(restartWindow)
        expect(await isMarked(page)).toBe(true)
        expect(loads).toBe(1)
    })

    test('does not start the app again on the iPhone', async ({
        page,
        request,
        cleanup,
    }, testInfo) => {
        test.skip(testInfo.project.name !== 'webkit-iphone', 'the installed app on the iPhone')
        await emulateInstalledApp(page)
        await openSettings(page, request, cleanup)
        await markPage(page)

        await chooseTheme(page, 'daylight')
        await page.waitForTimeout(restartWindow)

        expect(await isMarked(page)).toBe(true)
        await expect(page.locator(':root')).toHaveAttribute('data-theme', 'daylight')
    })

    test('does not start the page again in a tab of Safari on the iPad', async ({
        page,
        request,
        cleanup,
    }, testInfo) => {
        test.skip(testInfo.project.name !== 'webkit-ipad', 'a tab of Safari on the iPad')
        await openSettings(page, request, cleanup)
        await markPage(page)

        await chooseTheme(page, 'daylight')
        await page.waitForTimeout(restartWindow)

        expect(await isMarked(page)).toBe(true)
        await expect(page.locator(':root')).toHaveAttribute('data-theme', 'daylight')
    })
})
