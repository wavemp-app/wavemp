import { expect, test, type Page, type Route } from './helpers/test'
import { updateImportFolderSettings } from './helpers/api'
import { adminNavItem } from './helpers/navigation'

// The page of the watched import folder on the desktop and on the smartphone. Files dropped into
// the import folder would land in the shared media of the other tests, so these tests never put
// files there: the first test reads the real state (whatever the test setup mounted), the others
// answer the requests of the import folder themselves.

test.use({ locale: 'en-US' })

interface FolderState {
    state: string
    fileEvents?: boolean
    waitingCount?: number
    failedCount?: number
    lastCheckedAt?: string | null
}

/** Answers the state of the import folder and records the requests of the page. */
async function mockFolder(page: Page, folder: FolderState): Promise<string[]> {
    const sent: string[] = []
    await page.route('**/api/v1/imports/folder**', async (route: Route) => {
        const request = route.request()
        sent.push(`${request.method()} ${new URL(request.url()).pathname}`)
        if (request.method() === 'POST') {
            return route.fulfill({ status: 202 })
        }
        return route.fulfill({
            status: 200,
            contentType: 'application/json',
            body: JSON.stringify({
                path: '/import',
                fileEvents: true,
                waitingCount: 0,
                failedCount: 0,
                lastCheckedAt: new Date().toISOString(),
                ...folder,
            }),
        })
    })
    return sent
}

function stat(page: Page, item: string) {
    return page.locator(
        `[data-part='import-folder-status'] [data-item='${item}'] [data-part='stat-value']`,
    )
}

test('shows the state and the settings of the import folder without horizontal scrolling', async ({
    page,
}) => {
    const statusResponse = page.waitForResponse(
        (response) => new URL(response.url()).pathname === '/api/v1/imports/folder',
    )
    await page.goto('/admin/import-folder')

    await expect(page.locator("[data-view='admin-import-folder']")).toBeVisible()
    // The import folder belongs to the library page of the administration.
    await expect(adminNavItem(page, 'admin-library')).toHaveAttribute('aria-current', 'page')
    const folder = (await (await statusResponse).json()) as { path: string; state: string }
    const tokens: Record<string, string> = {
        Disabled: 'disabled',
        Missing: 'missing',
        NotWritable: 'not-writable',
        Watching: 'watching',
    }
    await expect(page.locator("[data-part='import-folder-status']")).toHaveAttribute(
        'data-state',
        tokens[folder.state]!,
    )
    await expect(stat(page, 'path')).toHaveText(folder.path)
    await expect(page.getByLabel('Watch the import folder')).toBeEnabled()
    await expect(page.getByLabel('Look into the folder')).toHaveValue(/^\d+$/)
    await expect(
        page.locator("[data-item='import-duplicates'] [role='radio'][aria-checked='true']"),
    ).toHaveCount(1)

    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})

test('is reached from the library page of the administration and from the import page', async ({
    page,
}) => {
    await page.goto('/admin/library')
    await page
        .locator("[data-part='section'][data-item='import-folder']")
        .getByRole('link', { name: 'Open import folder' })
        .click()
    await expect(page).toHaveURL(/\/admin\/import-folder$/)

    await page.goto('/import')
    await page
        .locator("[data-part='form-note'][data-item='import-folder']")
        .getByRole('link', { name: 'Import folder' })
        .click()
    await expect(page.locator("[data-view='admin-import-folder']")).toBeVisible()
})

test('tells what to do when the folder is not mounted', async ({ page }) => {
    await mockFolder(page, { state: 'Missing', fileEvents: false, lastCheckedAt: null })
    await page.goto('/admin/import-folder')

    const status = page.locator("[data-part='import-folder-status']")
    await expect(status).toHaveAttribute('data-state', 'missing')
    await expect(status.locator("[data-part='badge']")).toHaveText('Not mounted')
    await expect(status.locator("[data-item='hint']")).toContainText(
        'The folder /import does not exist in the container.',
    )
    await expect(stat(page, 'last-check')).toHaveText('Not yet')
    await expect(status.getByRole('button', { name: 'Check now' })).toBeDisabled()
})

test('counts the waiting and failed files and looks into the folder on request', async ({
    page,
}) => {
    const sent = await mockFolder(page, { state: 'Watching', waitingCount: 2, failedCount: 1 })
    await page.goto('/admin/import-folder')

    await expect(stat(page, 'detection')).toHaveText('Reported at once')
    await expect(stat(page, 'waiting')).toHaveText('2')
    await expect(stat(page, 'failed')).toHaveText('1')
    await page.getByRole('button', { name: 'Check now' }).click()

    await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
        'WaveMP looks into the import folder now.',
    )
    expect(sent).toContain('POST /api/v1/imports/folder/checks')
})

test('lists the files of the import folder with the uploads', async ({ page }) => {
    const base = {
        origin: 'Folder',
        kind: 'Audio',
        sizeBytes: 4_000_000,
        receivedBytes: 4_000_000,
        createdAt: new Date().toISOString(),
        updatedAt: new Date().toISOString(),
    }
    const items = [
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000201',
            fileName: 'Dropped Song.flac',
            originPath: 'Band/Dropped Song.flac',
            status: 'Imported',
            targetPath: 'Band/Album/01 Dropped Song.flac',
        },
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000202',
            fileName: 'Known Song.mp3',
            originPath: 'Known Song.mp3',
            status: 'Rejected',
            errorCode: 'duplicate',
            failedPath: '_failed/Known Song.mp3',
        },
    ]
    await page.route('**/api/v1/imports?**', (route: Route) =>
        route.fulfill({
            status: 200,
            contentType: 'application/json',
            body: JSON.stringify({ items, offset: 0, limit: 50, total: items.length }),
        }),
    )
    await page.goto('/import')

    const rows = page.locator("[data-part='media-import-item']")
    await expect(rows).toHaveCount(2)
    await expect(rows.first()).toHaveAttribute('data-origin', 'folder')
    await expect(rows.first().locator("[data-item='origin']")).toHaveText(
        'From the import folder: Band/Dropped Song.flac',
    )
    await expect(rows.nth(1).locator("[data-item='error']")).toHaveText(
        'The song is already in the library; the import folder skips duplicates.',
    )
    await expect(rows.nth(1).locator("[data-item='failed-path']")).toHaveText(
        'Moved to _failed/Known Song.mp3',
    )
})

test.describe('changes', () => {
    test.beforeEach(({}, testInfo) => {
        test.skip(
            testInfo.project.name !== 'chromium',
            'The settings of the import folder are changed on one project only.',
        )
    })

    test('saves how often the folder is looked into and what happens to duplicates', async ({
        page,
        request,
        cleanup,
    }) => {
        cleanup(() =>
            updateImportFolderSettings(request, {
                enabled: true,
                pollingIntervalSeconds: 60,
                duplicateHandling: 'Review',
            }),
        )
        await page.goto('/admin/import-folder')
        const interval = page.getByLabel('Look into the folder')
        await expect(interval).toBeEnabled()

        await interval.selectOption('300')
        await page.locator("[data-item='import-duplicates'] [data-item='skip']").click()
        await page.getByRole('button', { name: 'Save' }).click()

        await expect(
            page.locator("[data-part='form'] [data-part='alert'][data-state='success']"),
        ).toHaveText('The settings of the import folder are saved.')
        await page.reload()
        await expect(page.getByLabel('Look into the folder')).toHaveValue('300')
        await expect(
            page.locator("[data-item='import-duplicates'] [data-item='skip']"),
        ).toHaveAttribute('aria-checked', 'true')
    })
})
