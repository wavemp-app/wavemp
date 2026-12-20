import { expect, test, type Locator, type Page } from './helpers/test'
import { findTrackId } from './helpers/api'

// The picture of a song on its page in the review inbox (admins): what the song shows now, and a new
// picture from a file or from the picture search. The tests never reach MusicBrainz or the Cover Art
// Archive and write nothing into the shared test media: the browser answers the search, the previews
// and the requests that set a picture (page.route); the API tests cover what the server writes. They
// do not mark a song as reviewed, so they run in every project.
test.use({ locale: 'en-US' })

/** A PNG of 1 x 1 pixel as preview of a release cover. */
const coverPng = Buffer.from(
    'iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==',
    'base64',
)

const withCover = '0196a0a0-0000-7000-8000-00000000c0a1'
const withoutCover = '0196a0a0-0000-7000-8000-00000000c0a2'

const candidates = [
    {
        releaseId: withCover,
        album: 'E2E Album',
        artist: 'E2E Artist',
        date: '2026-03-01',
        country: 'DE',
        format: 'CD',
        agreement: 100,
    },
    {
        releaseId: withoutCover,
        album: 'E2E Album (Deluxe)',
        artist: 'E2E Artist',
        date: '2026',
        country: 'XW',
        format: 'Digital Media',
        agreement: 90,
    },
]

function section(page: Page): Locator {
    return page.locator("[data-part='app'] [data-part='section'][data-item='cover-source']")
}

async function openReview(page: Page, trackId: string, title: string): Promise<Locator> {
    await page.goto(`/admin/review/${trackId}`)
    await expect(page.locator("[data-part='app'] [data-part='detail-title']")).toHaveText(title)
    const cover = section(page)
    await expect(cover).toBeVisible()
    return cover
}

/** Answers the picture search and the previews of its releases like the server would. */
async function answerSearch(page: Page): Promise<void> {
    await page.route(/\/api\/v1\/tracks\/[0-9a-f-]+\/picture-candidates$/, (route) =>
        route.fulfill({ json: { candidates } }),
    )
    await page.route(/\/api\/v1\/online-releases\/[0-9a-f-]+\/cover(\?.*)?$/, (route) =>
        route.request().url().includes(withoutCover)
            ? route.fulfill({
                  status: 404,
                  contentType: 'application/problem+json',
                  json: { status: 404, code: 'lookup.cover_not_found' },
              })
            : route.fulfill({ status: 200, contentType: 'image/png', body: coverPng }),
    )
}

test('shows the picture of the album a song shows and where its own picture comes from', async ({
    page,
    request,
}) => {
    const first = await openReview(page, await findTrackId(request, 'First Song'), 'First Song')
    const current = first.locator("[data-part='cover-current']")
    await expect(current).toHaveAttribute('data-shown', 'album')
    await expect(current.locator("[data-part='label']")).toHaveText(
        'Shows the picture of its album',
    )
    await expect(first.locator("[data-part='picture-search']")).toHaveAttribute(
        'data-state',
        'idle',
    )
    await expect(first.locator("[data-item='save-cover']")).toHaveCount(0)

    const loose = await openReview(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
    await expect(loose.locator("[data-part='cover-current']")).toHaveAttribute(
        'data-shown',
        'none',
    )
    await expect(loose.locator("[data-part='cover-current'] [data-part='label']")).toHaveText(
        'No picture: shows the placeholder',
    )
})

test('chooses the front cover of a release from the picture search and sets it', async ({
    page,
    request,
}) => {
    await answerSearch(page)
    const set: { url: string; body: unknown }[] = []
    await page.route(/\/api\/v1\/tracks\/[0-9a-f-]+\/cover\/release$/, async (route) => {
        set.push({ url: route.request().url(), body: route.request().postDataJSON() })
        await route.fulfill({ json: { storage: 'MediaFolder' } })
    })
    const trackId = await findTrackId(request, 'First Song')
    const cover = await openReview(page, trackId, 'First Song')
    const search = cover.locator("[data-part='picture-search']")

    await search.locator("[data-item='search-pictures']").click()

    await expect(search).toHaveAttribute('data-state', 'ready')
    const list = search.locator("[data-part='picture-candidate-list']")
    await expect(list).toHaveAttribute('role', 'radiogroup')
    const items = list.locator("[data-part='picture-candidate']")
    await expect(items).toHaveCount(2)
    await expect(items.nth(0).locator("[data-part='picture-candidate-title']")).toHaveText(
        'E2E Album',
    )
    await expect(items.nth(0).locator("[data-part='picture-candidate-detail']")).toHaveText(
        '2026 · DE · CD',
    )
    await expect(items.nth(0).locator("[data-part='cover-image']")).toBeVisible()
    // A release without a cover cannot be chosen.
    await expect(items.nth(1)).toHaveAttribute('data-state', 'missing')
    await expect(items.nth(1)).toHaveAttribute('aria-disabled', 'true')
    await expect(items.nth(1).locator("[data-part='picture-candidate-note']")).toHaveText(
        'No cover',
    )
    // It does not light up under the pointer either, as a release that can be chosen does.
    const border = (item: Locator) =>
        item.evaluate((element) => getComputedStyle(element).borderColor)
    const resting = await border(items.nth(0))
    await items.nth(0).hover()
    await expect.poll(() => border(items.nth(0))).not.toBe(resting)
    // Once the first one rests again, the pointer is on the second one.
    await items.nth(1).hover()
    await expect.poll(() => border(items.nth(0))).toBe(resting)
    expect(await border(items.nth(1))).toBe(resting)

    await items.nth(0).click()
    await expect(items.nth(0)).toHaveAttribute('aria-checked', 'true')
    const chosen = cover.locator("figure[data-part='cover-source']")
    await expect(chosen).toHaveAttribute('data-state', 'chosen-release')
    await expect(chosen.locator("[data-part='label']")).toHaveText(
        'New picture: the front cover of the chosen release',
    )
    expect(set).toEqual([])

    await cover.locator("[data-item='save-cover']").click()

    await expect(cover.locator("[data-part='alert'][data-state='success']")).toHaveText(
        'The picture was saved next to the music files.',
    )
    expect(set).toEqual([
        {
            url: expect.stringContaining(`/api/v1/tracks/${trackId}/cover/release`),
            body: { releaseId: withCover },
        },
    ])
    await expect(chosen).toHaveCount(0)
})

test('sets a chosen file as the picture of the song', async ({ page, request }) => {
    const types: string[] = []
    await page.route(/\/api\/v1\/tracks\/[0-9a-f-]+\/cover$/, async (route) => {
        if (route.request().method() !== 'PUT') {
            await route.fallback()
            return
        }

        types.push(route.request().headers()['content-type'] ?? '')
        await route.fulfill({ json: { storage: 'DataFolder' } })
    })
    const cover = await openReview(page, await findTrackId(request, 'Loose Song'), 'Loose Song')

    await cover
        .locator("[data-part='image-source'] input[type='file']")
        .setInputFiles({ name: 'Song.png', mimeType: 'image/png', buffer: coverPng })
    await expect(cover.locator("figure[data-part='cover-source']")).toHaveAttribute(
        'data-state',
        'chosen-file',
    )
    await cover.locator("[data-item='save-cover']").click()

    await expect(cover.locator("[data-item='storage']")).toHaveAttribute(
        'data-state',
        'data-folder',
    )
    expect(types).toEqual(['image/png'])
})

test('says that the online search is off and leads to the settings', async ({
    page,
    request,
}) => {
    await page.route(/\/api\/v1\/tracks\/[0-9a-f-]+\/picture-candidates$/, (route) =>
        route.fulfill({
            status: 409,
            contentType: 'application/problem+json',
            json: { status: 409, code: 'lookup.disabled' },
        }),
    )
    const cover = await openReview(page, await findTrackId(request, 'First Song'), 'First Song')
    const search = cover.locator("[data-part='picture-search']")

    await search.locator("[data-item='search-pictures']").click()

    await expect(search).toHaveAttribute('data-state', 'disabled')
    await expect(search.locator("[data-part='alert']")).toHaveText(
        'The online search is off. Switch it on in the library settings.',
    )
    await search.locator("[data-item='picture-search-settings']").click()
    await expect(page).toHaveURL(/\/admin\/library$/)
})
