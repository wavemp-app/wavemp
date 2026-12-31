import { expect, test, type APIRequestContext, type Page, type Route } from './helpers/test'
import { adminHeaders, deleteUser, uniqueSuffix } from './helpers/api'
import { testDataName } from './helpers/leftovers'
import { chooseFromProfileMenu, homeUrl, profileButton, profileTile } from './helpers/navigation'
import { emptyStorageState } from './helpers/storage'

// The import of audio and video files. Files that would land in the library change the shared
// media of the other tests, so the uploads of these tests are files the server rejects (a text
// file and a damaged MP3 file, which never reach a media folder); the list of finished imports
// with its states is answered by the test itself.

test.use({ locale: 'en-US' })

interface ImportItem {
    id: string
    fileName: string
    status: string
}

/** Removes the imports of the test by their file names, also those a failed test left behind. */
async function removeImports(request: APIRequestContext, names: string[]): Promise<void> {
    const headers = await adminHeaders(request)
    const response = await request.get('/api/v1/imports?limit=100', { headers })
    expect(response.status()).toBe(200)
    const items = (await response.json()).items as ImportItem[]
    for (const item of items.filter((entry) => names.includes(entry.fileName))) {
        await request.delete(`/api/v1/imports/${item.id}`, { headers })
    }
}

/**
 * The bytes of a damaged file, the same in every run: pseudo-random bytes of a fixed seed
 * (mulberry32), in which ffprobe finds no MPEG audio frames. Random bytes of each run were
 * sometimes taken as audio: in one of 40 runs they began with the header of a raw FLAC frame
 * (ff f8), and the server imported them into the shared media.
 */
function damagedFile(length: number): Buffer {
    const bytes = Buffer.alloc(length)
    let state = 4096
    for (let index = 0; index < length; index++) {
        state = (state + 0x6d2b79f5) >>> 0
        let value = Math.imul(state ^ (state >>> 15), state | 1)
        value ^= value + Math.imul(value ^ (value >>> 7), value | 61)
        bytes[index] = (value ^ (value >>> 14)) & 0xff
    }
    return bytes
}

function importItem(page: Page, fileName: string) {
    return page.locator("[data-part='media-import-item']").filter({
        has: page.locator("[data-part='media-import-name']", { hasText: fileName }),
    })
}

test('takes files from the profile menu and shows the result of each file live', async ({
    page,
    request,
    cleanup,
}) => {
    const suffix = uniqueSuffix()
    const text = `notes-${suffix}.txt`
    const broken = `broken-${suffix}.mp3`
    cleanup(() => removeImports(request, [broken]))

    await page.goto('/library/songs')
    await chooseFromProfileMenu(page, 'import')
    await expect(page).toHaveURL(/\/import$/)
    const view = page.locator("[data-view='media-import']")
    await expect(view).toBeVisible()
    await expect(view.locator("[data-item='import-scope']")).toBeVisible()

    await view.locator("[data-part='media-import-drop'] input[type='file']").setInputFiles([
        { name: text, mimeType: 'text/plain', buffer: Buffer.from('Not a song.') },
        { name: broken, mimeType: 'audio/mpeg', buffer: damagedFile(64 * 1024) },
    ])

    // The text file is refused before its upload, the damaged file after the server read it.
    await expect(view.locator("[data-part='media-import-refusal']")).toContainText(
        `${text}: This is not an audio or video file WaveMP plays.`,
    )
    const item = importItem(page, broken)
    await expect(item).toHaveAttribute('data-state', 'rejected', { timeout: 30_000 })
    await expect(item.locator("[data-part='badge']").first()).toHaveText('Rejected')
    await expect(item.locator("[data-item='error']")).toHaveText(
        'The file is damaged or cannot be read.',
    )

    await view.locator("[data-part='media-import-refusal'] [data-item='dismiss']").click()
    await expect(view.locator("[data-part='media-import-refusals']")).toHaveCount(0)
    await item.locator("[data-item='remove-import']").click()
    await expect(item).toHaveCount(0)

    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})

test('keeps the result of the server when the answer of the upload arrives after it', async ({
    page,
    request,
    cleanup,
}) => {
    const broken = `late-${uniqueSuffix()}.mp3`
    cleanup(() => removeImports(request, [broken]))
    await page.goto('/import')
    const view = page.locator("[data-view='media-import']")
    await expect(view).toBeVisible()

    // The answer to the last part (the file waits for its check) reaches the page only after the
    // live change of the check (rejected), like on a busy machine.
    let release: () => void = () => {}
    const held = new Promise<void>((resolve) => (release = resolve))
    await page.route('**/api/v1/imports/*/content**', async (route: Route) => {
        const response = await route.fetch()
        await held
        await route.fulfill({ response })
    })
    await view.locator("[data-part='media-import-drop'] input[type='file']").setInputFiles([
        { name: broken, mimeType: 'audio/mpeg', buffer: damagedFile(64 * 1024) },
    ])
    const item = importItem(page, broken)
    await expect(item).toHaveAttribute('data-state', 'rejected', { timeout: 30_000 })

    release()
    await expect(view.locator("[data-part='media-import-drop']")).toHaveAttribute(
        'data-state',
        'idle',
    )
    await expect(item).toHaveAttribute('data-state', 'rejected')
    await expect(item.locator("[data-item='error']")).toHaveText(
        'The file is damaged or cannot be read.',
    )
})

/**
 * Keeps the page without its real-time connection: live changes of real imports (the uploads of
 * other tests the same admin runs in parallel, files of the import folder) would add entries to a
 * list the test answers itself. Returns the attempts to connect that were cut.
 */
async function withoutRealTime(page: Page): Promise<string[]> {
    const cut: string[] = []
    await page.route('**/api/v1/hubs/devices**', (route: Route) => {
        cut.push(route.request().url())
        return route.abort()
    })
    return cut
}

/** Answers the list of imports with one import of every kind and records what the page sends. */
async function mockImports(page: Page): Promise<string[]> {
    const sent: string[] = []
    const now = Date.now()
    const base = {
        origin: 'Upload',
        kind: 'Audio',
        sizeBytes: 8_000_000,
        receivedBytes: 8_000_000,
        createdAt: new Date(now - 60_000).toISOString(),
        updatedAt: new Date(now - 30_000).toISOString(),
    }
    const items = [
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000101',
            fileName: 'Concert.mkv',
            kind: 'Video',
            receivedBytes: 2_000_000,
            status: 'Uploading',
        },
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000102',
            fileName: 'Second Song.flac',
            status: 'Processing',
            stage: 'LookingUpMetadata',
        },
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000103',
            fileName: 'First Song.flac',
            status: 'Imported',
            targetPath: 'Band/Album/01 First Song.flac',
            trackId: '0193f2a0-0000-7000-8000-0000000001aa',
            duplicateTrackId: '0193f2a0-0000-7000-8000-0000000001bb',
            lookup: { status: 'Matched', score: 92 },
        },
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000104',
            fileName: 'Bought Song.m4a',
            status: 'Rejected',
            errorCode: 'protected',
        },
        {
            ...base,
            id: '0193f2a0-0000-7000-8000-000000000105',
            fileName: '03 Ripped Song.flac',
            origin: 'Cd',
            status: 'Queued',
        },
    ]
    await page.route('**/api/v1/imports**', async (route: Route) => {
        const request = route.request()
        const url = new URL(request.url())
        sent.push(`${request.method()} ${url.pathname}${url.search}`)
        if (request.method() === 'DELETE') {
            return route.fulfill({ status: 204 })
        }
        return route.fulfill({
            status: 200,
            contentType: 'application/json',
            body: JSON.stringify({ items, offset: 0, limit: 50, total: items.length }),
        })
    })
    return sent
}

test('shows uploads, the steps and the results of the imports', async ({ page }) => {
    const cut = await withoutRealTime(page)
    const sent = await mockImports(page)
    await page.goto('/import')
    await expect.poll(() => cut.length).toBeGreaterThan(0)

    const items = page.locator("[data-part='media-import-item']")
    await expect(items).toHaveCount(5)
    await expect(items.locator("[data-part='badge']:first-child")).toHaveText([
        'Uploading',
        'In progress',
        'Imported',
        'Rejected',
        'Waiting',
    ])
    const upload = importItem(page, 'Concert.mkv')
    await expect(upload).toHaveAttribute('data-kind', 'video')
    await expect(upload.locator("[data-part='progress']")).toHaveAttribute('aria-valuenow', '25')
    await expect(importItem(page, 'Second Song.flac').locator("[data-item='stage']")).toHaveText(
        'Looking up metadata',
    )
    const imported = importItem(page, 'First Song.flac')
    await expect(imported.locator("[data-part='media-import-path']")).toHaveText(
        'Band/Album/01 First Song.flac',
    )
    await expect(imported.locator("[data-part='badge'][data-state='duplicate']")).toHaveText(
        'Possible duplicate',
    )
    await expect(imported.locator("[data-item='open-track']")).toHaveAttribute(
        'href',
        '/library/tracks/0193f2a0-0000-7000-8000-0000000001aa',
    )
    await expect(importItem(page, 'Bought Song.m4a').locator("[data-item='error']")).toHaveText(
        'The file is copy-protected (DRM).',
    )
    // A track of a ripped audio CD names where it came from.
    const ripped = importItem(page, '03 Ripped Song.flac')
    await expect(ripped).toHaveAttribute('data-origin', 'cd')
    await expect(ripped.locator("[data-item='origin']")).toHaveText('From an audio CD')
    // The server works on the second import: it cannot be removed meanwhile.
    await expect(
        importItem(page, 'Second Song.flac').locator("[data-item='remove-import']"),
    ).toBeDisabled()

    await imported.locator("[data-item='remove-import']").click()
    await expect(imported).toHaveCount(0)
    expect(sent).toContain('DELETE /api/v1/imports/0193f2a0-0000-7000-8000-000000000103')

    await page.locator("[data-item='import-scope'] [data-item='mine']").click()
    await expect.poll(() => sent.at(-1)).toBe('GET /api/v1/imports?offset=0&limit=50&mine=true')
})

test.describe('as another profile', () => {
    test.use({ storageState: emptyStorageState })

    async function createProfile(
        request: APIRequestContext,
        canImportFiles: boolean,
    ): Promise<{ id: string; name: string }> {
        const response = await request.post('/api/v1/users', {
            data: {
                name: testDataName(`Importer ${uniqueSuffix()}`),
                role: 'User',
                canImportFiles,
            },
            headers: await adminHeaders(request),
        })
        expect(response.status()).toBe(201)
        return (await response.json()) as { id: string; name: string }
    }

    test('finds the import only with the permission of the admin', async ({
        page,
        request,
        cleanup,
    }) => {
        const importer = await createProfile(request, true)
        cleanup(() => deleteUser(request, importer.id))
        const other = await createProfile(request, false)
        cleanup(() => deleteUser(request, other.id))

        await page.goto('/profiles')
        await profileTile(page, importer.name).click()
        await expect(page).toHaveURL(homeUrl)
        await chooseFromProfileMenu(page, 'import')
        await expect(page).toHaveURL(/\/import$/)
        // Profiles that are no admins see only their own imports, without a choice.
        await expect(page.locator("[data-view='media-import']")).toBeVisible()
        await expect(page.locator("[data-item='import-scope']")).toHaveCount(0)

        await chooseFromProfileMenu(page, 'switch-profile')
        await profileTile(page, other.name).click()
        await expect(page).toHaveURL(homeUrl)
        await profileButton(page).click()
        await expect(page.locator("[data-part='context-menu'] [data-item='settings']")).toBeVisible()
        await expect(page.locator("[data-part='context-menu'] [data-item='import']")).toHaveCount(0)
        await page.keyboard.press('Escape')
        await page.goto('/import')
        await expect(page).toHaveURL(homeUrl)
    })
})
