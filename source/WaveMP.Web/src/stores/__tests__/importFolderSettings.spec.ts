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
            'GET /api/v1/settings/import-folder': () => api.get(),
            'PATCH /api/v1/settings/import-folder': ({ body }) => api.patch(body),
        }),
    }
})

const { useImportFolderSettingsStore } = await import('../importFolderSettings')

const settings = { enabled: true, pollingIntervalSeconds: 60, duplicateHandling: 'Review' }

describe('import folder settings store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.get.mockReset()
        api.patch.mockReset()
    })

    it('loads the settings', async () => {
        api.get.mockResolvedValue(settings)
        const store = useImportFolderSettingsStore()

        await store.load()

        expect(store.status).toBe('ready')
        expect(store.settings).toEqual(settings)
    })

    it('reports errors while loading', async () => {
        api.get.mockRejectedValue(new Error('offline'))
        const store = useImportFolderSettingsStore()

        await store.load()

        expect(store.status).toBe('error')
    })

    it('keeps the saved settings and passes errors on', async () => {
        api.patch.mockResolvedValueOnce({ ...settings, duplicateHandling: 'Skip' })
        api.patch.mockRejectedValueOnce(new Error('offline'))
        const store = useImportFolderSettingsStore()

        await store.update({ duplicateHandling: 'Skip' })

        expect(api.patch).toHaveBeenCalledWith({ duplicateHandling: 'Skip' })
        expect(store.settings?.duplicateHandling).toBe('Skip')
        await expect(store.update({ enabled: false })).rejects.toThrow('offline')
        expect(store.settings?.enabled).toBe(true)
    })
})
