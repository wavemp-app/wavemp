import { describe, expect, it, vi } from 'vitest'

const client = vi.hoisted(() => ({
    tracks: vi.fn().mockResolvedValue({ items: [], total: 0 }),
    albums: vi.fn().mockResolvedValue({ items: [], total: 0 }),
    artists: vi.fn().mockResolvedValue({ items: [], total: 0 }),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'GET /api/v1/tracks/groups': (options) => client.tracks(options),
            'GET /api/v1/albums/groups': (options) => client.albums(options),
            'GET /api/v1/artists/groups': (options) => client.artists(options),
        }),
    }
})
import { listAlbumGroups, listArtistGroups, listTrackGroups } from '../api'

describe('group requests', () => {
    it('ask the group endpoints with the query of their list', async () => {
        await listTrackGroups({ offset: 0, limit: 1000, sort: 'Album', myMusic: true })
        await listAlbumGroups({ offset: 1000, limit: 1000, sort: 'Year', direction: 'Desc' })
        await listArtistGroups({ offset: 0, limit: 1000, q: 'a' })

        expect(client.tracks).toHaveBeenCalledWith({
            params: { query: { offset: 0, limit: 1000, sort: 'Album', myMusic: true } },
        })
        expect(client.albums).toHaveBeenCalledWith({
            params: { query: { offset: 1000, limit: 1000, sort: 'Year', direction: 'Desc' } },
        })
        expect(client.artists).toHaveBeenCalledWith({
            params: { query: { offset: 0, limit: 1000, q: 'a' } },
        })
    })
})
