import { expect, test, type Page } from './helpers/test'
import { createUser, deleteUser, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { emptyStorageState } from './helpers/storage'

// Imports a library file of the Music app or of iTunes (Library.xml) with the synthetic test media
// of scripts/generate-media.sh: E2E Album of E2E Artist holds First Song and Second Song. The file
// names First Song by its tags, Second Song under other tags by the path of its file and a song
// the library does not have. A profile of its own takes the ratings, plays and playlist, so the
// statistics of the shared admin profile stay as they are; its deletion removes them again, and
// the wanted song goes with the next scan.
test.use({ storageState: emptyStorageState, locale: 'en-US' })

let user: TestUser

test.beforeEach(async ({ request }) => {
    user = await createUser(request, `Lia ${uniqueSuffix()} Library`)
})

test.afterEach(async ({ request }) => {
    await deleteUser(request, user.id)
})

function libraryFile(suffix: string): Buffer {
    const track = (id: number, keys: string) =>
        `\t\t<key>${id}</key>\n\t\t<dict>\n\t\t\t<key>Track ID</key><integer>${id}</integer>\n` +
        `${keys}\t\t\t<key>Track Type</key><string>File</string>\n\t\t</dict>\n`
    const text = (key: string, value: string) => `\t\t\t<key>${key}</key><string>${value}</string>\n`
    const integer = (key: string, value: number) =>
        `\t\t\t<key>${key}</key><integer>${value}</integer>\n`
    const date = (key: string, value: string) => `\t\t\t<key>${key}</key><date>${value}</date>\n`
    return Buffer.from(
        [
            '<?xml version="1.0" encoding="UTF-8"?>',
            '<!DOCTYPE plist PUBLIC "-//Apple Computer//DTD PLIST 1.0//EN" "PropertyList-1.0.dtd">',
            '<plist version="1.0">',
            '<dict>',
            '\t<key>Major Version</key><integer>1</integer>',
            '\t<key>Application Version</key><string>12.13.2.3</string>',
            '\t<key>Tracks</key>',
            '\t<dict>',
            track(
                1,
                text('Name', 'First Song') +
                    text('Artist', 'E2E Artist') +
                    integer('Rating', 80) +
                    integer('Play Count', 3) +
                    date('Play Date UTC', '2024-05-06T07:08:09Z'),
            ) +
                track(
                    2,
                    text('Name', 'Track 02') +
                        text('Artist', 'Unknown Artist') +
                        integer('Play Count', 2) +
                        date('Play Date UTC', '2024-05-06T07:08:09Z') +
                        text(
                            'Location',
                            'file:///Users/someone/Music/E2E%20Artist/E2E%20Album/02%20-%20Second%20Song.flac',
                        ),
                ) +
                track(
                    3,
                    text('Name', `Never Released ${suffix}`) +
                        text('Artist', 'E2E Nobody') +
                        integer('Total Time', 183_000),
                ),
            '\t</dict>',
            '\t<key>Playlists</key>',
            '\t<array>',
            '\t\t<dict>',
            text('Name', `Road Trip ${suffix}`),
            '\t\t\t<key>Playlist Items</key>',
            '\t\t\t<array>',
            ...[2, 1, 3].map(
                (id) => `\t\t\t\t<dict><key>Track ID</key><integer>${id}</integer></dict>`,
            ),
            '\t\t\t</array>',
            '\t\t</dict>',
            '\t</array>',
            '</dict>',
            '</plist>',
            '',
        ].join('\n'),
        'utf8',
    )
}

async function selectProfile(page: Page): Promise<void> {
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    await expect(page).toHaveURL(homeUrl)
}

async function expectNoHorizontalScroll(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(1)
}

function statValues(page: Page, section: string) {
    return page.locator(
        `[data-part='section'][data-item='${section}'] [data-part='stat-item'] [data-part='stat-value']`,
    )
}

test('imports a library file with its playlists, ratings and play counts', async ({ page }) => {
    const suffix = uniqueSuffix()
    await selectProfile(page)
    await page.goto('/settings')
    await page.locator("[data-part='section'][data-item='library-import'] a").click()
    await expect(page).toHaveURL(/\/settings\/library-import$/)
    const view = page.locator("[data-view='settings-library-import']")
    await expect(view).toHaveAttribute('data-state', 'choose')
    await expect(view.locator("[data-part='import-source']")).toBeVisible()
    await expectNoHorizontalScroll(page)

    await view.locator("[data-field='library-file']").setInputFiles({
        name: 'Library.xml',
        mimeType: 'text/xml',
        buffer: libraryFile(suffix),
    })

    await expect(view).toHaveAttribute('data-state', 'preview')
    await expect(statValues(page, 'library-songs')).toHaveText(['3', '2', '1'])
    await expect(view.locator("[data-field='import-playlists']")).toContainText(
        'Playlists (new: 1)',
    )
    await expect(view.locator("[data-field='import-ratings']")).toContainText('Ratings (new: 1)')
    await expect(view.locator("[data-field='import-plays']")).toContainText(
        'Play counts (5 plays of 2 songs)',
    )
    // A profile that is no admin keeps the dates added of the library.
    await expect(view.locator("[data-field='import-dates-added'] input")).toBeDisabled()
    const playlist = view.locator("[data-part='library-import-playlist']")
    await expect(playlist).toHaveAttribute('data-state', 'new')
    await expect(playlist.locator("[data-field='playlist-counts']")).toHaveText(
        'Songs: 3, in the library: 2, wanted: 1',
    )
    await expect(view.locator("[data-part='library-import-song']")).toHaveText([
        `Never Released ${suffix}E2E Nobody`,
    ])
    await expectNoHorizontalScroll(page)

    await view.locator("[data-item='import-library']").click()

    await expect(view).toHaveAttribute('data-state', 'done')
    await expect(view.locator("[data-item='library-import-done']")).toHaveText(
        'The library file was imported.',
    )
    await expect(statValues(page, 'library-import-parts')).toHaveText(['1', '5', '0'])
    await expect(playlist).toHaveAttribute('data-state', 'imported')
    await expectNoHorizontalScroll(page)

    await playlist.locator("a[data-field='playlist-name']").click()
    await expect(page).toHaveURL(/\/playlists\/[0-9a-f-]+$/)
    const rows = page.locator("[data-part='app'] [data-part='list-row']")
    await expect(rows).toHaveCount(3)
    await expect(rows.nth(2)).toHaveAttribute('data-state', /wanted/)
})
