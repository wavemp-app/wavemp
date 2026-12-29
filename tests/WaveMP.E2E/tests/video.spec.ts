import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import {
    adminHeaders,
    createUser,
    deleteUser,
    findTrackId,
    uniqueSuffix,
    type TestUser,
} from './helpers/api'
import { adminNavItem, homeUrl, profileTile } from './helpers/navigation'
import { savePausedQueue } from './helpers/player'
import { emptyStorageState } from './helpers/storage'
import { leaveFullscreen } from './helpers/fullscreen'

// Videos and transcoding with the synthetic test media of scripts/generate-media.sh:
//   Loose Song: MP3 with a VP9/Opus WebM video, which the browser plays as it is (60 seconds)
//   Second Song: FLAC with an MPEG-4 Part 2 video, which no browser plays: the server transcodes
//   it to HLS with ffmpeg (in software, the test machine has no render device)
// Second Song lasts two seconds. The tests of its video therefore never play it: they start from a
// saved queue of a profile of their own that waits paused in the middle of the song, with autoplay
// off, so the video stays on the stage however long the checks take on a busy machine. Played, the
// song ended during the checks and autoplay put First Song, which has no video, on the stage.

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

/** A segment of the segmented control that chooses the view of the stage. */
function viewSegment(page: Page, item: string): Locator {
    return page.locator(
        `[data-part='app'] [data-part='stage-actions'] [data-part='segment'][data-item='${item}']`,
    )
}

/** Opens Now Playing without loading the page again, so the player keeps its track. */
async function openNowPlaying(page: Page): Promise<void> {
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    await expect(page).toHaveURL(/\/now-playing$/)
}

async function playSong(page: Page, id: string): Promise<void> {
    await page.goto(`/library/tracks/${id}`)
    await part(page, 'detail-actions').locator("[data-item='play']").click()
    await expect(part(page, 'now-playing-title')).not.toBeEmpty()
}

/** Ready state of the video element: 1 and more once its metadata is loaded. */
function readyState(video: Locator): Promise<number> {
    return video.evaluate((element: HTMLVideoElement) => element.readyState)
}

// The view of Now Playing belongs to the profile. The built-in admin, whose session these tests
// share, keeps the default "Video"; stage-modes.spec.ts switches the view with its own profiles.
test.beforeAll(async ({ request }) => {
    const response = await request.patch('/api/v1/me/settings', {
        data: { playerViewMode: 'Video' },
        headers: await adminHeaders(request),
    })
    expect(response.status()).toBe(200)
})

test('shows the video of a song on the Now Playing stage', async ({ page, request }) => {
    const id = await findTrackId(request, 'Loose Song')
    await playSong(page, id)
    await openNowPlaying(page)

    const stage = part(page, 'stage')
    await expect(stage).toHaveAttribute('data-state', 'video')
    await expect(viewSegment(page, 'video')).toHaveAttribute('aria-checked', 'true')
    const video = part(page, 'video')
    await expect(video).toBeVisible()
    // The audio leads: the video plays without sound.
    expect(await video.evaluate((element: HTMLVideoElement) => element.muted)).toBe(true)
    // The browser plays the WebM file as it is, through the signed URL of the video.
    await expect
        .poll(() => video.evaluate((element: HTMLVideoElement) => element.currentSrc))
        .toMatch(new RegExp(`/api/v1/tracks/${id}/video\\?.*sig=`))
    await expect.poll(() => readyState(video), { timeout: 15_000 }).toBeGreaterThanOrEqual(1)
    await expect(part(page, 'video-stage').locator("[data-part='btn-fullscreen']")).toBeEnabled()

    await expect(part(page, 'stage-title')).toHaveText('Loose Song')
})

/** Position and size of an element; fails if it has no box. */
async function box(locator: Locator) {
    const result = await locator.boundingBox()
    expect(result).not.toBeNull()
    return result!
}

/** Expects the video to fill its stage exactly, so object-fit shows its picture whole. */
async function expectVideoInsideStage(page: Page): Promise<void> {
    const stage = await box(part(page, 'video-stage'))
    const video = await box(part(page, 'video'))
    expect(Math.abs(video.x - stage.x)).toBeLessThanOrEqual(1)
    expect(Math.abs(video.y - stage.y)).toBeLessThanOrEqual(1)
    expect(Math.abs(video.width - stage.width)).toBeLessThanOrEqual(1)
    expect(Math.abs(video.height - stage.height)).toBeLessThanOrEqual(1)
    expect(
        await part(page, 'video').evaluate((element) => getComputedStyle(element).objectFit),
    ).toBe('contain')
}

test.describe('with a profile of its own', () => {
    test.use({ storageState: emptyStorageState })

    let user: TestUser

    test.beforeEach(async ({ request }) => {
        user = await createUser(request, `Paused video ${uniqueSuffix()}`)
    })

    test.afterEach(async ({ request }) => {
        await deleteUser(request, user.id)
    })

    /**
     * Selects the profile of the test with a saved queue that waits paused in the middle of Second
     * Song and opens Now Playing.
     */
    async function openSecondSongPaused(page: Page, request: APIRequestContext): Promise<void> {
        const id = await findTrackId(request, 'Second Song')
        await savePausedQueue(page, request, user.id, {
            trackIds: [id],
            positionMilliseconds: 1000,
        })
        await page.goto('/profiles')
        await profileTile(page, user.name).click()
        await expect(page).toHaveURL(homeUrl)
        await openNowPlaying(page)
        await expect(part(page, 'now-playing-title')).toHaveText('Second Song')
    }

    test('plays a video the browser cannot play as HLS', async ({ page, request }, testInfo) => {
        test.skip(testInfo.project.name !== 'chromium', 'Transcodes on one project only.')
        // The server transcodes the video to HLS while the test waits for it (up to 60 seconds).
        test.setTimeout(90_000)
        await openSecondSongPaused(page, request)

        const video = part(page, 'video')
        await expect(video).toBeVisible()
        // hls.js plays the transcoded stream through Media Source Extensions.
        await expect
            .poll(() => video.evaluate((element: HTMLVideoElement) => element.currentSrc))
            .toMatch(/^blob:/)
        await expect.poll(() => readyState(video), { timeout: 60_000 }).toBeGreaterThanOrEqual(1)
        await expect(part(page, 'now-playing-title')).toHaveText('Second Song')
    })

    test('shows a portrait video whole, upright and in the middle', async ({
        page,
        request,
    }, testInfo) => {
        test.skip(testInfo.project.name !== 'chromium', 'Transcodes on one project only.')
        // The server transcodes the video to HLS while the test waits for it (up to 60 seconds).
        test.setTimeout(90_000)
        // Second Song has a portrait video stored lying and turned upright, like videos of phones.
        await openSecondSongPaused(page, request)

        const video = part(page, 'video')
        await expect.poll(() => readyState(video), { timeout: 60_000 }).toBeGreaterThanOrEqual(1)
        const size = await video.evaluate((element: HTMLVideoElement) => ({
            width: element.videoWidth,
            height: element.videoHeight,
        }))
        // The server transcodes the upright picture without distorting it.
        expect(size).toEqual({ width: 240, height: 320 })

        const videoStage = part(page, 'video-stage')
        await expect(videoStage).toHaveAttribute('data-orientation', 'portrait')
        expect(
            await videoStage.evaluate((element) =>
                getComputedStyle(element).getPropertyValue('--wmp-video-aspect-ratio').trim(),
            ),
        ).toBe('0.75')
        await expect(part(page, 'video-backdrop')).toBeAttached()
        await expectVideoInsideStage(page)
        // The song still waits paused where the saved queue left it.
        await expect(part(page, 'now-playing-title')).toHaveText('Second Song')
    })
})

test('keeps the video whole in full screen', async ({ page, request }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Full screen of the stage on the desktop.')
    const id = await findTrackId(request, 'Loose Song')
    await playSong(page, id)
    await openNowPlaying(page)
    const video = part(page, 'video')
    await expect.poll(() => readyState(video), { timeout: 15_000 }).toBeGreaterThanOrEqual(1)
    await expect(part(page, 'video-stage')).toHaveAttribute('data-orientation', 'landscape')
    await expectVideoInsideStage(page)

    await part(page, 'video-stage').locator("[data-part='btn-fullscreen']").click()

    await expect(part(page, 'video-stage')).toHaveAttribute('data-state', 'fullscreen')
    const viewport = page.viewportSize()!
    const stage = await box(part(page, 'video-stage'))
    expect(stage.width).toBeCloseTo(viewport.width, 0)
    expect(stage.height).toBeCloseTo(viewport.height, 0)
    await expectVideoInsideStage(page)

    await leaveFullscreen(page, part(page, 'video-stage'))
    await expect(part(page, 'video-stage')).not.toHaveAttribute('data-state', 'fullscreen')
})

test('transcodes the video to HLS behind signed URLs', async ({ request }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Transcodes on one project only.')
    const id = await findTrackId(request, 'Second Song')
    const headers = await adminHeaders(request)

    const playback = await request.get(
        `/api/v1/tracks/${id}/video/playback?videoContainers=Mp4&videoCodecs=H264&audioCodecs=Aac`,
        { headers },
    )
    expect(playback.status()).toBe(200)
    const decision = await playback.json()
    expect(decision).toMatchObject({ method: 'Transcode', protocol: 'Hls' })
    const masterUrl = new URL(decision.streamUrl, 'http://wavemp')
    expect(masterUrl.pathname).toBe(`/api/v1/tracks/${id}/hls/master.m3u8`)

    // Without the signature the stream is closed.
    const unsigned = await request.get(masterUrl.pathname)
    expect(unsigned.status()).toBe(401)

    // Players get no token header: the URLs of the playlists carry the signature.
    const master = await request.get(masterUrl.pathname + masterUrl.search)
    expect(master.status()).toBe(200)
    expect(master.headers()['content-type']).toContain('application/vnd.apple.mpegurl')
    const masterText = await master.text()
    expect(masterText).toContain('#EXT-X-STREAM-INF')
    const mediaLine = masterText.split('\n').find((line) => line !== '' && !line.startsWith('#'))
    const mediaUrl = new URL(mediaLine!, masterUrl)

    const media = await request.get(mediaUrl.pathname + mediaUrl.search)
    expect(media.status()).toBe(200)
    const mediaText = await media.text()
    expect(mediaText).toContain('#EXT-X-ENDLIST')
    const segmentLine = mediaText.split('\n').find((line) => line !== '' && !line.startsWith('#'))
    const segmentUrl = new URL(segmentLine!, mediaUrl)

    // The first segment is ready once ffmpeg wrote it; until then the server answers 503.
    let segmentType = ''
    await expect
        .poll(
            async () => {
                const segment = await request.get(segmentUrl.pathname + segmentUrl.search)
                segmentType = segment.headers()['content-type'] ?? ''
                return segment.status()
            },
            { timeout: 60_000, intervals: [500, 1000, 2000] },
        )
        .toBe(200)
    expect(segmentType).toContain('video/mp2t')
})

test('shows the transcoding page of the administration', async ({ page }) => {
    await page.goto('/admin/transcoding')

    await expect(page.locator("[data-view='admin-transcoding']")).toBeVisible()
    await expect(adminNavItem(page, 'admin-transcoding')).toHaveAttribute('aria-current', 'page')
    const status = page.locator("[data-part='transcoding-status']")
    await expect(status.locator("[data-item='ffmpeg'] [data-part='stat-value']")).toHaveText('Yes')
    await expect(status.locator("[data-item='hardware'] [data-part='badge']")).toHaveAttribute(
        'data-state',
        /^(active|unavailable|disabled|failed)$/,
    )
    await expect(page.getByLabel('Hardware acceleration')).toBeVisible()
    await expect(page.getByLabel('Parallel transcodes')).toBeVisible()

    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})
