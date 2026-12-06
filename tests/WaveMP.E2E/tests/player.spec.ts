import { expect, test, type Locator, type Page } from './helpers/test'
import { send, sessionHeaders } from '../screenshots/helpers'
import {
    adminHeaders,
    createUser,
    deleteUser,
    uniqueSuffix,
    type TestUser,
} from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { audioStream, hold, withoutSavedPlayback } from './helpers/player'
import { emptyStorageState } from './helpers/storage'

// Plays the synthetic test media of scripts/generate-media.sh (scanned by library.setup.ts) in the
// browser: E2E Album holds First Song (MP3) and Second Song (FLAC), both two seconds long.

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function transport(page: Page): Locator {
    return part(page, 'transport')
}

async function openAlbum(page: Page): Promise<void> {
    await page.goto('/library/albums')
    await part(page, 'tile')
        .filter({
            has: page.locator("[data-part='tile-title']", {
                hasText: 'E2E Album',
            }),
        })
        .click()
    await expect(part(page, 'detail-title')).toHaveText('E2E Album')
}

interface HistoryEntry {
    playedAt: string
    track: { title: string }
}

// The queue, shuffle and repeat start empty and off: the tests of the built-in admin share one
// profile, so the saved playback state of another test must not be taken over.
test.beforeEach(async ({ page }) => {
    await withoutSavedPlayback(page)
})

test('plays an album, skips to the next song and records the play', async ({
    page,
    request,
    isMobile,
}) => {
    const startedAt = Date.now() - 1000
    await openAlbum(page)

    // The songs last two seconds: the audio waits until the test has paused the album and skipped
    // to the second song, so the first song cannot end before. Pausing right after the click on
    // play still let it end first on a busy machine.
    const releaseStream = await hold(page, audioStream)
    await part(page, 'detail-actions').locator("[data-item='play']").click()
    await part(page, 'btn-play').click()

    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bloading\b/)
    await expect(part(page, 'now-playing-title')).toHaveText('First Song')
    await expect(part(page, 'now-playing-artist')).toHaveText('E2E Artist')
    if (isMobile) {
        await part(page, 'now-playing-mini').click()
        await expect(transport(page)).toHaveAttribute('data-state', /\bexpanded\b/)
    }
    await part(page, 'btn-next').click()
    await expect(part(page, 'now-playing-title')).toHaveText('Second Song')
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')

    releaseStream()
    await part(page, 'btn-play').click()
    await expect(transport(page)).toHaveAttribute('data-state', /\bplaying\b/)

    // The last song plays to its end. Autoplay (on by default) goes on with the only other song of
    // the artist, a music video without audio file; after it the player pauses (autoplay.spec.ts).
    await expect(part(page, 'now-playing-title')).toHaveText('Video Only', {
        timeout: 30_000,
    })
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused', {
        timeout: 30_000,
    })
    await expect(part(page, 'now-playing-title')).toHaveText('Video Only')

    // More than half of the song played, so it is in the history of the profile.
    const headers = await adminHeaders(request)
    await expect
        .poll(
            async () => {
                const response = await request.get('/api/v1/me/history?limit=50', { headers })
                expect(response.status()).toBe(200)
                const entries = (await response.json()).items as HistoryEntry[]
                return entries.some(
                    (entry) =>
                        entry.track.title === 'Second Song' &&
                        Date.parse(entry.playedAt) >= startedAt,
                )
            },
            { timeout: 10_000 },
        )
        .toBe(true)
})

test.describe('with a profile of its own', () => {
    // Autoplay belongs to the profile, so the test selects its own profile: turning it off must not
    // change the player of the tests that run with the built-in admin at the same time.
    test.use({ storageState: emptyStorageState, locale: 'en-US' })

    let user: TestUser | undefined

    test.afterEach(async ({ request }) => {
        if (user) {
            await deleteUser(request, user.id)
            user = undefined
        }
    })

    test('plays a song of the list by double click and shows the queue', async ({
        page,
        request,
        isMobile,
    }) => {
        test.skip(isMobile, 'Phones start a song with a tap, the desktop with a double click.')
        // Second Song lasts two seconds, so on a busy machine it ends while the test checks the
        // queue. With autoplay on, the songs of autoplay then took its place one after another and
        // the queue moved under the click on First Song, which started Second Song again. With
        // autoplay off, Second Song stays the current song once it has ended, and the queue stays
        // as the test checks it.
        user = await createUser(request, `Queue ${uniqueSuffix()}`)
        const headers = await sessionHeaders(request, user.id)
        await send(request, headers, 'patch', '/api/v1/me/settings', {
            language: 'en',
            autoplay: { enabled: false },
        })
        await page.goto('/profiles')
        await profileTile(page, user.name).click()
        await expect(page).toHaveURL(homeUrl)
        await openAlbum(page)

        const second = part(page, 'list-row').filter({ hasText: 'Second Song' })
        await second.dblclick()

        await expect(part(page, 'now-playing-title')).toHaveText('Second Song')
        await expect(second).toHaveAttribute('data-state', /\bplaying\b/)

        await part(page, 'now-playing-mini').click()
        await expect(page).toHaveURL(/\/now-playing$/)
        await expect(part(page, 'stage-title')).toHaveText('Second Song')
        const items = page.locator("[data-part='app'] [data-part='queue-item']")
        await expect(items.locator("[data-part='queue-item-title']")).toHaveText([
            'First Song',
            'Second Song',
        ])
        await expect(items.nth(0)).toHaveAttribute('data-state', 'played')
        await expect(items.nth(1)).toHaveAttribute('data-state', 'current')

        // First Song lasts two seconds as well: its audio waits until the test ends, so it stays
        // the current song while the test checks the jump to it.
        await hold(page, audioStream)
        await items.nth(0).locator("[data-part='queue-item-info']").click()
        await expect(part(page, 'stage-title')).toHaveText('First Song')
        await expect(items.nth(0)).toHaveAttribute('aria-current', 'true')
    })
})

/**
 * Records in the page every position the seek bar shows while the song with this title is the
 * current one, from now on; the returned function reads them. The page records them as they come,
 * so a song that ends quickly on a busy machine does not take a position away from the test.
 */
async function recordPositions(page: Page, song: string): Promise<() => Promise<number[]>> {
    const shown = await page.evaluateHandle((title) => {
        const positions: number[] = []
        const app = document.querySelector("[data-part='app']")!
        new MutationObserver(() => {
            const current = app.querySelector("[data-part='now-playing-title']")
            const slider = app.querySelector("[data-part='seek'] [role='slider']")
            const value = slider?.getAttribute('aria-valuenow')
            if (current?.textContent?.trim() === title && value) {
                positions.push(Number(value))
            }
        }).observe(app, { subtree: true, attributes: true, attributeFilter: ['aria-valuenow'] })
        return positions
    }, song)
    return () => shown.jsonValue()
}

test('keeps a seek made while the song is still loading', async ({ page, isMobile }) => {
    const slider = part(page, 'seek').getByRole('slider')
    async function seekToOneSecond(): Promise<void> {
        await slider.focus()
        await page.keyboard.press('Home')
        await page.keyboard.press('ArrowRight')
        await expect(slider).toHaveAttribute('aria-valuenow', '1')
    }

    // The audio of the first song waits: the seek comes before the browser knows its length.
    const releaseStream = await hold(page, audioStream)
    await openAlbum(page)
    await part(page, 'detail-actions').locator("[data-item='play']").click()
    await part(page, 'btn-play').click()
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    await expect(part(page, 'now-playing-title')).toHaveText('First Song')
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bloading\b/)
    if (isMobile) {
        await part(page, 'now-playing-mini').click()
        await expect(transport(page)).toHaveAttribute('data-state', /\bexpanded\b/)
    }

    await seekToOneSecond()
    releaseStream()
    await page.waitForTimeout(1500)
    await expect(slider).toHaveAttribute('aria-valuenow', '1')

    // The second song is still requested from the server: it starts at the position of the seek.
    const releasePlayback = await hold(page, /^\/api\/v1\/tracks\/[^/]+\/playback$/)
    await part(page, 'btn-next').click()
    await expect(part(page, 'now-playing-title')).toHaveText('Second Song')
    await expect(transport(page)).toHaveAttribute('data-state', /\bloading\b/)
    await seekToOneSecond()
    releasePlayback()
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bloading\b/)
    await page.waitForTimeout(1500)
    await expect(slider).toHaveAttribute('aria-valuenow', '1')

    // Play goes on from there, not from the start of the song: every position the song shows while
    // it plays lies after the seek. The song lasts two seconds, so on a busy machine its last second
    // may be over (and autoplay go on with the next song) before a pause of the test arrives; the
    // page records the positions instead.
    const positions = await recordPositions(page, 'Second Song')
    await part(page, 'btn-play').click()
    await expect(transport(page)).toHaveAttribute('data-state', /\bplaying\b/)
    await expect
        .poll(async () => (await positions()).some((value) => value > 1), { timeout: 15_000 })
        .toBe(true)
    await part(page, 'btn-play').click()
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    expect(Math.min(...(await positions()))).toBeGreaterThanOrEqual(1)
})
