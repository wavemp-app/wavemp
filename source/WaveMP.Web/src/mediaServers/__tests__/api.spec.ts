import { beforeEach, describe, expect, it, vi } from 'vitest'

const client = vi.hoisted(() => ({
    GET: vi.fn(),
    PUT: vi.fn(),
    POST: vi.fn(),
    DELETE: vi.fn(),
}))

vi.mock('@/api/client', () => ({ apiClient: client }))

const api = await import('../api')

describe('media server requests', () => {
    beforeEach(() => {
        for (const mock of Object.values(client)) {
            mock.mockReset()
            mock.mockResolvedValue({ data: undefined })
        }
    })

    it('sends no user name for Plex and the user name for the other servers', async () => {
        await api.connectMediaServer('Plex', {
            address: 'plex:32400',
            userName: 'ignored',
            secret: 'token',
        })
        await api.connectMediaServer('Subsonic', {
            address: 'https://music',
            userName: 'anna',
            secret: 'password',
        })

        expect(client.PUT).toHaveBeenNthCalledWith(1, '/api/v1/me/media-servers/{kind}', {
            params: { path: { kind: 'Plex' } },
            body: { address: 'plex:32400', userName: null, secret: 'token' },
        })
        expect(client.PUT).toHaveBeenNthCalledWith(2, '/api/v1/me/media-servers/{kind}', {
            params: { path: { kind: 'Subsonic' } },
            body: { address: 'https://music', userName: 'anna', secret: 'password' },
        })
    })

    it('asks for the statistics of the playlists with the chosen parts', async () => {
        await api.importMediaServerStatistics('Jellyfin', ['a', 'b'], {
            ratings: false,
            playCounts: true,
        })

        expect(client.POST).toHaveBeenCalledExactlyOnceWith(
            '/api/v1/me/media-servers/{kind}/statistics-imports',
            {
                params: { path: { kind: 'Jellyfin' } },
                body: { playlistIds: ['a', 'b'], ratings: false, playCounts: true },
            },
        )
    })
})
