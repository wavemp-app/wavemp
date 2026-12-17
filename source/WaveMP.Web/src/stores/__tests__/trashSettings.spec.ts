import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

const api = vi.hoisted(() => ({
    get: vi.fn(),
    patch: vi.fn(),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'GET /api/v1/settings/trash': () => api.get(),
            'PATCH /api/v1/settings/trash': ({ body }) => api.patch(body),
        }),
    }
})

const { useTrashSettingsStore } = await import('../trashSettings')

describe('trash settings store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.get.mockReset()
        api.patch.mockReset()
    })

    it('loads the settings', async () => {
        api.get.mockResolvedValue({ retentionDays: 30 })
        const store = useTrashSettingsStore()

        await store.load()

        expect(store.status).toBe('ready')
        expect(store.settings).toEqual({ retentionDays: 30 })
    })

    it('reports errors while loading', async () => {
        api.get.mockRejectedValue(new Error('offline'))
        const store = useTrashSettingsStore()

        await store.load()

        expect(store.status).toBe('error')
    })

    it('keeps the saved settings and passes errors on', async () => {
        api.patch.mockResolvedValueOnce({ retentionDays: 14 })
        api.patch.mockRejectedValueOnce(new Error('offline'))
        const store = useTrashSettingsStore()

        await store.update({ retentionDays: 14 })

        expect(api.patch).toHaveBeenCalledWith({ retentionDays: 14 })
        expect(store.settings).toEqual({ retentionDays: 14 })
        await expect(store.update({ retentionDays: 3 })).rejects.toThrow('offline')
        expect(store.settings).toEqual({ retentionDays: 14 })
    })
})
