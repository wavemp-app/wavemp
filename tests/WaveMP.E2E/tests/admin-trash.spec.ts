import { expect, test, type Page, type Route } from './helpers/test'
import { updateTrashSettings } from './helpers/api'
import { adminNavItem } from './helpers/navigation'

// The trash page of the administration on the desktop and on the smartphone. The files of the
// trash come from the shared media: other tests may replace covers or lyrics at the same time, so
// the tests that act on files answer the requests of the trash themselves and never change the
// media; the first test reads the real state and accepts any number of files.

interface MockFile {
    id: string
    originalPath: string
    fileName: string
    directoryPath: string
    sizeBytes: number
    reason: string
}

const files: MockFile[] = [
    {
        id: '0193f2a0-0000-7000-8000-000000000001',
        originalPath: 'E2E Artist/E2E Album/cover.png',
        fileName: 'cover.png',
        directoryPath: 'E2E Artist/E2E Album',
        sizeBytes: 2_000_000,
        reason: 'Replaced',
    },
    {
        id: '0193f2a0-0000-7000-8000-000000000002',
        originalPath: 'Loose Artist - Loose Song.lrc',
        fileName: 'Loose Artist - Loose Song.lrc',
        directoryPath: '',
        sizeBytes: 1_000_000,
        reason: 'Replaced',
    },
]

/**
 * Answers the requests of the trash with the files above and records what the page sends;
 * restoring answers with the code of the parameter.
 */
async function mockTrash(page: Page, restoreProblem?: string): Promise<string[]> {
    const sent: string[] = []
    const json = (route: Route, body: unknown, status = 200) =>
        route.fulfill({
            status,
            contentType: status >= 400 ? 'application/problem+json' : 'application/json',
            body: JSON.stringify(body),
        })
    const now = Date.now()
    const items = files.map((file) => ({
        ...file,
        sourceId: '0193f2a0-0000-7000-8000-0000000000aa',
        sourceName: 'Music',
        trashedAt: new Date(now - 86_400_000).toISOString(),
        expiresAt: new Date(now + 29 * 86_400_000).toISOString(),
    }))
    await page.route('**/api/v1/trash/**', async (route) => {
        const request = route.request()
        const url = new URL(request.url())
        sent.push(`${request.method()} ${url.pathname}${url.search}`)
        if (url.pathname.endsWith('/summary')) {
            return json(route, {
                count: 2,
                totalSizeBytes: 3_000_000,
                retentionDays: 30,
            })
        }
        if (request.method() === 'GET') {
            return json(route, {
                items,
                offset: 0,
                limit: 100,
                total: items.length,
            })
        }
        if (url.pathname.endsWith('/restorations') && restoreProblem) {
            return json(route, { status: 409, code: restoreProblem }, 409)
        }
        if (request.method() === 'DELETE' && url.pathname.endsWith('/files')) {
            return json(route, { deletedCount: 2, failedCount: 0 })
        }
        return route.fulfill({ status: 204 })
    })
    return sent
}

test('shows the state, the files and the settings of the trash without horizontal scrolling', async ({
    page,
}) => {
    const summaryResponse = page.waitForResponse(
        (response) => new URL(response.url()).pathname === '/api/v1/trash/summary',
    )
    await page.goto('/admin/trash')

    await expect(page.locator("[data-view='admin-trash']")).toBeVisible()
    // The trash belongs to the library page of the administration.
    await expect(adminNavItem(page, 'admin-library')).toHaveAttribute('aria-current', 'page')
    const summary = (await (await summaryResponse).json()) as {
        count: number
        retentionDays: number
    }
    const status = page.locator("[data-part='trash-status']")
    await expect(status).toHaveAttribute('data-state', summary.count > 0 ? 'filled' : 'empty')
    await expect(status.locator("[data-item='files'] [data-part='stat-value']")).toHaveText(
        summary.count.toLocaleString('en-US'),
    )
    await expect(status.locator("[data-item='retention'] [data-part='stat-value']")).toHaveText(
        String(summary.retentionDays),
    )
    await expect(page.getByLabel('Days to keep files')).toHaveValue(String(summary.retentionDays))
    if (summary.count === 0) {
        await expect(page.locator("[data-part='empty-state']")).toHaveText('The trash is empty.')
        await expect(status.getByRole('button', { name: 'Empty trash' })).toBeDisabled()
    } else {
        await expect(page.locator("[data-part='trash-item']").first()).toBeVisible()
    }

    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})

test('is reached from the library page of the administration', async ({ page }) => {
    await page.goto('/admin/library')

    const section = page.locator("[data-part='section'][data-item='trash']")
    await section.getByRole('link', { name: 'Open trash' }).click()

    await expect(page).toHaveURL(/\/admin\/trash$/)
    await expect(page.locator("[data-view='admin-trash']")).toBeVisible()
})

test('lists the files with their reason, folder and size and restores one', async ({ page }) => {
    const sent = await mockTrash(page)
    await page.goto('/admin/trash')

    const items = page.locator("[data-part='trash-item']")
    await expect(items).toHaveCount(2)
    await expect(items.first()).toHaveAttribute('data-kind', 'replaced')
    await expect(items.first().locator("[data-part='trash-name']")).toHaveText('cover.png')
    await expect(items.first().locator("[data-part='trash-path']")).toHaveText(
        'E2E Artist/E2E Album',
    )
    await expect(items.nth(1).locator("[data-part='trash-path']")).toHaveText('/')
    await expect(items.first().locator("[data-item='size']")).toHaveText('2 MB')

    await items.first().getByRole('button', { name: 'Restore cover.png' }).click()

    await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
        'E2E Artist/E2E Album/cover.png is back in its folder. The next scan adds it to the library again.',
    )
    expect(sent).toContain(`POST /api/v1/trash/files/${files[0]!.id}/restorations`)
    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})

test('never replaces a file when it restores', async ({ page }) => {
    await mockTrash(page, 'trash.target_exists')
    await page.goto('/admin/trash')

    await page.getByRole('button', { name: 'Restore cover.png' }).click()

    await expect(page.locator("[data-part='alert'][data-state='error']")).toHaveText(
        'Another file is at E2E Artist/E2E Album/cover.png. Move or rename it first, then restore again.',
    )
})

test('names the file before it deletes it for good and the files before it empties the trash', async ({
    page,
}) => {
    const sent = await mockTrash(page)
    await page.goto('/admin/trash')

    await page
        .getByRole('button', {
            name: 'Delete Loose Artist - Loose Song.lrc for good',
        })
        .click()
    const deleteDialog = page.locator("[data-part='dialog'][data-item='delete-trashed-file']")
    await expect(deleteDialog.locator("[data-part='dialog-title']")).toHaveText('Delete for good')
    await expect(deleteDialog.locator("[data-part='dialog-body']")).toContainText(
        'Loose Artist - Loose Song.lrc (1 MB)',
    )
    await deleteDialog.getByRole('button', { name: 'Delete', exact: true }).click()
    await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
        'Loose Artist - Loose Song.lrc is deleted for good.',
    )

    await page
        .locator("[data-part='trash-status']")
        .getByRole('button', { name: 'Empty trash' })
        .click()
    const emptyDialog = page.locator("[data-part='dialog'][data-item='empty-trash']")
    await expect(emptyDialog.locator("[data-part='dialog-body']")).toContainText(
        'Files: 2, total size: 3 MB.',
    )
    await emptyDialog.getByRole('button', { name: 'Delete all' }).click()
    await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
        'The trash is empty.',
    )
    expect(sent).toContain(`DELETE /api/v1/trash/files/${files[1]!.id}`)
    expect(sent).toContain('DELETE /api/v1/trash/files')
})

test.describe('changes', () => {
    test.beforeEach(({}, testInfo) => {
        test.skip(
            testInfo.project.name !== 'chromium',
            'The settings of the trash are changed on one project only.',
        )
    })

    test('saves how many days files are kept', async ({ page, request, cleanup }) => {
        cleanup(() => updateTrashSettings(request, 30))
        await page.goto('/admin/trash')
        const retention = page.getByLabel('Days to keep files')
        await expect(retention).toBeEnabled()
        await expect(retention).toHaveValue('30')

        await retention.selectOption('7')
        await page.getByRole('button', { name: 'Save' }).click()

        await expect(page.locator("[data-part='alert'][data-state='success']")).toHaveText(
            'The settings are saved.',
        )
        await expect(
            page.locator(
                "[data-part='trash-status'] [data-item='retention'] [data-part='stat-value']",
            ),
        ).toHaveText('7')
        await page.reload()
        await expect(page.getByLabel('Days to keep files')).toHaveValue('7')
    })
})
