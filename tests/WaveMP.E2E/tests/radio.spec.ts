import { expect, test, type Locator, type Page } from './helpers/test'
import { createUser, deleteUser, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { emptyStorageState } from './helpers/storage'

// The radio with the synthetic test media of scripts/generate-media.sh: E2E Album of E2E Artist
// holds First Song and Second Song, E2E Artist also has Video Only (a music video without audio
// file), and Loose Song stands alone. The radio belongs to the player of a profile, so each test
// selects a profile of its own and the tests that run with the built-in admin keep their player.

const albumSongs = ['First Song', 'Second Song']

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
