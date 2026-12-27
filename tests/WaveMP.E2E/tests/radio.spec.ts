import { expect, test, type Locator, type Page } from './helpers/test'
import { createUser, deleteUser, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { emptyStorageState } from './helpers/storage'

// The radio with the synthetic test media of scripts/generate-media.sh: E2E Album of E2E Artist
// holds First Song and Second Song, E2E Artist also has Video Only (a music video without audio
// file), and Loose Song stands alone. The radio belongs to the player of a profile, so each test
// selects a profile of its own and the tests that run with the built-in admin keep their player.

const albumSongs = ['First Song', 'Second Song']

/** The reasons of the API why a radio chose a song. */
const radioReasons = [
    'SameArtist',
    'RelatedArtist',
    'SameGenre',
    'CloseGenre',
    'SameMood',
    'SamePlaylist',
    'OftenHeardTogether',
    'OftenPlayed',
    'YourTaste',
    'Similar',
    'Discovery',
    'PlayedEarlier',
    'NoCloserSongs',
]

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

/** Opens Now Playing without loading the page again, so the player keeps its radio. */
async function openNowPlaying(page: Page): Promise<void> {
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    await expect(page).toHaveURL(/\/now-playing$/)
}

/** Goes back to the home page without loading it again. */
async function openHome(page: Page): Promise<void> {
    await page.locator("[data-part='app'] a[href='/']").filter({ visible: true }).first().click()
    await expect(page).toHaveURL(homeUrl)
}

test.describe('radio', () => {
    test.use({ storageState: emptyStorageState, locale: 'en-US' })

    let user: TestUser

    test.beforeEach(async ({ page, request }) => {
        user = await createUser(request, `Radio ${uniqueSuffix()}`)
        await page.goto('/profiles')
        await profileTile(page, user.name).click()
        await expect(page).toHaveURL(homeUrl)
    })

    test.afterEach(async ({ request }) => {
        await deleteUser(request, user.id)
    })

    test('plays the personal radio from the home page and stops it', async ({ page }) => {
        const radio = part(page, 'radio')
        await expect(radio).toBeVisible()
        await expect(radio.locator("[data-part='radio-title']")).toHaveText('Your radio')
        await expect(radio).toHaveAttribute('data-state', 'idle')
        // A new profile has no history yet: the radios of the largest genres and artists of the
        // library are offered.
        await expect(
            radio.locator("[data-part='radio-group'][data-kind='artist'] [data-part='chip']", {
                hasText: 'E2E Artist',
            }),
        ).toBeVisible()

        await radio.locator("[data-item='start-radio']").click()

        await expect(radio).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })
        await expect(radio.locator("[data-part='radio-status']")).toHaveText('On air')
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })
        await expect(part(page, 'now-playing-title')).not.toBeEmpty()

        // Now Playing shows the songs the radio plays next below the queue.
        await openNowPlaying(page)
        const upcoming = part(page, 'autoplay')
        await expect(upcoming).toHaveAttribute('data-mode', 'radio')
        await expect(upcoming).toHaveAttribute('data-station', 'personal')
        await expect(upcoming.locator("[data-part='section-title']")).toHaveText('Your radio')
        await expect(upcoming.locator("[data-part='autoplay-item']").first()).toBeVisible()
        const playing = await part(page, 'now-playing-title').textContent()
        await expect(upcoming.locator("[data-part='autoplay-item-title']")).not.toContainText([
            playing ?? '',
        ])

        // Removing a waiting song keeps it out of this radio.
        const waiting = upcoming.locator("[data-part='autoplay-item']")
        const before = await waiting.count()
        const removed = await waiting
            .first()
            .locator("[data-part='autoplay-item-title']")
            .textContent()
        await waiting.first().locator("[data-item='remove']").click()
        await expect(upcoming.locator("[data-part='autoplay-item-title']")).not.toContainText([
            removed ?? '',
        ])
        expect(await waiting.count()).toBeLessThanOrEqual(before)

        await upcoming.locator("[data-item='stop-radio']").click()
        await expect(
            page.locator("[data-part='app'] [data-part='autoplay'][data-mode='radio']"),
        ).toHaveCount(0)
        await openHome(page)
        await expect(part(page, 'radio')).toHaveAttribute('data-state', 'idle')
    })

    test('starts the radio of an album from its context menu without the album', async ({
        page,
    }) => {
        await page.goto('/library/albums')
        const tile = part(page, 'tile').filter({
            has: page.locator("[data-part='tile-title']", {
                hasText: 'E2E Album',
            }),
        })
        await tile.click({ button: 'right' })
        await page.locator("[data-part='context-menu'] [data-item='start-radio']").click()

        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })
        const title = part(page, 'now-playing-title')
        await expect(title).not.toBeEmpty()
        expect(albumSongs).not.toContain(await title.textContent())

        await openNowPlaying(page)
        const upcoming = part(page, 'autoplay')
        await expect(upcoming).toHaveAttribute('data-station', 'album')
        await expect(upcoming.locator("[data-part='section-title']")).toHaveText('Radio: E2E Album')
        for (const song of albumSongs) {
            await expect(
                part(page, 'queue-item').filter({ hasText: song }),
                `${song} is not part of the radio of its album`,
            ).toHaveCount(0)
        }
    })

    test('shows on Now Playing why the radio chose each song', async ({ page }, testInfo) => {
        await part(page, 'radio').locator("[data-item='start-radio']").click()
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })

        await openNowPlaying(page)
        // The song that plays, below its artist, and every waiting song of the radio name their
        // reason, with its code for themes.
        const current = part(page, 'stage-info').locator("[data-part='radio-reason']")
        await expect(current).toBeVisible()
        await expect(current.locator("[data-part='label']")).not.toBeEmpty()
        expect(radioReasons).toContain(await current.getAttribute('data-reason'))
        const waiting = part(page, 'autoplay').locator("[data-part='autoplay-item']")
        await expect(waiting.first()).toBeVisible()
        for (const item of await waiting.all()) {
            const reason = item.locator(
                "[data-part='autoplay-item-info'] [data-part='radio-reason']",
            )
            await expect(reason).toBeVisible()
            expect(radioReasons).toContain(await reason.getAttribute('data-reason'))
        }
        await expect(
            part(page, 'queue-item')
                .and(page.locator("[aria-current='true']"))
                .locator("[data-part='radio-reason']"),
        ).toBeVisible()
        await page.screenshot({ path: testInfo.outputPath('radio-reasons.png') })
    })

    test('starts the radio of an artist with its chip and marks the chip', async ({ page }) => {
        const chip = part(page, 'radio').locator(
            "[data-part='radio-group'][data-kind='artist'] [data-part='chip']",
            { hasText: 'E2E Artist' },
        )
        await chip.click()

        await expect(chip).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })
        await expect(chip).toHaveAttribute('aria-pressed', 'true')
        await expect(part(page, 'radio-personal')).toHaveAttribute('data-state', 'idle')
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })

        // The chip stops its radio again.
        await chip.click()
        await expect(chip).toHaveAttribute('data-state', 'idle')
        await expect(chip).toHaveAttribute('aria-pressed', 'false')
    })
})

test.describe('thumbs down in the radio', () => {
    test.use({ storageState: emptyStorageState, locale: 'en-US' })
    test.skip(
        ({ isMobile }) => isMobile,
        'Gives the thumbs down with the mouse; the unit tests cover the phone',
    )

    // Unset while no profile was made: on the phone the tests are skipped before beforeEach, but
    // afterEach runs all the same.
    let user: TestUser | undefined

    test.beforeEach(async ({ page, request }) => {
        user = await createUser(request, `Radio critic ${uniqueSuffix()}`)
        await page.goto('/profiles')
        await profileTile(page, user.name).click()
        await expect(page).toHaveURL(homeUrl)
    })

    test.afterEach(async ({ request }) => {
        if (user) {
            await deleteUser(request, user.id)
            user = undefined
        }
    })

    /**
     * Starts the personal radio, pauses it once it plays and returns the title of the paused song.
     * All songs of the test media but one last 2 seconds, so a playing song can end by itself before
     * a check: the radio would move on without any thumbs down. A paused song stays until the
     * player moves on, and a paused radio reacts to a thumbs down like a playing one, only that it
     * stays paused.
     */
    async function startRadioPaused(page: Page): Promise<string> {
        await part(page, 'radio').locator("[data-item='start-radio']").click()
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'playing', {
            timeout: 15_000,
        })
        await part(page, 'btn-play').click()
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
        const title = part(page, 'now-playing-title')
        await expect(title).not.toBeEmpty()
        return (await title.textContent()) ?? ''
    }

    /** Gives the current song the thumbs down from its menu in the transport bar. */
    async function dislikeCurrent(page: Page): Promise<void> {
        const saved = page.waitForResponse(
            (response) =>
                response.request().method() === 'PUT' &&
                response.url().includes('/api/v1/me/dislikes/tracks/'),
        )
        await part(page, 'now-playing-mini').click({ button: 'right' })
        await page.locator("[data-part='context-menu'] [data-item='dislike']").click()
        expect((await saved).status()).toBe(204)
    }

    test('skips the current song at once while the setting is on', async ({ page }) => {
        const first = await startRadioPaused(page)

        await dislikeCurrent(page)

        await expect(part(page, 'now-playing-title')).not.toHaveText(first)
        await expect(part(page, 'now-playing-title')).not.toBeEmpty()
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    })

    test('keeps the song while the setting is off, also after a reload', async ({ page }) => {
        await page.goto('/settings')
        const setting = page.locator("[data-field='radio-skip-disliked'] input")
        await expect(setting).toBeChecked()
        const saved = page.waitForResponse(
            (response) =>
                response.request().method() === 'PATCH' &&
                response.url().endsWith('/api/v1/me/settings'),
        )
        await setting.uncheck()
        expect((await saved).status()).toBe(200)
        await page.reload()
        await expect(page.locator("[data-field='radio-skip-disliked'] input")).not.toBeChecked()

        await page.goto('/')
        const first = await startRadioPaused(page)
        await dislikeCurrent(page)

        // The radio had time to skip: the song is still the current one.
        await page.waitForTimeout(1500)
        await expect(part(page, 'now-playing-title')).toHaveText(first)
        await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    })
})
