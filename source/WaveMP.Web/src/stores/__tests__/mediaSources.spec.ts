import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    list: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
    byId: vi.fn(),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'GET /api/v1/sources': (options) => api.list(options),
            'POST /api/v1/sources': ({ body }) => api.create(body),
            'PATCH /api/v1/sources/{id}': ({ params, body }) => {
                api.byId(params?.path?.id)
                return api.update(body)
            },
            'DELETE /api/v1/sources/{id}': ({ params }) => {
                api.byId(params?.path?.id)
                return api.remove()
            },
        }),
    }
})

const { useMediaSourcesStore } = await import('../mediaSources')

describe('media sources store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('loads the folders once and tells whether there are several', async () => {
        api.list.mockResolvedValue({
            items: [
                { id: 'a', name: 'Media' },
                { id: 'b', name: 'Videos' },
            ],
            total: 2,
        })
        const store = useMediaSourcesStore()

        await store.ensureLoaded()
        await store.ensureLoaded()

        expect(api.list).toHaveBeenCalledTimes(1)
        expect(store.status).toBe('ready')
        expect(store.hasSeveral).toBe(true)
        expect(store.find('b')?.name).toBe('Videos')
        expect(store.find(null)).toBeUndefined()
    })

    it('reports a failed load and tries again on the next call', async () => {
        api.list.mockRejectedValueOnce(new Error('offline'))
        api.list.mockResolvedValueOnce({ items: [{ id: 'a', name: 'Media' }], total: 1 })
        const store = useMediaSourcesStore()

        await store.ensureLoaded()
        expect(store.status).toBe('error')
        await store.ensureLoaded()

        expect(store.status).toBe('ready')
        expect(store.hasSeveral).toBe(false)
    })

    it('keeps the list sorted by name after adding, changing and removing', async () => {
        const store = useMediaSourcesStore()
        store.sources = [fixture({ id: 'm', name: 'Media' })]
        api.create.mockResolvedValue({ id: 'c', name: 'clips' })
        api.update.mockResolvedValue({ id: 'm', name: 'Zebra' })

        await store.create({ name: 'clips', path: '/clips' })
        expect(store.sources.map((source) => source.name)).toEqual(['clips', 'Media'])

        await store.update('m', { name: 'Zebra' })
        expect(api.byId).toHaveBeenCalledWith('m')
        expect(store.sources.map((source) => source.name)).toEqual(['clips', 'Zebra'])

        await store.remove('c')
        expect(store.sources.map((source) => source.id)).toEqual(['m'])
    })

    it('keeps the list when a change fails', async () => {
        const store = useMediaSourcesStore()
        store.sources = [fixture({ id: 'm', name: 'Media' })]
        api.remove.mockRejectedValue({ code: 'scan.already_running' })

        await expect(store.remove('m')).rejects.toEqual({ code: 'scan.already_running' })
        expect(store.sources).toHaveLength(1)
    })
})
