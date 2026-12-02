import { expect, test, type Locator, type Page } from './helpers/test'
import {
    adminHeaders,
    createUser,
    deleteUser,
    findAlbumId,
    findTrackId,
    uniqueSuffix,
} from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { emptyStorageState } from './helpers/storage'

// New covers of albums and songs in their editors (admins): a picture from a file, a paste, a
// drop of a picture of another tab or a typed address. Setting a cover writes into the shared test
// media, so the browser answers the requests that set it (page.route) and the API tests cover what
// the server writes; the loading of addresses is checked against the server itself with addresses
// that lead nowhere, so no test reaches another site.
test.use({ locale: 'en-US' })

/** A small PNG drawn in the browser: the test brings no picture files of its own. */
async function drawnPng(page: Page): Promise<Buffer> {
    const dataUrl = await page.evaluate(() => {
        const canvas = document.createElement('canvas')
        canvas.width = 120
        canvas.height = 90
        const context = canvas.getContext('2d')!
        context.fillStyle = '#2a7fd4'
        context.fillRect(0, 0, 120, 90)
        context.fillStyle = '#ffffff'
        context.fillRect(30, 20, 60, 50)
        return canvas.toDataURL('image/png')
    })
    return Buffer.from(dataUrl.slice(dataUrl.indexOf(',') + 1), 'base64')
}

function coverSection(page: Page): Locator {
    return page.locator(
        "[data-part='dialog'][open] [data-part='section'][data-item='cover-source']",
    )
}

async function openAlbumEditor(page: Page, albumId: string): Promise<Locator> {
    await page.goto(`/library/albums/${albumId}`)
    await page.locator("[data-part='detail-actions'] [data-item='edit-metadata']").click()
    const section = coverSection(page)
    await expect(section).toBeVisible()
    return section
}

/** Answers the request that sets a cover with the place the server would keep it in. */
async function answerCover(page: Page, storage: 'MediaFolder' | 'DataFolder'): Promise<string[]> {
    const types: string[] = []
    await page.route(/\/api\/v1\/(albums|tracks)\/[0-9a-f-]+\/cover$/, async (route) => {
        if (route.request().method() !== 'PUT') {
            await route.fallback()
            return
        }

        types.push(route.request().headers()['content-type'] ?? '')
        await route.fulfill({ json: { storage } })
    })
    return types
}

test.describe('covers of albums and songs', () => {
    test('sets a chosen picture as album cover and says where it is kept', async ({
        page,
        request,
    }) => {
        const types = await answerCover(page, 'DataFolder')
        const section = await openAlbumEditor(page, await findAlbumId(request, 'E2E Album'))
        const source = section.locator("[data-part='image-source']")
        await expect(source).toHaveAttribute('data-state', 'idle')
        await expect(source.locator("[data-field='drop-hint']")).toHaveText(
            'Drop a picture here or paste it',
        )
        await expect(section.locator("[data-part='cover-source']")).toHaveCount(0)

        await source.locator("input[type='file']").setInputFiles({
            name: 'cover.png',
            mimeType: 'image/png',
            buffer: await drawnPng(page),
        })
        await expect(section.locator("[data-part='cover-source']")).toHaveAttribute(
            'data-state',
            'chosen',
        )
        await section.locator("[data-item='save-cover']").click()

        await expect(section.locator("[data-item='storage']")).toHaveAttribute(
            'data-state',
            'data-folder',
        )
        await expect(section.locator("[data-item='storage']")).toContainText('data folder')
        await expect(section.locator("[data-part='cover-source']")).toHaveCount(0)
        expect(types).toEqual(['image/png'])
    })

    test('takes pasted picture data in the editor of a song and closes after saving', async ({
        page,
        request,
    }) => {
        const types = await answerCover(page, 'MediaFolder')
        await page.goto(`/library/tracks/${await findTrackId(request, 'First Song')}`)
        await page.locator("[data-part='detail-actions'] [data-item='edit-metadata']").click()
        const section = coverSection(page)
        const source = section.locator("[data-part='image-source']")
        const png = await drawnPng(page)

        await source.focus()
        await source.evaluate(
            (element, bytes) => {
                const data = new DataTransfer()
                data.items.add(
                    new File([new Uint8Array(bytes)], 'pasted.png', {
                        type: 'image/png',
                    }),
                )
                element.dispatchEvent(
                    new ClipboardEvent('paste', {
                        clipboardData: data,
                        bubbles: true,
                        cancelable: true,
                    }),
                )
            },
            [...png],
        )
        await expect(section.locator("[data-part='cover-source']")).toBeVisible()
        await page
            .locator(
                "[data-part='dialog'][open] [data-part='dialog-footer'] [data-variant='primary']",
            )
            .click()

        await expect(page.locator("[data-part='dialog'][open]")).toHaveCount(0)
        expect(types).toEqual(['image/png'])
    })

    test('loads the picture of a dropped address through the server', async ({ page, request }) => {
        await answerCover(page, 'MediaFolder')
        const png = await drawnPng(page)
        const asked: string[] = []
        await page.route('**/api/v1/image-downloads', async (route) => {
            asked.push((route.request().postDataJSON() as { url: string }).url)
            await route.fulfill({ body: png, contentType: 'image/png' })
        })
        const section = await openAlbumEditor(page, await findAlbumId(request, 'E2E Album'))
        const source = section.locator("[data-part='image-source']")

        await source.evaluate((element) => {
            const data = new DataTransfer()
            data.setData('text/uri-list', 'https://pictures.example/band/front.png')
            element.dispatchEvent(
                new DragEvent('dragover', {
                    dataTransfer: data,
                    bubbles: true,
                    cancelable: true,
                }),
            )
            element.dispatchEvent(
                new DragEvent('drop', {
                    dataTransfer: data,
                    bubbles: true,
                    cancelable: true,
                }),
            )
        })

        await expect(section.locator("[data-part='cover-source']")).toBeVisible()
        await expect(source).toHaveAttribute('data-state', 'idle')
        expect(asked).toEqual(['https://pictures.example/band/front.png'])
    })

    test('shows one general message when the server cannot load an address', async ({
        page,
        request,
    }) => {
        const section = await openAlbumEditor(page, await findAlbumId(request, 'E2E Album'))
        const source = section.locator("[data-part='image-source']")

        // Nothing listens on port 9 of the server itself: the real request fails without leaving it.
        await source.locator("[data-part='image-url'] input").fill('http://127.0.0.1:9/cover.png')
        await source.locator("[data-item='load-image']").click()

        await expect(source.locator("[data-part='alert'][data-state='error']")).toHaveText(
            'The picture could not be loaded. Check the address, or save the picture and choose the file.',
        )
        await expect(source).toHaveAttribute('data-state', 'idle')
        await expect(section.locator("[data-part='cover-source']")).toHaveCount(0)
    })

    test('lists the replaced covers of an album and restores one', async ({ page, request }) => {
        const albumId = await findAlbumId(request, 'E2E Album')
        // The real server lists no replaced cover of the test media.
        const listed = await request.get(`/api/v1/albums/${albumId}/cover/versions`, {
            headers: await adminHeaders(request),
        })
        expect(listed.status()).toBe(200)
        expect((await listed.json()).total).toBe(0)

        const png = await drawnPng(page)
        const kept = {
            id: '0196a0a0-0000-7000-8000-0000000000a1',
            fileName: 'cover.png',
            replacedAt: '2026-11-28T09:30:00Z',
            size: png.length,
            isCurrent: false,
        }
        const newer = {
            ...kept,
            id: '0196a0a0-0000-7000-8000-0000000000a2',
            fileName: 'folder.jpg',
            replacedAt: '2026-12-01T18:05:00Z',
        }
        let versions = [newer, kept]
        const restored: string[] = []
        await page.route(/\/api\/v1\/albums\/[0-9a-f-]+\/cover\/versions(\?.*)?$/, (route) =>
            route.fulfill({
                json: { items: versions, offset: 0, limit: 12, total: versions.length },
            }),
        )
        await page.route(/\/api\/v1\/picture-versions\/[0-9a-f-]+\/picture$/, (route) =>
            route.fulfill({ body: png, contentType: 'image/png' }),
        )
        await page.route(/\/cover\/versions\/[0-9a-f-]+\/restorations$/, async (route) => {
            restored.push(route.request().url())
            versions = [
                { ...newer, id: '0196a0a0-0000-7000-8000-0000000000a3', fileName: 'cover.jpg' },
                newer,
                { ...kept, isCurrent: true },
            ]
            await route.fulfill({ json: { storage: 'MediaFolder' } })
        })

        const section = await openAlbumEditor(page, albumId)
        const list = section.locator("[data-part='picture-versions']")
        await expect(list).toHaveAttribute('data-state', 'ready')
        await expect(list.locator("[data-part='picture-versions-title']")).toHaveText(
            'Replaced pictures',
        )
        const items = list.locator("[data-part='picture-version']")
        await expect(items).toHaveCount(2)
        await expect(items.nth(1).locator("[data-part='picture-version-details']")).toContainText(
            'cover.png',
        )
        await expect(items.nth(1).locator("[data-part='cover-image']")).toBeVisible()

        await items.nth(1).locator("[data-item='restore-picture']").click()

        await expect(list.locator("[data-part='alert']")).toHaveText('The picture was restored.')
        await expect(items).toHaveCount(3)
        await expect(items.nth(2)).toHaveAttribute('data-state', 'current')
        await expect(items.nth(2).locator("[data-part='picture-version-state']")).toHaveText(
            'Shown now',
        )
        await expect(items.nth(2).locator("[data-item='restore-picture']")).toHaveCount(0)
        expect(restored).toEqual([
            expect.stringContaining(
                `/api/v1/albums/${albumId}/cover/versions/${kept.id}/restorations`,
            ),
        ])
    })
})

test.describe('loading pictures from addresses', () => {
    test('answers every failure alike and only to admins or the owner of a playlist', async ({
        request,
    }) => {
        const headers = await adminHeaders(request)
        const bodies = new Set<string>()
        for (const url of [
            'http://127.0.0.1:9/cover.png',
            'http://127.0.0.1:8080/api/v1/health',
            'ftp://127.0.0.1/cover.png',
            'file:///etc/passwd',
        ]) {
            const response = await request.post('/api/v1/image-downloads', {
                headers,
                data: { url },
            })
            expect(response.status(), url).toBe(422)
            const problem = await response.json()
            expect(problem.code, url).toBe('image.not_loaded')
            bodies.add(
                JSON.stringify({
                    ...problem,
                    traceId: undefined,
                    instance: undefined,
                }),
            )
        }
        expect(bodies.size).toBe(1)

        const user = await createUser(request, `Picker ${uniqueSuffix()}`)
        try {
            const session = await request.post('/api/v1/sessions', {
                data: { profileId: user.id },
            })
            const token = (await session.json()).token as string
            const response = await request.post('/api/v1/image-downloads', {
                headers: { Authorization: `Bearer ${token}` },
                data: { url: 'http://127.0.0.1:9/cover.png' },
            })
            expect(response.status()).toBe(403)
            expect((await response.json()).code).toBe('auth.forbidden')
        } finally {
            await deleteUser(request, user.id)
        }
    })
})

test.describe('the cover of an own playlist', () => {
    // The test selects a profile of its own, so it starts without the shared admin session.
    test.use({ storageState: emptyStorageState })

    test('lets the owner of a playlist choose its cover from an address', async ({
        page,
        request,
    }) => {
        const user = await createUser(request, `Mixer ${uniqueSuffix()}`)
        try {
            const session = await request.post('/api/v1/sessions', {
                data: { profileId: user.id },
            })
            const token = (await session.json()).token as string
            const created = await request.post('/api/v1/me/playlists', {
                headers: { Authorization: `Bearer ${token}` },
                data: { name: 'Pictures' },
            })
            expect(created.status()).toBe(201)
            const playlist = (await created.json()) as { id: string }
            await page.goto('/profiles')
            await profileTile(page, user.name).click()
            await expect(page).toHaveURL(homeUrl)
            const png = await drawnPng(page)
            const asked: unknown[] = []
            await page.route('**/api/v1/image-downloads', async (route) => {
                asked.push(route.request().postDataJSON())
                await route.fulfill({ body: png, contentType: 'image/png' })
            })
            const uploaded = page.waitForResponse(
                (response) =>
                    response.url().endsWith(`/api/v1/me/playlists/${playlist.id}/cover`) &&
                    response.request().method() === 'PUT',
            )

            await page.goto(`/playlists/${playlist.id}`)
            await page.locator("[data-part='detail-actions'] [data-item='cover']").click()
            const dialog = page.locator("[data-part='dialog'][data-item='playlist-cover']")
            const address = dialog.locator("[data-part='image-url'] input")
            await address.fill('https://pictures.example/mix.png')
            await address.press('Enter')

            expect((await uploaded).status()).toBe(200)
            await expect(dialog).toBeHidden()
            expect(asked).toEqual([
                {
                    url: 'https://pictures.example/mix.png',
                    playlistId: playlist.id,
                },
            ])
        } finally {
            await deleteUser(request, user.id)
        }
    })
})
