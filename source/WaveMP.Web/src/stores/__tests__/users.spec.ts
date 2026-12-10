import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'

const api = vi.hoisted(() => ({
    list: vi.fn(),
    create: vi.fn(),
    update: vi.fn(),
    remove: vi.fn(),
    resetPin: vi.fn(),
    byId: vi.fn(),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'GET /api/v1/users': (options) => api.list(options),
            'POST /api/v1/users': ({ body }) => api.create(body),
            'PATCH /api/v1/users/{id}': ({ params, body }) => {
                api.byId(params?.path?.id)
                return api.update(body)
            },
            'DELETE /api/v1/users/{id}': ({ params }) => {
                api.byId(params?.path?.id)
                return api.remove()
            },
            'DELETE /api/v1/users/{id}/pin': ({ params }) => {
                api.byId(params?.path?.id)
                return api.resetPin()
            },
        }),
    }
})

const { useUsersStore } = await import('../users')

describe('users store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('loads all users sorted by name', async () => {
        api.list.mockResolvedValue({ items: [{ id: 'a' }, { id: 'b' }], total: 2 })
        const store = useUsersStore()

        await store.load()

        expect(store.status).toBe('ready')
        expect(store.users).toEqual([{ id: 'a' }, { id: 'b' }])
        expect(api.list).toHaveBeenCalledWith({
            params: { query: { offset: 0, limit: 100, sort: 'Name' } },
        })
    })

    it('reports errors while loading', async () => {
        api.list.mockRejectedValue({ status: 403, code: 'auth.forbidden' })
        const store = useUsersStore()

        await store.load()

        expect(store.status).toBe('error')
    })

    it('creates, updates and deletes users', async () => {
        api.create.mockResolvedValue({ id: 'new' })
        api.update.mockResolvedValue({ id: 'a', name: 'Renamed' })
        const store = useUsersStore()

        expect(await store.create({ name: 'New' })).toEqual({ id: 'new' })
        expect(await store.update('a', { name: 'Renamed' })).toEqual({ id: 'a', name: 'Renamed' })
        await store.remove('a')

        expect(api.create).toHaveBeenCalledWith({ name: 'New' })
        expect(api.update).toHaveBeenCalledWith({ name: 'Renamed' })
        expect(api.remove).toHaveBeenCalledOnce()
        expect(api.byId.mock.calls).toEqual([['a'], ['a']])
    })

    it('resets the PIN of a profile', async () => {
        api.resetPin.mockResolvedValue(undefined)
        const store = useUsersStore()

        await store.resetPin('b')

        expect(api.byId).toHaveBeenCalledWith('b')
        expect(api.resetPin).toHaveBeenCalledOnce()
    })

    it('passes errors of changes on', async () => {
        api.create.mockRejectedValue({ code: 'user.name_taken', status: 409 })
        const store = useUsersStore()

        await expect(store.create({ name: 'Taken' })).rejects.toMatchObject({
            code: 'user.name_taken',
        })
    })
})
