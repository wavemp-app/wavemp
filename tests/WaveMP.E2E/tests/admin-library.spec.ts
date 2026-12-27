import { expect, test } from './helpers/test'
import {
    defaultPlaceholderGenres,
    librarySettings,
    resetLibrarySettings,
    updateLibrarySettings,
} from './helpers/api'
import { adminNavItem } from './helpers/navigation'

// The library page of the administration on the desktop and on the smartphone.

test('shows the navigation, the scan and the settings without horizontal scrolling', async ({
    page,
}) => {
    await page.goto('/admin/library')

    await expect(page.locator("[data-view='admin-library']")).toBeVisible()
    await expect(adminNavItem(page, 'admin-library')).toBeVisible()
    await expect(adminNavItem(page, 'admin-jobs')).toBeVisible()
    await expect(page.locator("[data-part='scan-status'] button")).toBeVisible()
    await expect(page.getByRole('region', { name: 'Settings' }).locator('form')).toBeVisible()

    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})

test('shows the jobs page without horizontal scrolling', async ({ page }) => {
    await page.goto('/admin/jobs')

    await expect(page.locator("[data-part='job-item'][data-item='library-scan']")).toBeVisible()
    const covers = page.locator("[data-part='job-item'][data-item='cover-cache']")
    await expect(covers.locator("[data-part='job-name']")).toHaveText('Prepare covers')
    await expect(covers.locator("[data-part='job-meta']")).toContainText('Runs after scans')
    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})

test.describe('settings', () => {
    // The tests change the same settings and reset them afterwards, so they run one after the other.
    test.describe.configure({ mode: 'serial' })

    test.beforeEach(({}, testInfo) => {
        test.skip(testInfo.project.name !== 'chromium', 'Settings are changed on one project only.')
    })

    test.afterEach(async ({ request }) => {
        await resetLibrarySettings(request)
    })

    test('saves the scan interval', async ({ page }) => {
        await page.goto('/admin/library')
        const interval = page.getByLabel('Scan the library')
        await expect(interval).toHaveValue('360')

        await interval.selectOption('720')
        // The library page has further forms (the online search) with their own Save button.
        const form = page.locator("form[data-part='form']").filter({ has: interval })
        await form.getByRole('button', { name: 'Save' }).click()

        await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
            'The settings are saved.',
        )
        await page.reload()
        await expect(page.getByLabel('Scan the library')).toHaveValue('720')
        await adminNavItem(page, 'admin-jobs').click()
        await expect(
            page.locator("[data-part='job-item'][data-item='library-scan'] [data-part='job-meta']"),
        ).toContainText('Every 720 minutes')
    })

    test('keeps a setting changed elsewhere while the page was open', async ({
        page,
        request,
    }) => {
        await page.goto('/admin/library')
        const interval = page.getByLabel('Scan the library')
        await expect(interval).toHaveValue('360')
        const downloads = page.locator("[data-field='subsonic-downloads'] input[type='checkbox']")
        await expect(downloads).not.toBeChecked()

        // Another admin (or another test) changes a setting the form still shows unchanged.
        await updateLibrarySettings(request, { subsonicDownloads: true })

        await interval.selectOption('720')
        const form = page.locator("form[data-part='form']").filter({ has: interval })
        await form.getByRole('button', { name: 'Save' }).click()
        await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
            'The settings are saved.',
        )

        // The form sends only what was changed in it and then shows the settings of the server.
        const saved = await librarySettings(request)
        expect(saved.scanIntervalMinutes).toBe(720)
        expect(saved.subsonicDownloads).toBe(true)
        await expect(downloads).toBeChecked()
    })

    test('edits the placeholder genres, which count as no genre', async ({
        page,
        request,
    }, testInfo) => {
        await page.goto('/admin/library')
        const field = page.locator("[data-field='placeholder-genres']")
        await expect(field).toContainText('Placeholder genres')
        const input = field.locator('input')
        await expect(input).toHaveValue(defaultPlaceholderGenres.join(', '))
        await field.screenshot({ path: testInfo.outputPath('placeholder-genres.png') })

        // No song of the test media has these genres, so the library stays as it is.
        await input.fill('Music, Unknown, Sonstiges, MUSIC')
        const form = page.locator("form[data-part='form']").filter({ has: input })
        await form.getByRole('button', { name: 'Save' }).click()

        await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
            'The settings are saved.',
        )
        // The server leaves out entries with the same normalized name and the form shows its list.
        await expect(input).toHaveValue('Music, Unknown, Sonstiges')
        expect((await librarySettings(request)).placeholderGenres).toEqual([
            'Music',
            'Unknown',
            'Sonstiges',
        ])
    })
})

test.describe('media folders', () => {
    test('lists the media folder from MEDIA_PATH and hides the filter of the library', async ({
        page,
    }) => {
        await page.goto('/admin/library')

        const media = page.locator("[data-part='source-item']").first()
        await expect(media).toHaveAttribute('data-state', /\bactive\b/)
        await expect(media).toHaveAttribute('data-state', /\bmedia-path\b/)
        await expect(media.locator("[data-part='source-path']")).toHaveText('/media')
        await expect(media.locator("[data-part='source-meta']")).toContainText('From MEDIA_PATH')

        // One media folder: the library has nothing to filter by.
        await page.goto('/library/songs')
        await expect(page.locator("[data-part='list-row']").first()).toBeVisible()
        await expect(page.locator("[data-part='source-filter']")).toHaveCount(0)
    })

    test('rejects a folder that does not exist in the container', async ({ page }) => {
        await page.goto('/admin/library')
        await expect(page.locator("[data-part='source-item']").first()).toBeVisible()
        const before = await page.locator("[data-part='source-item']").count()

        await page.locator("[data-item='add-source']").click()
        const dialog = page.locator("dialog[data-part='dialog'][open]")
        await dialog.getByLabel('Name').fill('Missing folder')
        await dialog.getByLabel('Folder in the container').fill('/does-not-exist')
        await dialog.getByRole('button', { name: 'Add' }).click()

        await expect(dialog.locator("[data-part='field-error']")).toHaveText(
            'This folder does not exist in the container. Check the volumes in docker-compose.yml.',
        )
        await dialog.getByRole('button', { name: 'Cancel' }).click()
        await expect(page.locator("[data-part='source-item']")).toHaveCount(before)
    })
})
