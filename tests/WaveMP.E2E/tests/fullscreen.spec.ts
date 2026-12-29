import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { browserFullscreenElement, fullscreenControls, leaveFullscreen } from './helpers/fullscreen'
import { emptyStorageState } from './helpers/storage'

// The full screen of the video in Chromium: on the stage of Now Playing on the desktop (project
// "chromium") and in the full-screen player of an Android phone (project "mobile", a Pixel 7).
// Both have the Fullscreen API, so the video goes to the full screen of the browser
// (data-fullscreen="api"); the own full screen of the app, which the iPhone gets, is checked in
// tests/webkit/fullscreen.spec.ts, the visualization in visualization.spec.ts (it draws in
// software, so it runs alone). Loose Song has a video the browser plays as it is (60 seconds).
// The view of the player belongs to the profile, so each test selects a profile of its own.

test.use({ storageState: emptyStorageState })

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

/**
 * Waits until the controls of the full screen hide by themselves, then shows them again with a tap
 * (or a movement of the mouse) and leaves the full screen with their close button.
 */
async function leaveWithCloseButton(page: Page, container: Locator, touch: boolean): Promise<void> {
    await expect(fullscreenControls(container)).toHaveAttribute('data-state', 'hidden')
    await expect(container).toHaveAttribute('data-controls', 'hidden')
    await leaveFullscreen(page, container, touch)
}

let user: TestUser | undefined

async function selectOwnProfile(page: Page, request: APIRequestContext): Promise<void> {
    const profile = await createUser(request, `Full screen ${uniqueSuffix()}`)
    user = profile
    const session = await request.post('/api/v1/sessions', {
        data: { profileId: profile.id },
    })
    expect(session.status()).toBe(201)
    const response = await request.patch('/api/v1/me/settings', {
        headers: { Authorization: `Bearer ${(await session.json()).token}` },
        data: { playerViewMode: 'Video' },
    })
    expect(response.status()).toBe(200)
    await page.goto('/profiles')
    await profileTile(page, profile.name).click()
    await expect(page).toHaveURL(homeUrl)
}

/** Plays Loose Song, which has a video the browser plays as it is. */
async function playLooseSong(page: Page, request: APIRequestContext): Promise<void> {
    const id = await findTrackId(request, 'Loose Song')
    await page.goto(`/library/tracks/${id}`)
    await part(page, 'detail-actions').locator("[data-item='play']").click()
    await expect(part(page, 'now-playing-title').first()).toHaveText('Loose Song')
}

test.afterEach(async ({ request }) => {
    if (user) {
        await deleteUser(request, user.id)
        user = undefined
    }
})

test('shows the video of Now Playing in the full screen of the browser and leaves it', async ({
    page,
    request,
}, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'The stage of Now Playing on the desktop.')
    await selectOwnProfile(page, request)
    await playLooseSong(page, request)
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    const stage = part(page, 'video-stage')
    await expect(
        page.locator("[data-part='app'] [data-part='stage-view'][data-kind='video']"),
    ).toHaveAttribute('data-state', 'active')

    // The button of the video.
    await stage.locator("[data-part='btn-fullscreen']").click()
    await expect(stage).toHaveAttribute('data-fullscreen', 'api')
    await expect(stage).toHaveAttribute('data-state', 'fullscreen')
    await expect.poll(() => browserFullscreenElement(page)).toBe('video-stage')
    await expect(stage.locator("[data-part='btn-fullscreen']")).toBeHidden()
    await expect(fullscreenControls(stage)).toHaveAttribute('data-state', 'shown')
    await leaveWithCloseButton(page, stage, false)

    // The key F, and Escape.
    await page.keyboard.press('f')
    await expect(stage).toHaveAttribute('data-fullscreen', 'api')
    await page.keyboard.press('Escape')
    await expect(stage).not.toHaveAttribute('data-fullscreen')
    await expect.poll(() => browserFullscreenElement(page)).toBeNull()

    // The entry of the song menu; F leaves again.
    await part(page, 'stage-views').click({ button: 'right' })
    await page
        .locator("[data-part='context-menu'] [data-part='menu-item'][data-item='fullscreen']")
        .click()
    await expect(stage).toHaveAttribute('data-fullscreen', 'api')
    await page.keyboard.press('f')
    await expect(stage).not.toHaveAttribute('data-fullscreen')

    // When the browser leaves its full screen by itself, the stage follows.
    await stage.locator("[data-part='btn-fullscreen']").click()
    await expect(stage).toHaveAttribute('data-fullscreen', 'api')
    await page.evaluate(() => document.exitFullscreen())
    await expect(stage).not.toHaveAttribute('data-fullscreen')
})

test('shows the video of the full-screen player in full screen on Android and returns to it', async ({
    page,
    request,
}, testInfo) => {
    test.skip(testInfo.project.name !== 'mobile', 'The full-screen player of a phone.')
    await selectOwnProfile(page, request)
    await playLooseSong(page, request)
    const transport = page.locator("[data-part='app'] > [data-part='transport']")
    await part(page, 'now-playing-mini').click()
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(part(page, 'player-media')).toHaveAttribute('data-state', 'video')

    await part(page, 'btn-player-fullscreen').click()
    const stage = transport.locator(":scope > [data-part='video-stage']")
    await expect(stage).toHaveAttribute('data-fullscreen', 'api')
    await expect.poll(() => browserFullscreenElement(page)).toBe('video-stage')
    const viewport = page.viewportSize()!
    const box = (await stage.boundingBox())!
    expect(box.width).toBeCloseTo(viewport.width, 0)
    expect(box.height).toBeCloseTo(viewport.height, 0)
    await leaveWithCloseButton(page, stage, true)

    // Back in the full-screen player, which shows its video again.
    await expect(stage).toHaveCount(0)
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(part(page, 'player-media')).toHaveAttribute('data-state', 'video')

    // The entry of the song menu of the full-screen player.
    await transport.locator("[data-part='now-playing-actions'] [data-part='btn-item-menu']").click()
    await page
        .locator("[data-part='context-menu'] [data-part='menu-item'][data-item='fullscreen']")
        .click()
    await expect(stage).toHaveAttribute('data-fullscreen', 'api')
    await leaveWithCloseButton(page, stage, true)
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
})
