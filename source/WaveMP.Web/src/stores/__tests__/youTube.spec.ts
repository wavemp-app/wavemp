import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

const api = vi.hoisted(() => ({
    getYouTubeConnection: vi.fn(),
    connectYouTube: vi.fn(),
    disconnectYouTube: vi.fn(),
    testYouTube: vi.fn(),
}))

vi.mock('@/youtube/api', () => api)

const { useYouTubeStore } = await import('../youTube')

describe('youTube store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('loads the connection and follows connect, test and disconnect', async () => {
        const store = useYouTubeStore()
        api.getYouTubeConnection.mockResolvedValueOnce({ status: 'NotConnected' })
        api.connectYouTube.mockResolvedValue({ status: 'Connected', accountName: 'Anna' })
        api.testYouTube.mockResolvedValue({ status: 'AuthorizationFailed', accountName: 'Anna' })
        api.getYouTubeConnection.mockResolvedValueOnce({ status: 'NotConnected' })

        await store.load()
        expect(store.state).toBe('not-connected')
        await store.connect('code', 'state')
        expect(api.connectYouTube).toHaveBeenCalledWith('code', 'state')
        expect(store.state).toBe('connected')
        await store.test()
        expect(store.state).toBe('authorization-failed')
        await store.disconnect()

        expect(api.disconnectYouTube).toHaveBeenCalledOnce()
        expect(store.state).toBe('not-connected')
        expect(store.status).toBe('ready')
    })

    it('keeps an error of the server apart from a missing setup', async () => {
        const store = useYouTubeStore()
        api.getYouTubeConnection.mockRejectedValue(new Error('offline'))

        await store.load()

        expect(store.status).toBe('error')
        expect(store.state).toBe('not-configured')
    })
})
