import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { send, sessionHeaders } from '../screenshots/helpers'
import { adminToken, createUser, deleteUser, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { emptyStorageState } from './helpers/storage'

// The queue on Now Playing with the synthetic test media of scripts/generate-media.sh: all songs
// of the library with audio, plus the first three once more, give a queue long enough to hide
// older played entries. Each test starts with a profile of its own whose saved playback state is
// that queue, paused on its sixth entry on the device of the page, so the player shows it as it
// left it. Building the queue in the page instead (a double click, the context menu three times
// and Next five times) took most of the time limit of a test on a busy machine, where every click
// took about two seconds, and is not what these tests check: adding to the queue and moving on are
// tested with the context menus and the player. The tests set the viewport of each device
// themselves, so they run in the project "chromium" only.
test.use({ storageState: emptyStorageState, locale: 'en-US' })

/** Key of the id of the device in the local storage of the web app (src/player/device.ts). */
const deviceIdKey = 'wavemp.device-id'

/** The profile of the running test. */
let listener: TestUser | null = null

test.beforeEach(async ({ request }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Sets the viewports of the devices itself')
    listener = await createUser(request, `Queue ${uniqueSuffix()}`)
})

test.afterEach(async ({ request }) => {
    if (listener) {
        await deleteUser(request, listener.id)
        listener = null
    }
})

const iPadLandscape = { width: 1180, height: 820 }
const iPhone = { width: 390, height: 844 }

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function queueItems(page: Page): Locator {
    return page.locator("[data-part='app'] [data-part='queue'] [data-part='queue-item']")
}

/** Ids of the songs of the library that have audio (songs with a video only cannot be queued). */
async function songsWithAudio(request: APIRequestContext): Promise<string[]> {
    const response = await request.get('/api/v1/tracks?limit=100', {
        headers: { Authorization: `Bearer ${await adminToken(request)}` },
    })
    expect(response.status()).toBe(200)
    const tracks = (await response.json()).items as { id: string; hasAudio: boolean }[]
    return tracks.filter((track) => track.hasAudio).map((track) => track.id)
}

/**
 * Saves all songs with audio plus the first three again as the queue of the profile of the test,
 * paused on the sixth entry on the device of the page, with autoplay off, and selects the profile.
 * Returns the length of the queue.
 */
async function buildQueue(page: Page, request: APIRequestContext): Promise<number> {
    const songs = await songsWithAudio(request)
    expect(songs.length, 'songs with audio in the test media').toBeGreaterThanOrEqual(3)
    const trackIds = [...songs, ...songs.slice(0, 3)]

    const headers = await sessionHeaders(request, listener!.id)
    await send(request, headers, 'patch', '/api/v1/me/settings', {
        language: 'en',
        autoplay: { enabled: false },
    })
    const device = { id: `queue-${uniqueSuffix()}`, name: 'Chrome · Windows' }
    await send(request, headers, 'put', '/api/v1/me/playback-state', {
        items: trackIds.map((trackId) => ({ trackId })),
        currentIndex: 5,
        positionMilliseconds: 0,
        shuffle: false,
        originalOrder: [],
        repeat: 'Off',
        device,
    })

    // The saved queue belongs to this device, so the player takes it over without a notice.
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value), [
        deviceIdKey,
        device.id,
    ] as const)
    await page.goto('/profiles')
    await profileTile(page, listener!.name).click()
    await expect(page).toHaveURL(homeUrl)
    return trackIds.length
}

function contentArea(page: Page): Locator {
    return page.locator("[data-part='app'] > [data-part='content']")
}

/** The content area is not scrolled: the stage starts below its top and is fully visible. */
async function expectAtTop(page: Page): Promise<void> {
    const content = contentArea(page)
    await expect.poll(() => content.evaluate((element) => element.scrollTop)).toBe(0)
    const stage = part(page, 'stage')
    await expect(stage).toBeInViewport({ ratio: 1 })
    const [contentBox, stageBox] = await Promise.all([content.boundingBox(), stage.boundingBox()])
    expect(stageBox!.y).toBeGreaterThanOrEqual(contentBox!.y)
}

async function openNowPlaying(page: Page): Promise<void> {
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    await expect(page).toHaveURL(/\/now-playing$/)
}

async function expectWindow(page: Page, total: number): Promise<void> {
    // Entry 6 is current: entries 3 to 5 are the last played ones, 1 and 2 are not shown.
    await expect(part(page, 'queue-list')).toHaveAttribute('start', '3')
    const items = queueItems(page)
    await expect(items).toHaveCount(total - 2)
    const states = await items.evaluateAll((elements) =>
        elements.map((element) => element.getAttribute('data-state')),
    )
    expect(states.slice(0, 4)).toEqual(['played', 'played', 'played', 'current'])
    expect(states.slice(4).every((state) => state === null)).toBe(true)
    await expect(items.nth(3)).toHaveAttribute('aria-current', 'true')
    await expect(items.locator("[data-part='queue-item-info'] > [data-part='cover']")).toHaveCount(
        total - 2,
    )
}

test('shows the last three played songs, the current one and all that follow', async ({
    page,
    request,
}) => {
    const total = await buildQueue(page, request)
    await openNowPlaying(page)

    await expectWindow(page, total)
    await expect(queueItems(page).nth(3)).toBeInViewport()
})

test('keeps the current entry in view of a short queue beside the stage', async ({
    page,
    request,
}) => {
    const total = await buildQueue(page, request)
    await page.setViewportSize({ width: iPadLandscape.width, height: 420 })
    await openNowPlaying(page)

    await expectWindow(page, total)
    const queue = part(page, 'queue')
    await expect(queue).toHaveCSS('overflow-y', 'auto')
    await expect(queueItems(page).nth(3)).toBeInViewport()
    expect(await queue.evaluate((element) => element.scrollTop)).toBeGreaterThan(0)
})

test('shows the queue on an iPad in landscape beside the stage', async ({ page, request }) => {
    const total = await buildQueue(page, request)
    await page.setViewportSize(iPadLandscape)
    await openNowPlaying(page)

    await expectWindow(page, total)
    await expect(queueItems(page).nth(3)).toBeInViewport()
})

test('shows the queue on an iPhone below the stage without scrolling the page', async ({
    page,
    request,
}) => {
    const total = await buildQueue(page, request)
    await page.setViewportSize(iPhone)
    await openNowPlaying(page)

    await expectWindow(page, total)
    await expect(part(page, 'queue')).toHaveCSS('overflow-y', 'visible')
    await expectAtTop(page)

    // Scrolled down to the queue, the next page starts at its top, and so does Now Playing when
    // it is opened again: the content area keeps no offset of the previous page.
    const content = contentArea(page)
    const scrolled = await content.evaluate((element) => {
        element.scrollTop = element.scrollHeight
        return element.scrollTop
    })
    expect(scrolled).toBeGreaterThan(0)
    await page.locator("[data-part='app'] a[href='/library']").filter({ visible: true }).click()
    await expect(page).toHaveURL(/\/library\/songs$/)
    await expect.poll(() => content.evaluate((element) => element.scrollTop)).toBe(0)
    await openNowPlaying(page)
    await expectAtTop(page)
})
