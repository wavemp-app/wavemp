import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { send, sessionHeaders } from '../screenshots/helpers'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { savePausedQueue } from './helpers/player'
import { emptyStorageState } from './helpers/storage'

// Seeking on the video: a double click or double tap on the left half jumps back, on the right
// half forward, further clicks add up, and the full screen only opens through its button. With the
// synthetic test media of scripts/generate-media.sh: "Loose Song" has a WebM video the browser
// plays as it is and lasts 60 seconds. Every test uses a profile of its own with a saved queue
// that waits paused in the middle of the song, so the position only moves through the jumps.

test.use({ storageState: emptyStorageState, locale: 'en-US' })

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

/** The position of the player in seconds, as the seek bar of the transport tells it. */
async function position(page: Page): Promise<number> {
    const value = await part(page, 'seek').locator("[role='slider']").getAttribute('aria-valuenow')
    return Number(value)
}

/** The point of the video at a share of its width, in the middle of its height. */
async function at(video: Locator, share: number): Promise<{ x: number; y: number }> {
    const box = await video.boundingBox()
    expect(box).not.toBeNull()
    return { x: box!.width * share, y: box!.height / 2 }
}

/**
 * Taps the video at a share of its width several times in a row, as fast as a finger: the point is
 * taken once (after scrolling the video into view and once the video takes taps there), so no wait
 * for the element comes between the taps.
 */
async function tap(page: Page, video: Locator, share: number, times: number): Promise<void> {
    await video.scrollIntoViewIfNeeded()
    const box = await video.boundingBox()
    expect(box).not.toBeNull()
    const x = box!.x + box!.width * share
    const y = box!.y + box!.height / 2
    // Right after the view switches, the cover above the video still takes the taps.
    await expect
        .poll(() =>
            video.evaluate(
                (element, point) => element === document.elementFromPoint(point.x, point.y),
                { x, y },
            ),
        )
        .toBe(true)
    for (let count = 0; count < times; count++) {
        await page.touchscreen.tap(x, y)
    }
}

let user: TestUser

test.beforeEach(async ({ request }) => {
    user = await createUser(request, `Video seek ${uniqueSuffix()}`)
})

test.afterEach(async ({ request }) => {
    await deleteUser(request, user.id)
})

/**
 * Selects the profile of the test, waiting paused at 30 seconds of Loose Song, with the jump of
 * the profile, and opens Now Playing with its video.
 */
async function openVideoPaused(
    page: Page,
    request: APIRequestContext,
    seekSeconds = 10,
): Promise<Locator> {
    const id = await findTrackId(request, 'Loose Song')
    await savePausedQueue(page, request, user.id, {
        trackIds: [id],
        positionMilliseconds: 30_000,
    })
    await send(request, await sessionHeaders(request, user.id), 'patch', '/api/v1/me/settings', {
        playerViewMode: 'Video',
        video: { seekSeconds },
    })
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    await expect(page).toHaveURL(homeUrl)
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    await expect(part(page, 'stage')).toHaveAttribute('data-state', 'video')
    await expect.poll(() => position(page)).toBe(30)
    return part(page, 'video')
}

test('jumps back on the left half and forward on the right half, adding up', async ({
    page,
    request,
}, testInfo) => {
    const video = await openVideoPaused(page, request)
    const notice = part(page, 'video-stage').locator("[data-part='video-seek']")
    const touch = testInfo.project.name === 'mobile'

    if (touch) {
        await tap(page, video, 0.2, 2)
    } else {
        await video.dblclick({ position: await at(video, 0.2) })
    }

    // The notice keeps its direction and seconds while it fades out.
    await expect(notice).toHaveAttribute('data-kind', 'backward')
    await expect(notice.locator("[data-part='label']")).toHaveText('−10 s')
    await expect.poll(() => position(page)).toBe(20)
    await expect(notice).toHaveAttribute('data-state', 'idle')

    // Three quick clicks on the right half: two steps forward, with one seek at the end.
    if (touch) {
        await tap(page, video, 0.8, 3)
    } else {
        await video.click({ clickCount: 3, position: await at(video, 0.8) })
    }

    await expect(notice.locator("[data-part='label']")).toHaveText('+20 s')
    await expect.poll(() => position(page)).toBe(40)
    await expect(part(page, 'video-stage')).not.toHaveAttribute('data-state', 'fullscreen')
})

test('stops at the start of the song', async ({ page, request }) => {
    const video = await openVideoPaused(page, request, 15)

    await video.click({ clickCount: 4, position: await at(video, 0.1) })

    // The series stops growing at the start: two steps of 15 seconds reach it.
    await expect(
        part(page, 'video-stage').locator("[data-part='video-seek'] [data-part='label']"),
    ).toHaveText('−30 s')
    await expect.poll(() => position(page)).toBe(0)
})

test('opens the full screen only through its button', async ({ page, request }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Full screen of the stage on the desktop.')
    const video = await openVideoPaused(page, request)
    const stage = part(page, 'video-stage')

    await video.dblclick({ position: await at(video, 0.8) })
    await expect.poll(() => position(page)).toBe(40)
    await expect(stage).not.toHaveAttribute('data-state', 'fullscreen')
    expect(await page.evaluate(() => document.fullscreenElement)).toBeNull()

    await stage.locator("[data-part='btn-fullscreen']").click()
    await expect(stage).toHaveAttribute('data-state', 'fullscreen')

    // In full screen the halves jump as well.
    await video.dblclick({ position: await at(video, 0.2) })
    await expect.poll(() => position(page)).toBe(30)
    await expect(stage).toHaveAttribute('data-state', 'fullscreen')

    // Escape leaves it as well, which a test cannot press: the browser keeps that key for itself.
    await stage.locator("[data-part='btn-fullscreen']").click()
    await expect(stage).not.toHaveAttribute('data-state', 'fullscreen')
})

test('jumps with the arrows and J and L while the video has the focus', async ({
    page,
    request,
}, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Keys of a computer.')
    const video = await openVideoPaused(page, request, 15)
    const notice = part(page, 'video-stage').locator("[data-part='video-seek']")
    await video.focus()

    await page.keyboard.press('j')
    await expect.poll(() => position(page)).toBe(20)
    await page.keyboard.press('ArrowRight')
    await expect.poll(() => position(page)).toBe(25)
    // The next keys start a series of their own once the notice is gone.
    await expect(notice).toHaveAttribute('data-state', 'idle')
    await page.keyboard.press('l')
    await page.keyboard.press('l')
    await expect.poll(() => position(page)).toBe(45)
    await expect(notice.locator("[data-part='label']")).toHaveText('+20 s')

    // Elsewhere J and L do nothing, the arrows still jump 5 seconds.
    await page.evaluate(() => (document.activeElement as HTMLElement | null)?.blur())
    await page.keyboard.press('j')
    await page.keyboard.press('ArrowLeft')
    await expect.poll(() => position(page)).toBe(40)
})

test('jumps with a double tap in the expanded player of a phone', async ({
    page,
    request,
}, testInfo) => {
    test.skip(testInfo.project.name !== 'mobile', 'The expanded player of phones.')
    await openVideoPaused(page, request, 5)
    const transport = part(page, 'transport')
    await part(page, 'now-playing-mini').click()
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    const media = part(page, 'player-media')
    await expect(media).toHaveAttribute('data-state', 'video')
    const video = part(page, 'player-video')

    await tap(page, video, 0.2, 2)
    await expect(media.locator("[data-part='video-seek'] [data-part='label']")).toHaveText('−5 s')
    await expect.poll(() => position(page)).toBe(25)
    await expect(part(page, 'player-view-switch')).toHaveAttribute('data-state', 'closed')

    // A single tap still opens the choice of the view.
    await tap(page, video, 0.5, 1)
    await expect(part(page, 'player-view-switch')).toHaveAttribute('data-state', 'open')
    await expect.poll(() => position(page)).toBe(25)
})

test('chooses the jump in the settings', async ({ page, request }) => {
    await openVideoPaused(page, request)
    await page.goto('/settings')
    const field = page.locator("[data-field='video-seek']")
    await expect(field.locator("[data-item='10']")).toHaveAttribute('aria-checked', 'true')

    const saved = page.waitForResponse(
        (response) =>
            response.request().method() === 'PATCH' &&
            response.request().postDataJSON()?.video?.seekSeconds === 5,
    )
    await field.locator("[data-item='5']").click()
    expect((await saved).ok()).toBe(true)
    await expect(field.locator("[data-item='5']")).toHaveAttribute('aria-checked', 'true')

    await page.reload()
    await expect(page.locator("[data-field='video-seek'] [data-item='5']")).toHaveAttribute(
        'aria-checked',
        'true',
    )
})
