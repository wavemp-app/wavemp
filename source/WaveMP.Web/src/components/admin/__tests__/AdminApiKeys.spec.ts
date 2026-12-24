import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { ApiKey } from '@/api/generated/schema'
import { ApiError } from '@/api/problems'
import { createWaveMpI18n } from '@/i18n'
import { useUsersStore } from '@/stores/users'

const api = vi.hoisted(() => ({
    list: vi.fn(),
    revoke: vi.fn(),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'GET /api/v1/api-keys': ({ params }) => api.list(params?.query),
            'DELETE /api/v1/api-keys/{id}': ({ params }) => api.revoke(params?.path?.id),
        }),
    }
})

const { default: AdminApiKeys } = await import('../AdminApiKeys.vue')

function key(id: string, profile: string): ApiKey {
    return {
        id,
        profile: { id: profile.toLowerCase(), name: profile },
        name: `Key ${id}`,
        prefix: `wmp_${id}`,
        permissions: ['ReadLibrary'],
        createdAt: '2026-12-20T08:00:00Z',
        lastUsedAt: null,
    }
}

function page(items: ApiKey[]) {
    return { items, offset: 0, limit: 100, total: items.length }
}

async function mountKeys() {
    const wrapper = mount(AdminApiKeys, {
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('AdminApiKeys', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.list.mockReset()
        api.revoke.mockReset()
    })

    it('lists the keys of all profiles with their profile', async () => {
        api.list.mockResolvedValue(page([key('a', 'Anna'), key('b', 'Ben')]))
        const wrapper = await mountKeys()

        expect(
            wrapper.findAll('[data-field="api-key-profile"]').map((profile) => profile.text()),
        ).toEqual(['Anna', 'Ben'])
        wrapper.unmount()
    })

    it('revokes the key of a profile after asking', async () => {
        api.list.mockResolvedValueOnce(page([key('a', 'Anna')]))
        api.revoke.mockResolvedValue(undefined)
        api.list.mockResolvedValueOnce(page([]))
        const wrapper = await mountKeys()

        await wrapper.get('button[data-item="revoke-api-key"]').trigger('click')
        await wrapper.get('[data-item="confirm-revoke-api-key"]').trigger('click')
        await flushPromises()

        expect(api.revoke).toHaveBeenCalledWith('a')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The API key "Key a" of Anna was revoked.',
        )
        expect(wrapper.get('[data-part="empty-state"]').text()).toBe('No profile has an API key.')
        wrapper.unmount()
    })

    it('says when the key is gone already', async () => {
        api.list.mockResolvedValue(page([key('a', 'Anna')]))
        api.revoke.mockRejectedValue(new ApiError(404, new Headers(), { code: 'apikey.not_found' }))
        const wrapper = await mountKeys()

        await wrapper.get('button[data-item="revoke-api-key"]').trigger('click')
        await wrapper.get('[data-item="confirm-revoke-api-key"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="alert"]').text()).toBe('The API key no longer exists.')
        wrapper.unmount()
    })

    it('loads the keys again when the profiles change', async () => {
        api.list.mockResolvedValueOnce(page([key('a', 'Anna')]))
        api.list.mockResolvedValueOnce(page([]))
        const wrapper = await mountKeys()

        useUsersStore().users = []
        await flushPromises()

        expect(api.list).toHaveBeenCalledTimes(2)
        expect(wrapper.find('[data-part="api-key-item"]').exists()).toBe(false)
        wrapper.unmount()
    })
})
