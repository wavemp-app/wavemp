import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { ApiKey } from '@/api/generated/schema'
import { ApiError } from '@/api/problems'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    list: vi.fn(),
    permissions: vi.fn(),
    create: vi.fn(),
    revoke: vi.fn(),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'GET /api/v1/me/api-keys': ({ params }) => api.list(params?.query),
            'GET /api/v1/me/api-keys/permissions': () => api.permissions(),
            'POST /api/v1/me/api-keys': ({ body }) => api.create(body),
            'DELETE /api/v1/me/api-keys/{id}': ({ params }) => api.revoke(params?.path?.id),
        }),
    }
})

const { default: ApiKeys } = await import('../ApiKeys.vue')

function key(id: string, overrides: Partial<ApiKey> = {}): ApiKey {
    return {
        id,
        profile: { id: 'anna', name: 'Anna' },
        name: `Key ${id}`,
        prefix: `wmp_${id}`,
        permissions: ['ReadLibrary'],
        createdAt: '2026-12-20T08:00:00Z',
        lastUsedAt: null,
        ...overrides,
    }
}

function page(items: ApiKey[]) {
    return { items, offset: 0, limit: 100, total: items.length }
}

async function mountKeys() {
    const wrapper = mount(ApiKeys, {
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountKeys>>

function rows(wrapper: Wrapper) {
    return wrapper.findAll('[data-part="api-key-item"]')
}

async function openCreate(wrapper: Wrapper) {
    await wrapper.get('button[data-item="create-api-key"]').trigger('click')
    return wrapper.get('dialog[data-item="create-api-key"]')
}

describe('ApiKeys', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.permissions.mockResolvedValue({
            permissions: ['ReadLibrary', 'ControlPlayback', 'ManageCollection'],
        })
    })

    it('lists the keys with what they allow and when they were used', async () => {
        api.list.mockResolvedValue(
            page([
                key('a', {
                    name: 'n8n',
                    permissions: ['ReadLibrary', 'ControlPlayback'],
                    lastUsedAt: '2026-12-23T10:00:00Z',
                }),
                key('b', { name: 'Home Assistant' }),
            ]),
        )
        const wrapper = await mountKeys()

        expect(rows(wrapper)).toHaveLength(2)
        const first = rows(wrapper)[0]!
        expect(first.get('[data-part="api-key-name"]').text()).toBe('n8n')
        expect(first.get('[data-field="api-key-prefix"]').text()).toBe('Starts with wmp_a')
        expect(first.findAll('[data-part="badge"]').map((badge) => badge.text())).toEqual([
            'Read the library',
            'Control playback',
        ])
        expect(
            first.findAll('[data-part="badge"]').map((badge) => badge.attributes('data-state')),
        ).toEqual(['read-library', 'control-playback'])
        expect(first.get('[data-field="api-key-last-used"]').text()).toMatch(/^Last used /)
        expect(rows(wrapper)[1]!.get('[data-field="api-key-last-used"]').text()).toBe('Never used')
        expect(first.find('[data-field="api-key-profile"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('says when the profile has no keys', async () => {
        api.list.mockResolvedValue(page([]))
        const wrapper = await mountKeys()

        expect(wrapper.get('[data-part="empty-state"]').text()).toBe(
            'This profile has no API keys yet.',
        )
        wrapper.unmount()
    })

    it('offers only the permissions the server names', async () => {
        api.list.mockResolvedValue(page([]))
        const wrapper = await mountKeys()
        const dialog = await openCreate(wrapper)

        const fields = dialog
            .findAll('[data-part="api-key-permissions"] [data-part="field"]')
            .map((field) => field.attributes('data-field'))
        expect(fields).toEqual([
            'api-key-permission-read-library',
            'api-key-permission-control-playback',
            'api-key-permission-manage-collection',
        ])
        const read = dialog.get('[data-field="api-key-permission-read-library"] input')
        expect((read.element as HTMLInputElement).checked).toBe(true)
        wrapper.unmount()
    })

    it('creates a key and shows it once', async () => {
        api.list.mockResolvedValueOnce(page([]))
        api.create.mockResolvedValue({ key: 'wmp_secret', apiKey: key('new', { name: 'n8n' }) })
        api.list.mockResolvedValueOnce(page([key('new', { name: 'n8n' })]))
        const wrapper = await mountKeys()
        const dialog = await openCreate(wrapper)

        await dialog.get('[data-field="api-key-name"] input').setValue('  n8n ')
        await dialog.get('[data-field="api-key-permission-control-playback"] input').setValue(true)
        await dialog.get('form').trigger('submit')
        await flushPromises()

        expect(api.create).toHaveBeenCalledWith({
            name: 'n8n',
            permissions: ['ReadLibrary', 'ControlPlayback'],
        })
        expect(wrapper.get('[data-field="api-key-secret"] [data-part="stat-value"]').text()).toBe(
            'wmp_secret',
        )
        expect(wrapper.get('[data-item="api-key-once"]').text()).toContain('only shown this once')
        expect(rows(wrapper)).toHaveLength(1)
        wrapper.unmount()
    })

    it('hides the new key for good', async () => {
        api.list.mockResolvedValueOnce(page([]))
        api.create.mockResolvedValue({ key: 'wmp_secret', apiKey: key('new', { name: 'n8n' }) })
        api.list.mockResolvedValueOnce(page([key('new', { name: 'n8n' })]))
        const wrapper = await mountKeys()
        const dialog = await openCreate(wrapper)
        await dialog.get('[data-field="api-key-name"] input').setValue('n8n')
        await dialog.get('form').trigger('submit')
        await flushPromises()

        await wrapper.get('button[data-item="hide-api-key"]').trigger('click')

        expect(wrapper.find('[data-field="api-key-secret"]').exists()).toBe(false)
        expect(wrapper.find('button[data-item="copy-api-key"]').exists()).toBe(false)
        expect(wrapper.find('button[data-item="hide-api-key"]').exists()).toBe(false)
        expect(wrapper.html()).not.toContain('wmp_secret')
        expect(rows(wrapper)).toHaveLength(1)
        wrapper.unmount()
    })

    it('shows the errors of the server at their fields', async () => {
        api.list.mockResolvedValue(page([]))
        api.create.mockRejectedValue(
            new ApiError(400, new Headers(), {
                code: 'request.invalid',
                errors: [
                    { field: 'name', code: 'required' },
                    { field: 'permissions', code: 'min_items', min: 1 },
                ],
            }),
        )
        const wrapper = await mountKeys()
        const dialog = await openCreate(wrapper)

        await dialog.get('[data-field="api-key-permission-read-library"] input').setValue(false)
        await dialog.get('form').trigger('submit')
        await flushPromises()

        expect(dialog.get('[data-field="api-key-name"]').attributes('data-state')).toBe('invalid')
        expect(dialog.get('[data-part="api-key-permissions"]').attributes('data-state')).toBe(
            'invalid',
        )
        expect(
            dialog.get('[data-part="api-key-permissions"] [data-part="field-error"]').text(),
        ).toBe('Choose at least one permission.')
        expect(dialog.get('[data-part="alert"]').text()).toBe('Please check the marked fields.')
        wrapper.unmount()
    })

    it('explains when the profile has too many keys', async () => {
        api.list.mockResolvedValue(page([]))
        api.create.mockRejectedValue(
            new ApiError(409, new Headers(), { code: 'apikey.limit_reached' }),
        )
        const wrapper = await mountKeys()
        const dialog = await openCreate(wrapper)

        await dialog.get('[data-field="api-key-name"] input').setValue('n8n')
        await dialog.get('form').trigger('submit')
        await flushPromises()

        expect(dialog.get('[data-part="alert"]').text()).toContain('as many API keys as allowed')
        wrapper.unmount()
    })

    it('revokes a key after asking', async () => {
        api.list.mockResolvedValueOnce(page([key('a', { name: 'n8n' })]))
        api.revoke.mockResolvedValue(undefined)
        api.list.mockResolvedValueOnce(page([]))
        const wrapper = await mountKeys()

        await rows(wrapper)[0]!.get('[data-item="revoke-api-key"]').trigger('click')
        const dialog = wrapper.get('dialog[data-item="revoke-api-key"]')
        expect(dialog.text()).toContain('Tools that use the key "n8n" can no longer reach WaveMP.')
        await dialog.get('[data-item="confirm-revoke-api-key"]').trigger('click')
        await flushPromises()

        expect(api.revoke).toHaveBeenCalledWith('a')
        expect(rows(wrapper)).toHaveLength(0)
        expect(wrapper.get('[data-part="alert"]').text()).toContain('"n8n" was revoked')
        wrapper.unmount()
    })

    it('offers to load again when the keys cannot be loaded', async () => {
        api.list.mockRejectedValueOnce(new Error('offline'))
        api.list.mockResolvedValueOnce(page([key('a')]))
        const wrapper = await mountKeys()

        expect(wrapper.get('[data-part="alert"]').text()).toBe('The API keys could not be loaded.')
        await wrapper.get('[data-item="retry"]').trigger('click')
        await flushPromises()
        expect(rows(wrapper)).toHaveLength(1)
        wrapper.unmount()
    })
})
