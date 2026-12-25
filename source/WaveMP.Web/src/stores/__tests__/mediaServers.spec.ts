import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import type { MediaServer } from '@/api/generated/schema'

const api = vi.hoisted(() => ({
    listMediaServers: vi.fn(),
    connectMediaServer: vi.fn(),
    testMediaServer: vi.fn(),
    disconnectMediaServer: vi.fn(),
    importMediaServerStatistics: vi.fn(),
}))

vi.mock('@/mediaServers/api', () => api)

const { useMediaServersStore } = await import('../mediaServers')

function server(kind: MediaServer['kind'], status: MediaServer['status']): MediaServer {
    return { kind, status, offersRatings: kind === 'Plex', offersPlayCounts: true }
}

describe('mediaServers store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('loads the servers and follows connect, test and disconnect', async () => {
        const store = useMediaServersStore()
        api.listMediaServers.mockResolvedValueOnce({
            servers: [server('Plex', 'NotConnected'), server('Jellyfin', 'NotConnected')],
        })
        api.connectMediaServer.mockResolvedValue({
            ...server('Plex', 'Connected'),
            serverName: 'Living Room',
        })
        api.testMediaServer.mockResolvedValue(server('Plex', 'AuthorizationFailed'))
        api.listMediaServers.mockResolvedValueOnce({
            servers: [server('Plex', 'NotConnected'), server('Jellyfin', 'NotConnected')],
        })

        await store.load()
        expect(store.status).toBe('ready')
        await store.connect('Plex', { address: 'plex:32400', secret: 'token' })
        expect(api.connectMediaServer).toHaveBeenCalledWith('Plex', {
            address: 'plex:32400',
            secret: 'token',
        })
        expect(store.serverOf('Plex')?.serverName).toBe('Living Room')
        expect(store.serverOf('Jellyfin')?.status).toBe('NotConnected')
        expect((await store.test('Plex'))?.status).toBe('AuthorizationFailed')
        expect(store.serverOf('Plex')?.status).toBe('AuthorizationFailed')
        await store.disconnect('Plex')

        expect(api.disconnectMediaServer).toHaveBeenCalledExactlyOnceWith('Plex')
        expect(store.serverOf('Plex')?.status).toBe('NotConnected')
    })

    it('marks a failed load and keeps changes from failing silently', async () => {
        const store = useMediaServersStore()
        api.listMediaServers.mockRejectedValue(new Error('offline'))
        api.connectMediaServer.mockRejectedValue(new Error('rejected'))

        await store.load()

        expect(store.status).toBe('error')
        await expect(store.connect('Emby', { address: 'x', secret: 'y' })).rejects.toThrow()
    })
})
