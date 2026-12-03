import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { findTrackId, updateLibrarySettings, updateTrackMetadata } from './helpers/api'

// The metadata editor with the synthetic test media of scripts/generate-media.sh:
//   Video Only: a song with a video only, so the editor is greyed out
//   Loose Song: an MP3 without tags in the root; the test writes genre, mood and year and removes
//   them again afterwards, so the other tests keep finding E2E Genre, E2E Mood and 2026 for First
//   Song only.
// The media folder must be writable for the container (see README).

test.describe.configure({ mode: 'serial' })

/**
 * Puts back what the running test changed in the media and the settings. It runs after the test,
 * also after one that ran out of time: Playwright gives the hooks after a test that timed out a
 * time of their own, while the rest of the time of the test would be too short for the writes.
 */
let restore: ((request: APIRequestContext) => Promise<void>) | undefined

test.afterEach(async ({ request }) => {
    const pending = restore
    restore = undefined
    await pending?.(request)
})

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function openDialog(page: Page): Locator {
    return page.locator("[data-part='dialog'][open]")
}

function field(dialog: Locator, name: string): Locator {
    return dialog.locator(`[data-part='field'][data-field='${name}'] input`)
}

/** The names of the artists a token input holds, in their order. */
function artistTokens(dialog: Locator, name: string): Locator {
    return dialog.locator(
        `[data-part='field'][data-field='${name}'] [data-part='artist-token'] [data-field='name']`,
    )
}

async function expectNoHorizontalScroll(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(1)
}

test('shows the editor greyed out with a hint for a song with a video only', async ({
    page,
    request,
    isMobile,
}) => {
    const id = await findTrackId(request, 'Video Only')
    await page.goto(`/library/tracks/${id}`)

    await part(page, 'detail-actions').locator("[data-item='edit-metadata']").click()

    const dialog = openDialog(page)
    await expect(dialog).toBeVisible()
    await expect(field(dialog, 'title')).toHaveValue('Video Only')
    for (const name of ['title', 'artist', 'year', 'genre', 'mood']) {
        await expect(field(dialog, name)).toBeDisabled()
    }
    // No tags to write; the button still saves the cover rule of the song.
    await expect(dialog.locator("[data-part='dialog-footer'] button[type='submit']")).toHaveCount(0)
    await expect(
        dialog.locator("[data-part='dialog-footer'] button[data-variant='primary']"),
    ).toBeEnabled()
    await expect(dialog.locator("[data-part='alert'][data-state='info']")).toBeVisible()
    if (isMobile) {
        await expectNoHorizontalScroll(page)
    }
})

test('edits the genre, mood and year of a song', async ({ page, request }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Writes the file; runs in one project only')

    // The test and the restore after it each write the file and read it again, which takes the
    // server a while on a busy machine, next to the dialog of the test.
    test.slow()
    const id = await findTrackId(request, 'Loose Song')
    restore = async (api) => {
        await updateTrackMetadata(api, id, { genre: null, mood: null, year: null })
        await updateLibrarySettings(api, { fileWatcherEnabled: true })
    }
    // The editor reads the song again itself. Without the file watcher, its writes start no scan
    // that could meet the scan tests running at the same time.
    await updateLibrarySettings(request, { fileWatcherEnabled: false })
    await page.goto(`/library/tracks/${id}`)
    await part(page, 'detail-actions').locator("[data-item='edit-metadata']").click()

    const dialog = openDialog(page)
    await expect(field(dialog, 'title')).toHaveValue('Loose Song')
    await expect(artistTokens(dialog, 'artist')).toHaveText(['Loose Artist'])
    await expect(field(dialog, 'genre')).toBeEditable()
    await field(dialog, 'genre').fill('E2E Edited Genre')
    await expect(field(dialog, 'mood')).toHaveValue('')
    await field(dialog, 'mood').fill('E2E Edited Mood')
    await field(dialog, 'year').fill('1999')
    await dialog.locator("[data-part='dialog-footer'] button[type='submit']").click()

    await expect(openDialog(page)).toHaveCount(0)
    const info = part(page, 'detail-info')
    await expect(info.locator("[data-field='genre'] [data-part='meta-value']")).toHaveText(
        'E2E Edited Genre',
    )
    await expect(info.locator("[data-field='mood'] [data-part='meta-value']")).toHaveText(
        'E2E Edited Mood',
    )
    await expect(info.locator("[data-field='year'] [data-part='meta-value']")).toHaveText('1999')
    await expect(part(page, 'detail-title')).toHaveText('Loose Song')
})

test('adds an artist of the library with the token input and removes it again', async ({
    page,
    request,
    isMobile,
}) => {
    // Nothing is saved: the dialog is left open and the page closed with the test.
    const id = await findTrackId(request, 'Loose Song')
    await page.goto(`/library/tracks/${id}`)
    await part(page, 'detail-actions').locator("[data-item='edit-metadata']").click()

    const dialog = openDialog(page)
    await expect(artistTokens(dialog, 'artist')).toHaveText(['Loose Artist'])
    const input = field(dialog, 'artist')
    await input.fill('e2e art')
    const match = dialog.locator("[data-part='artist-suggestion'][data-state='known']", {
        hasText: 'E2E Artist',
    })
    await expect(match).toBeVisible()
    await expect(input).toHaveAttribute('aria-expanded', 'true')
    await match.click()

    await expect(artistTokens(dialog, 'artist')).toHaveText(['Loose Artist', 'E2E Artist'])
    await expect(input).toHaveValue('')
    if (isMobile) {
        await expectNoHorizontalScroll(page)
    }
    await dialog
        .locator("[data-part='field'][data-field='artist'] [data-part='artist-token']")
        .nth(1)
        .locator("[data-item='remove']")
        .click()
    await expect(artistTokens(dialog, 'artist')).toHaveText(['Loose Artist'])
})

test.describe('on the desktop', () => {
    test.skip(({ isMobile }) => isMobile, 'Desktop only')

    test('opens the editor from the context menu of a song', async ({ page }) => {
        await page.goto('/library/songs')

        await part(page, 'list-row').filter({ hasText: 'First Song' }).click({ button: 'right' })
        await page.locator("[data-part='context-menu'] [data-item='edit-metadata']").click()

        await expect(page).toHaveURL(/\/library\/tracks\/[0-9a-f-]+\?edit=metadata$/)
        const dialog = openDialog(page)
        await expect(field(dialog, 'title')).toHaveValue('First Song')
        await expect(field(dialog, 'genre')).toHaveValue('E2E Genre')
        await expect(field(dialog, 'mood')).toHaveValue('E2E Mood')

        await page.keyboard.press('Escape')

        await expect(openDialog(page)).toHaveCount(0)
        await expect(page).toHaveURL(/\/library\/tracks\/[0-9a-f-]+$/)
    })
})
