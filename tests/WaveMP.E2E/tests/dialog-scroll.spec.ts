import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { adminHeaders, findTrackId } from './helpers/api'
import { mockOrganize, mockOwnAlbumId } from './helpers/organizeMock'

// Dialogs with long content on the desktop and on a phone: a dialog never grows beyond the screen
// and never scrolls itself, and only one area in it scrolls, never one inside another. The preview
// of an organize operation keeps everything but its list in sight: the header, the option "Skip
// songs with conflicts", the note and the buttons. The answers of the online services and the
// organize preview are simulated in the browser (page.route), so the tests change nothing.

/** An area of the dialog that scrolls: its part and how far its content reaches beyond it. */
interface ScrollingArea {
    readonly part: string
    readonly overflow: number
}

/** The areas of the dialog (the dialog itself included) whose content is taller than they are. */
async function scrollingAreas(dialog: Locator): Promise<ScrollingArea[]> {
    return dialog.evaluate((element: HTMLElement) =>
        [element, ...element.querySelectorAll<HTMLElement>('*')]
            .filter((area) => {
                const overflowY = getComputedStyle(area).overflowY
                return (
                    (overflowY === 'auto' || overflowY === 'scroll') &&
                    area.scrollHeight > area.clientHeight + 1
                )
            })
            .map((area) => ({
                part: area.dataset.part ?? area.tagName.toLowerCase(),
                overflow: area.scrollHeight - area.clientHeight,
            })),
    )
}

/**
 * Checks that the dialog lies inside the screen and does not scroll itself, once it has opened
 * (its fade starts a little smaller).
 */
async function expectFitsTheScreen(page: Page, dialog: Locator): Promise<void> {
    const viewport = page.viewportSize()!
    await expect(async () => {
        const box = await dialog.evaluate((element) => element.getBoundingClientRect().toJSON())
        expect(box.top, 'top edge of the dialog').toBeGreaterThanOrEqual(0)
        expect(box.left, 'left edge of the dialog').toBeGreaterThanOrEqual(0)
        expect(box.bottom, 'bottom edge of the dialog').toBeLessThanOrEqual(viewport.height)
        expect(box.right, 'right edge of the dialog').toBeLessThanOrEqual(viewport.width)
        const own = await dialog.evaluate((element) => element.scrollHeight - element.clientHeight)
        expect(own, 'the dialog itself scrolls').toBeLessThanOrEqual(0)
    }).toPass()
}

/** Checks that exactly one area of the dialog scrolls, and that it is the expected one. */
async function expectOneScrollingArea(dialog: Locator, part: string): Promise<void> {
    await expect
        .poll(async () => (await scrollingAreas(dialog)).map((area) => area.part))
        .toEqual([part])
}

/** Checks that no area or only the expected one scrolls (the content may fit the screen). */
async function expectAtMostOneScrollingArea(dialog: Locator, part: string): Promise<void> {
    const parts = (await scrollingAreas(dialog)).map((area) => area.part)
    expect([[], [part]]).toContainEqual(parts)
}

/** Checks that the element lies completely inside the visible area of the dialog. */
async function expectInSight(dialog: Locator, element: Locator, name: string): Promise<void> {
    await expect(element, name).toBeVisible()
    const inside = await element.evaluate(
        (node, dialogElement) => {
            const box = node.getBoundingClientRect()
            const frame = dialogElement!.getBoundingClientRect()
            // The nearest area that scrolls cuts off what lies outside it.
            let clip: DOMRect = frame
            for (let parent = node.parentElement; parent; parent = parent.parentElement) {
                const overflowY = getComputedStyle(parent).overflowY
                if (overflowY !== 'visible') {
                    clip = parent.getBoundingClientRect()
                    break
                }
            }
            return (
                box.top >= Math.max(frame.top, clip.top) - 1 &&
                box.bottom <= Math.min(frame.bottom, clip.bottom) + 1
            )
        },
        await dialog.elementHandle(),
    )
    expect(inside, `${name} lies in sight`).toBe(true)
}

/** Opens the preview of the own album of the fixture: five songs with a conflict and a warning. */
async function openOrganizePreview(page: Page): Promise<Locator> {
    await mockOrganize(page)
    await page.goto(`/admin/organize/albums/${mockOwnAlbumId}`)
    await expect(page.locator("[data-part='own-album-track']")).toHaveCount(4)
    await page.locator("button[data-item='preview-changes']").click()
    const dialog = page.locator("dialog[data-item='organize-preview'][open]")
    await expect(dialog.locator("[data-part='organize-item']")).toHaveCount(5)
    return dialog
}

test('only the list of the organize preview scrolls, the rest stays in sight', async ({ page }) => {
    const dialog = await openOrganizePreview(page)
    await expectFitsTheScreen(page, dialog)
    await expect(dialog).toHaveAttribute('data-scroll', 'list')
    await expectOneScrollingArea(dialog, 'organize-items')

    const scroll = dialog.locator("[data-part='organize-items']")
    const kept = [
        { name: 'title', element: dialog.locator("[data-part='dialog-title']") },
        { name: 'close button', element: dialog.locator("[data-part='btn-close']") },
        { name: 'filter', element: dialog.locator("[data-part='segmented-control']") },
        { name: 'skip conflicts', element: dialog.locator("[data-field='skip-conflicts']") },
        {
            name: 'note',
            element: dialog.locator("[data-part='dialog-body'] > [data-part='alert']"),
        },
        { name: 'cancel', element: dialog.locator("[data-item='cancel']") },
        { name: 'move files', element: dialog.locator("[data-item='apply']") },
    ]
    for (const position of ['start', 'end'] as const) {
        await scroll.evaluate(
            (element, to) => element.scrollTo(0, to === 'end' ? element.scrollHeight : 0),
            position,
        )
        for (const { name, element } of kept) {
            await expectInSight(dialog, element, `${name} (list at its ${position})`)
        }
    }
    // The last song can be reached in the list.
    await expectInSight(dialog, dialog.locator("[data-part='organize-item']").last(), 'last song')
})

test('a short screen scrolls the body of the organize preview as a whole', async ({ page }) => {
    // A phone held sideways: too low to keep the parts around the list in sight.
    const viewport = page.viewportSize()!
    await page.setViewportSize({ width: Math.max(viewport.width, viewport.height), height: 400 })
    const dialog = await openOrganizePreview(page)
    await expectFitsTheScreen(page, dialog)
    await expectOneScrollingArea(dialog, 'dialog-body')
    await expectInSight(dialog, dialog.locator("[data-item='apply']"), 'move files')
})

test('the metadata editor of a song scrolls its body only', async ({ page, request }) => {
    const id = await findTrackId(request, 'First Song')
    await page.goto(`/library/tracks/${id}`)
    await page
        .locator("[data-part='app'] [data-part='detail-actions'] [data-item='edit-metadata']")
        .filter({ visible: true })
        .first()
        .click()
    const dialog = page.locator("[data-part='dialog'][open]")
    await expect(dialog.locator("[data-part='field'][data-field='title'] input")).toHaveValue(
        'First Song',
    )
    await expectFitsTheScreen(page, dialog)
    await expectAtMostOneScrollingArea(dialog, 'dialog-body')
})

test('the search of lyrics with many matches scrolls its body only', async ({ page, request }) => {
    const id = await findTrackId(request, 'First Song')
    await page.route(`**/api/v1/tracks/${id}/lyrics/online-matches**`, (route) =>
        route.fulfill({
            json: {
                title: 'First Song',
                artist: 'E2E Artist',
                matches: Array.from({ length: 20 }, (_, index) => ({
                    id: index + 1,
                    title: `First Song (Version ${index + 1})`,
                    artist: 'E2E Artist',
                    album: 'E2E Album',
                    durationSeconds: 30 + index,
                    synchronized: index % 2 === 0,
                    fitsDuration: index === 0,
                })),
            },
        }),
    )
    await page.goto(`/library/tracks/${id}`)
    await page
        .locator("[data-part='app'] [data-part='section'][data-item='lyrics']")
        .locator("[data-item='search-lyrics']")
        .click()
    const dialog = page.locator("[data-part='dialog'][data-item='lyrics-search'][open]")
    await expect(dialog.locator("[data-part='online-match']")).toHaveCount(20)
    await expectFitsTheScreen(page, dialog)
    await expectOneScrollingArea(dialog, 'dialog-body')
})

async function findArtistId(request: APIRequestContext, name: string): Promise<string> {
    const response = await request.get('/api/v1/artists?limit=100', {
        headers: await adminHeaders(request),
    })
    expect(response.status()).toBe(200)
    const items = (await response.json()).items as { id: string; name: string }[]
    const artist = items.find((item) => item.name === name)
    expect(artist, name).toBeDefined()
    return artist!.id
}

test('the online search of an artist picture scrolls its body only', async ({ page, request }) => {
    const artistId = await findArtistId(request, 'E2E Artist')
    const base = `**/api/v1/artists/${artistId}`
    await page.route(`${base}/musicbrainz-matches?**`, (route) =>
        route.fulfill({
            json: {
                items: Array.from({ length: 8 }, (_, index) => ({
                    musicBrainzArtistId: `5b11f4ce-a62d-471e-81fc-a69a8278c7d${index}`,
                    name: `E2E Artist ${index + 1}`,
                    sortName: `Artist ${index + 1}, E2E`,
                    disambiguation: 'synthetic test band',
                    type: 'Group',
                    country: 'DE',
                    lifeSpanBegin: '1991',
                    score: 100 - index,
                    isRemembered: false,
                })),
                offset: 0,
                limit: 10,
                total: 8,
            },
        }),
    )
    await page.route(`${base}/online-picture-candidates?**`, (route) =>
        route.fulfill({ json: { items: [], offset: 0, limit: 50, total: 0 } }),
    )
    await page.goto(`/library/artists/${artistId}`)
    await page
        .locator("[data-part='detail-actions'] [data-item='artist-picture']")
        .filter({ visible: true })
        .first()
        .click()
    const dialog = page.locator("[data-part='dialog'][data-item='artist-picture'][open]")
    await dialog.locator("[role='radio'][data-item='online']").click()
    await dialog.locator("[data-item='find-online']").click()
    await expect(dialog.locator("[data-part='artist-match']")).toHaveCount(8)
    await expectFitsTheScreen(page, dialog)
    await expectOneScrollingArea(dialog, 'dialog-body')
})

test('only the list of playlists scrolls in "Add to playlist"', async ({ page }) => {
    // Many playlists of the profile, answered in the browser: the test creates none.
    const playlists = Array.from({ length: 30 }, (_, index) => ({
        id: `019a0000-0000-7000-8000-0000000d${String(index).padStart(4, '0')}`,
        name: `E2E Dialog Playlist ${index + 1}`,
        trackCount: index,
        wantedCount: 0,
        durationMilliseconds: index * 60_000,
        cover: { kind: 'None', version: null, trackIds: [] },
        createdAt: '2026-11-20T18:42:00Z',
        updatedAt: '2026-11-20T18:42:00Z',
    }))
    await page.route(
        (url) => url.pathname === '/api/v1/me/playlists',
        (route) => {
            if (route.request().method() !== 'GET') {
                return route.fallback()
            }
            const url = new URL(route.request().url())
            const offset = Number(url.searchParams.get('offset') ?? 0)
            const limit = Number(url.searchParams.get('limit') ?? 50)
            return route.fulfill({
                json: {
                    items: playlists.slice(offset, offset + limit),
                    offset,
                    limit,
                    total: playlists.length,
                },
            })
        },
    )
    await page.goto('/library/songs')
    const row = page
        .locator("[data-part='app'] [data-part='list-row']:not([data-state~='video-only'])")
        .first()
    await row.click()
    await row.press('Shift+F10')
    await page.locator("[data-part='context-menu'] [data-item='add-to-playlist']").click()
    const dialog = page.locator("[data-part='dialog'][data-scroll='list'][open]")
    await expect(dialog.locator("[data-part='playlist-choice']")).toHaveCount(30)
    await expectFitsTheScreen(page, dialog)
    await expectOneScrollingArea(dialog, 'playlist-choices')
    await expectInSight(dialog, dialog.locator("[data-part='dialog-footer'] button").last(), 'new')
    await dialog.locator("[data-part='btn-close']").click()
    await expect(dialog).toHaveCount(0)
})
