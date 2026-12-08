import { expect, test, type Page, type Route } from './helpers/test'
import { adminHeaders } from './helpers/api'

// The streaming services: the settings of a profile, the page of a service and the transport bar
// while a service plays. No test reaches Spotify or Apple Music: the answers of WaveMP to the
// requests of the web app are simulated in the browser (page.route), and so is MusicKit, the
// script of Apple. The API tests of the server cover the services with simulated official APIs.
test.use({ locale: 'en-US' })

const spotifyPlayer = {
    isActive: true,
    isPlaying: true,
    positionMilliseconds: 42_000,
    contextUri: 'spotify:playlist:p1',
    device: {
        id: 'kitchen',
        name: 'Kitchen speaker',
        type: 'Speaker',
        isActive: true,
        isRestricted: false,
        volumePercent: 60,
        supportsVolume: true,
    },
    track: {
        id: 't1',
        uri: 'spotify:track:t1',
        name: 'Glass Harbour',
        artists: ['Lumen Field'],
        album: 'Tidewater',
        durationMilliseconds: 213_000,
        image: null,
        isPlayable: true,
        externalUrl: 'https://open.spotify.com/track/t1',
    },
}

const phone = {
    id: 'phone',
    name: 'Phone',
    type: 'Smartphone',
    isActive: false,
    isRestricted: false,
    volumePercent: 30,
    supportsVolume: true,
}

/** Answers the endpoints of the streaming services in the browser; returns the sent commands. */
async function simulateStreaming(page: Page, spotifyStatus = 'Connected', appleMusic = false) {
    const commands: unknown[] = []
    await page.route('**/api/v1/me/streaming-services', (route) =>
        route.fulfill({
            json: {
                spotify: {
                    status: spotifyStatus,
                    accountName: spotifyStatus === 'Connected' ? 'e2e-listener' : null,
                    premium: true,
                    connectedAt: spotifyStatus === 'Connected' ? '2026-12-01T10:00:00Z' : null,
                },
                appleMusic: { available: appleMusic },
            },
        }),
    )
    await page.route('**/api/v1/me/spotify/player', (route) =>
        route.fulfill({ json: spotifyPlayer }),
    )
    await page.route('**/api/v1/me/spotify/devices', (route) =>
        route.fulfill({ json: { devices: [spotifyPlayer.device, phone] } }),
    )
    await page.route('**/api/v1/me/spotify/player/commands', async (route: Route) => {
        commands.push(route.request().postDataJSON())
        await route.fulfill({ status: 204 })
    })
    await page.route('**/api/v1/me/spotify/playlists?**', (route) =>
        route.fulfill({
            json: {
                items: [
                    {
                        id: 'p1',
                        uri: 'spotify:playlist:p1',
                        name: 'Sunday Morning',
                        owner: 'e2e-listener',
                        trackCount: 2,
                        image: null,
                        externalUrl: null,
                    },
                ],
                offset: 0,
                limit: 50,
                total: 1,
            },
        }),
    )
    await page.route('**/api/v1/me/spotify/playlists/p1/tracks?**', (route) =>
        route.fulfill({
            json: {
                items: [
                    spotifyPlayer.track,
                    {
                        ...spotifyPlayer.track,
                        id: 't2',
                        uri: 'spotify:track:t2',
                        name: 'Low Tide',
                    },
                ],
                offset: 0,
                limit: 50,
                total: 2,
            },
        }),
    )
    return commands
}

/** A stand-in for MusicKit on the web: signs in at once and plays nothing for real. */
const fakeMusicKit = `
(() => {
    const listeners = {}
    const emit = (name) => (listeners[name] || []).forEach((listener) => listener())
    const music = {
        isAuthorized: false,
        isPlaying: false,
        currentPlaybackTime: 0,
        currentPlaybackDuration: 0,
        volume: 1,
        nowPlayingItem: null,
        async authorize() { music.isAuthorized = true; emit('authorizationStatusDidChange'); return 'user' },
        async unauthorize() { music.isAuthorized = false; emit('authorizationStatusDidChange') },
        async setQueue(options) {
            window.__queuedPlaylist = options.playlist
            music.nowPlayingItem = { title: 'Harbour Lights', artistName: 'E2E Band', albumName: 'Coast' }
            music.currentPlaybackDuration = 180
            music.isPlaying = true
            emit('nowPlayingItemDidChange')
            emit('playbackStateDidChange')
        },
        async play() { music.isPlaying = true; emit('playbackStateDidChange') },
        pause() { music.isPlaying = false; emit('playbackStateDidChange') },
        async skipToNextItem() {},
        async skipToPreviousItem() {},
        async seekToTime(seconds) { music.currentPlaybackTime = seconds; emit('playbackTimeDidChange') },
        addEventListener(name, listener) { (listeners[name] = listeners[name] || []).push(listener) },
        removeEventListener() {},
        api: {
            async music() {
                return { data: { data: [{ id: 'p.road', attributes: { name: 'Road Trip' } }], meta: { total: 1 } } }
            },
        },
    }
    window.MusicKit = {
        async configure(options) { window.__developerToken = options.developerToken; return music },
    }
    document.dispatchEvent(new Event('musickitloaded'))
})()
`

test('offers no streaming service before the profile sets one up', async ({ page }) => {
    await simulateStreaming(page, 'NotConfigured')
    await page.goto('/library/albums')

    await expect(page.locator("[data-part='tree-item']").first()).toBeAttached()
    await expect(page.locator("[data-part='tree-item'][href^='/streaming']")).toHaveCount(0)
    await page.goto('/streaming/spotify')
    const view = page.locator("[data-part='view'][data-view='streaming']")
    await expect(view.locator("[data-part='empty-state']")).toHaveAttribute(
        'data-state',
        'not-configured',
    )
    await expect(view.locator("[data-item='streaming-settings']")).toHaveAttribute(
        'href',
        '/settings#streaming',
    )
})

test('remote-controls Spotify apart from the own music', async ({ page }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'The desktop shows the transport bar in full.')
    const commands = await simulateStreaming(page)
    await page.goto('/library/albums')

    const node = page.locator("[data-part='tree-item'][href='/streaming/spotify']").last()
    await expect(node).toBeVisible()
    await node.click()

    const view = page.locator("[data-part='view'][data-view='streaming']")
    await expect(view).toHaveAttribute('data-source', 'spotify')
    await expect(view.locator("[data-part='streaming-notice']")).toContainText(
        'not part of your library',
    )
    const remote = view.locator("[data-part='streaming-remote']")
    await expect(remote).toHaveAttribute('data-state', 'playing')
    await expect(remote.locator("[data-part='streaming-title']")).toHaveText('Glass Harbour')
    await expect(remote.locator("[data-part='streaming-source']")).toHaveText(
        'Plays at Spotify on Kitchen speaker',
    )
    await expect(remote.locator("[data-field='streaming-device'] option")).toHaveText([
        'Kitchen speaker',
        'Phone',
    ])

    // A playlist opens its songs; a song plays the playlist from there on the chosen device.
    await view
        .locator("[data-part='streaming-item-info']", {
            hasText: 'Sunday Morning',
        })
        .click()
    await expect(view.locator("[data-part='streaming-detail']")).toContainText('Sunday Morning')
    const songs = view.locator("[data-part='streaming-item']")
    await expect(songs).toHaveCount(2)
    await expect(songs.nth(0)).toHaveAttribute('data-state', 'current')
    await songs.nth(1).locator("button[data-item='play']").click()
    await expect
        .poll(() => commands)
        .toContainEqual({
            type: 'Play',
            deviceId: 'kitchen',
            contextUri: 'spotify:playlist:p1',
            offsetUri: 'spotify:track:t2',
        })

    // The transport bar shows Spotify in place of the own player until the profile goes back.
    const transport = page.locator("[data-part='transport'][data-source='spotify']")
    await expect(transport).toBeVisible()
    await expect(transport.locator("[data-part='streaming-source']")).toHaveText(
        'Plays at Spotify on Kitchen speaker',
    )
    await expect(page.locator("[data-part='transport']:not([data-source])")).toBeHidden()
    await transport.locator("[data-part='btn-play']").click()
    await expect.poll(() => commands).toContainEqual({ type: 'Pause' })

    // Paused, the song moves to the phone and waits there.
    await remote.locator("[data-field='streaming-device'] select").selectOption('phone')
    await expect
        .poll(() => commands)
        .toContainEqual({
            type: 'Transfer',
            deviceId: 'phone',
            play: false,
        })

    await transport.locator("[data-part='btn-own-music']").click()
    await expect(transport).toHaveCount(0)
    await expect(page.locator("[data-part='transport']")).toBeVisible()
})

test('sets up the Spotify app of the profile in the settings', async ({ page }) => {
    await simulateStreaming(page, 'NotConfigured')
    const saved: unknown[] = []
    await page.route('**/api/v1/me/service-keys', (route) =>
        route.fulfill({ json: { services: [] } }),
    )
    await page.route('**/api/v1/me/service-keys/Spotify', async (route) => {
        saved.push(route.request().postDataJSON())
        await route.fulfill({
            json: {
                service: 'Spotify',
                status: 'NotTested',
                source: 'Settings',
                fields: [
                    { field: 'ClientId', isSet: true, maxLength: 64 },
                    { field: 'ClientSecret', isSet: true, maxLength: 64 },
                ],
            },
        })
    })
    await page.goto('/settings#streaming')

    const section = page.locator("[data-part='section'][data-item='streaming']")
    const item = section.locator("[data-part='service-item'][data-item='spotify']")
    await expect(item.locator("[data-part='service-limit']")).toHaveCount(2)
    await item.locator("[data-item='guide'] [data-part='disclosure-summary']").click()
    const origin = new URL(page.url()).origin
    await expect(item.locator("[data-part='guide-value-text']")).toHaveText(
        `${origin}/settings/streaming/spotify`,
    )
    await expect(item.locator("[data-item='spotify-dashboard']")).toHaveAttribute(
        'href',
        'https://developer.spotify.com/dashboard',
    )

    await item.locator("[data-field='client-id'] input").fill('e2eClientId')
    await item.locator("[data-field='client-secret'] input").fill('e2eSecret')
    await item.locator("button[data-item='save']").click()

    await expect(item.locator("[data-field='result']")).toContainText('was saved')
    expect(saved).toEqual([{ clientId: 'e2eClientId', clientSecret: 'e2eSecret' }])
    await expect(section.locator("[data-field='terms']")).toContainText('does not download')
})

test('plays the playlists of Apple Music through MusicKit', async ({ page }) => {
    await simulateStreaming(page, 'NotConfigured', true)
    await page.route('**/api/v1/me/apple-music/developer-token', (route) =>
        route.fulfill({
            json: {
                token: 'e2e-developer-token',
                expiresAt: '2026-12-31T00:00:00Z',
            },
        }),
    )
    await page.route('https://js-cdn.music.apple.com/**', (route) =>
        route.fulfill({ contentType: 'text/javascript', body: fakeMusicKit }),
    )
    await page.goto('/streaming/apple-music')

    const panel = page.locator("[data-part='streaming-panel'][data-item='apple-music']")
    await expect(panel).toHaveAttribute('data-state', 'signed-out')
    expect(
        await page.evaluate(() => (window as { __developerToken?: string }).__developerToken),
    ).toBe('e2e-developer-token')
    await panel.locator("button[data-item='sign-in']").click()
    await expect(panel).toHaveAttribute('data-state', 'signed-in')

    const playlist = panel.locator("[data-part='streaming-item']", {
        hasText: 'Road Trip',
    })
    await playlist.locator("button[data-item='play']").click()
    await expect(panel.locator("[data-part='streaming-title']")).toHaveText('Harbour Lights')
    expect(
        await page.evaluate(() => (window as { __queuedPlaylist?: string }).__queuedPlaylist),
    ).toBe('p.road')
})

test('answers the streaming services of a profile without a service set up', async ({
    request,
}) => {
    const headers = await adminHeaders(request)

    const services = await request.get('/api/v1/me/streaming-services', {
        headers,
    })
    expect(services.status()).toBe(200)
    const body = await services.json()
    test.skip(body.spotify.status !== 'NotConfigured', 'The admin of the instance set up Spotify.')
    expect(body.spotify.status).toBe('NotConfigured')

    const authorization = await request.get(
        '/api/v1/me/spotify/authorization?redirectUri=https%3A%2F%2Fmusic.example%2Fcallback',
        { headers },
    )
    expect(authorization.status()).toBe(409)
    expect((await authorization.json()).code).toBe('streaming.not_configured')

    const player = await request.get('/api/v1/me/spotify/player', { headers })
    expect(player.status()).toBe(409)
})
