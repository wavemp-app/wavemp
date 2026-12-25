import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { adminHeaders, uniqueSuffix } from './helpers/api'

// The media servers of a profile and the import of their playlists. No test reaches a Plex,
// Jellyfin, Emby or Navidrome server: the answers of WaveMP for the connection, the playlists of
// the server (list and preview) and the statistics are simulated in the browser (page.route); the
// import itself goes to the real server, which creates the playlist. The API tests of the server
// cover the media servers with simulated official APIs. Every run uses an id of its own for the
// playlist of the server, so the projects can run side by side.
test.use({ locale: 'en-US' })

type Kind = 'Plex' | 'Jellyfin' | 'Emby' | 'Subsonic'

interface SimulatedServer {
    kind: Kind
    status: 'NotConnected' | 'Connected' | 'AuthorizationFailed'
    serverName?: string | null
    accountName?: string | null
    connectedAt?: string | null
    offersRatings: boolean
    offersPlayCounts: boolean
}

function notConnected(kind: Kind): SimulatedServer {
    return {
        kind,
        status: 'NotConnected',
        offersRatings: kind === 'Plex' || kind === 'Subsonic',
        offersPlayCounts: true,
    }
}

/** Answers the list of the media servers with the current state of each kind. */
async function simulateServers(page: Page, servers: SimulatedServer[]): Promise<void> {
    await page.route(
        (url) => url.pathname === '/api/v1/me/media-servers',
        (route) => route.fulfill({ json: { servers } }),
    )
}

async function expectNoHorizontalScroll(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(1)
}

async function deletePlaylists(request: APIRequestContext, name: string): Promise<void> {
    const headers = await adminHeaders(request)
    const response = await request.get(
        `/api/v1/me/playlists?limit=100&q=${encodeURIComponent(name)}`,
        { headers },
    )
    expect(response.status()).toBe(200)
    for (const playlist of (await response.json()).items as { id: string; name: string }[]) {
        if (playlist.name === name) {
            await request.delete(`/api/v1/me/playlists/${playlist.id}`, { headers })
        }
    }
}

function footerButton(dialog: Locator, item: string): Locator {
    return dialog.locator(`[data-part='dialog-footer'] [data-item='${item}']`)
}

test('connects a Plex server in the settings, tests and disconnects it', async ({
    page,
}, testInfo) => {
    const servers = [notConnected('Plex'), notConnected('Jellyfin'), notConnected('Emby')]
    servers.push(notConnected('Subsonic'))
    const connects: unknown[] = []
    await simulateServers(page, servers)
    await page.route(
        (url) => url.pathname === '/api/v1/me/media-servers/Plex',
        async (route) => {
            if (route.request().method() === 'PUT') {
                connects.push(route.request().postDataJSON())
                servers[0] = {
                    ...servers[0]!,
                    status: 'Connected',
                    serverName: 'Living Room',
                    connectedAt: '2026-12-20T10:00:00Z',
                }
                await route.fulfill({ json: servers[0] })
                return
            }

            servers[0] = notConnected('Plex')
            await route.fulfill({ status: 204 })
        },
    )
    await page.route(
        (url) => url.pathname === '/api/v1/me/media-servers/Plex/tests',
        (route) => route.fulfill({ json: servers[0] }),
    )

    await page.goto('/settings#media-servers')
    const section = page.locator("[data-part='app'] [data-part='section'][data-item='media-servers']")
    const plex = section.locator("[data-part='streaming-connection'][data-item='plex']")
    await expect(plex).toHaveAttribute('data-state', 'not-connected')
    await expect(section.locator("[data-part='streaming-connection']")).toHaveCount(4)
    await section.scrollIntoViewIfNeeded()
    await expectNoHorizontalScroll(page)
    await section.screenshot({ path: testInfo.outputPath('media-servers-settings.png') })

    await plex.locator("[data-item='connect']").click()
    const dialog = page.locator("[data-part='dialog'][open][data-item='media-server-connect']")
    await expect(dialog).toHaveAttribute('data-service', 'plex')
    await expect(dialog.locator("[data-field='user-name']")).toHaveCount(0)
    await dialog.locator("[data-field='address'] input").fill('192.168.1.10:32400')
    await dialog.locator("[data-field='secret'] input").fill('e2e-plex-token')
    await expect(dialog.locator("[data-field='secret'] input")).toHaveAttribute('type', 'password')
    await expectNoHorizontalScroll(page)
    await page.screenshot({ path: testInfo.outputPath('media-server-connect.png') })
    await footerButton(dialog, 'save-media-server').click()

    await expect(dialog).toBeHidden()
    expect(connects).toEqual([
        { address: '192.168.1.10:32400', userName: null, secret: 'e2e-plex-token' },
    ])
    await expect(plex).toHaveAttribute('data-state', 'connected')
    await expect(plex.locator("[data-field='server']")).toHaveText('Server: Living Room')
    await expect(plex.locator("[data-field='connection-result']")).toHaveText(
        'The server is connected.',
    )
    await plex.locator("[data-item='test-connection']").click()
    await expect(plex.locator("[data-field='connection-result']")).toHaveText(
        'The server accepted the connection.',
    )
    await section.screenshot({ path: testInfo.outputPath('media-servers-connected.png') })
    await plex.locator("[data-item='disconnect']").click()
    await expect(plex).toHaveAttribute('data-state', 'not-connected')
})

test('shows why a Jellyfin server refused the connection at the field', async ({ page }) => {
    await simulateServers(page, [notConnected('Plex'), notConnected('Jellyfin')])
    await page.route(
        (url) => url.pathname === '/api/v1/me/media-servers/Jellyfin',
        (route) =>
            route.fulfill({
                status: 422,
                contentType: 'application/problem+json',
                json: { status: 422, code: 'streaming.user_not_found' },
            }),
    )

    await page.goto('/settings#media-servers')
    await page
        .locator("[data-part='app'] [data-part='streaming-connection'][data-item='jellyfin']")
        .locator("[data-item='connect']")
        .click()
    const dialog = page.locator("[data-part='dialog'][open][data-item='media-server-connect']")
    await dialog.locator("[data-field='address'] input").fill('http://jellyfin.home:8096')
    await dialog.locator("[data-field='user-name'] input").fill('Nobody')
    await dialog.locator("[data-field='secret'] input").fill('0123456789abcdef')
    await footerButton(dialog, 'save-media-server').click()

    await expect(dialog.locator("[data-field='user-name'] [data-part='field-error']")).toHaveText(
        'The server has no user of this name.',
    )
    await expect(dialog).toBeVisible()
})

test('imports a playlist of a Navidrome server and takes over its plays', async ({
    page,
    request,
    cleanup,
}, testInfo) => {
    const suffix = uniqueSuffix()
    const name = `E2E Navidrome ${suffix}`
    const sourceId = `0123456789abcdef:e2e${suffix}`
    cleanup(() => deletePlaylists(request, name))
    const statistics: unknown[] = []
    await simulateServers(page, [
        notConnected('Plex'),
        {
            ...notConnected('Subsonic'),
            status: 'Connected',
            serverName: 'navidrome',
            accountName: 'e2e',
            connectedAt: '2026-12-20T10:00:00Z',
        },
    ])
    await page.route('**/api/v1/me/media-servers/Subsonic/import-playlists?**', (route) =>
        route.fulfill({
            json: {
                items: [
                    {
                        id: `e2e${suffix}`,
                        kind: 'Playlist',
                        name,
                        owner: null,
                        songCount: 2,
                        imageUrl: null,
                        canImport: true,
                        importedPlaylistId: null,
                        importedPlaylistName: null,
                    },
                ],
                nextOffset: null,
            },
        }),
    )
    await page.route('**/api/v1/me/media-servers/Subsonic/playlist-import-previews', (route) =>
        route.fulfill({
            json: {
                format: 'Subsonic',
                playlists: [
                    {
                        name,
                        source: { service: 'Subsonic', id: sourceId },
                        sourceKind: 'Playlist',
                        existingPlaylistId: null,
                        songs: [
                            {
                                title: `Never Released ${suffix}`,
                                artists: ['E2E Nobody'],
                                album: null,
                                durationMilliseconds: 200_000,
                                path: `music/E2E Nobody/Never Released ${suffix}.flac`,
                                isrc: null,
                                status: 'Missing',
                                trackId: null,
                                possibleMatchCount: 0,
                            },
                        ],
                        songCount: 1,
                        inLibraryCount: 0,
                        wantedCount: 1,
                        possibleMatchCount: 0,
                    },
                ],
                statistics: {
                    offersRatings: true,
                    offersPlayCounts: true,
                    ratingCount: 1,
                    newRatingCount: 1,
                    playedSongCount: 2,
                    playCount: 7,
                },
            },
        }),
    )
    await page.route('**/api/v1/me/media-servers/Subsonic/statistics-imports', async (route) => {
        statistics.push(route.request().postDataJSON())
        await route.fulfill({
            json: {
                offersRatings: true,
                offersPlayCounts: true,
                ratingCount: 0,
                newRatingCount: 0,
                playedSongCount: 2,
                playCount: 7,
            },
        })
    })

    await page.goto('/playlists')
    await page.locator("[data-part='app'] [data-item='import-subsonic-playlists']").click()
    const dialog = page.locator("[data-part='dialog'][open][data-item='service-playlist-import']")
    await expect(dialog).toHaveAttribute('data-service', 'subsonic')
    const row = dialog.locator("[data-part='service-playlist']", { hasText: name })
    await row.locator("[data-field='service-playlist'] input").check()
    await expectNoHorizontalScroll(page)
    await page.screenshot({ path: testInfo.outputPath('media-server-playlists.png') })
    await footerButton(dialog, 'continue-import').click()

    const flow = dialog.locator("[data-part='playlist-import']")
    await expect(flow).toHaveAttribute('data-state', 'preview')
    await expect(dialog.locator("[data-item='service-summary']")).toHaveText(
        'Navidrome (Subsonic), playlists: 1',
    )
    const parts = dialog.locator("[data-part='import-statistics']")
    await expect(parts).toHaveAttribute('data-state', 'available')
    await expect(parts.locator("[data-field='take-ratings']")).toContainText('new: 1')
    await expect(parts.locator("[data-field='take-plays']")).toContainText('7 plays of 2 songs')
    await parts.locator("[data-field='take-plays'] input").check()
    await parts.scrollIntoViewIfNeeded()
    await expectNoHorizontalScroll(page)
    await page.screenshot({ path: testInfo.outputPath('media-server-preview.png') })
    await footerButton(dialog, 'import-playlists').click()

    await expect(flow).toHaveAttribute('data-state', 'done')
    await expect(dialog.locator("[data-part='import-result']")).toHaveAttribute(
        'data-state',
        'created',
    )
    await expect(dialog.locator("[data-field='statistics-result']")).toHaveText(
        'Taken over: ratings of 0 songs, 7 plays of 2 songs.',
    )
    expect(statistics).toEqual([
        { playlistIds: [`e2e${suffix}`], ratings: false, playCounts: true },
    ])
    await expectNoHorizontalScroll(page)
    await page.screenshot({ path: testInfo.outputPath('media-server-done.png') })
})
