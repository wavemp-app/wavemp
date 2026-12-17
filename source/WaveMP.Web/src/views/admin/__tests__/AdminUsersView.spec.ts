import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import { useSessionStore } from '@/stores/session'
import { useUsersStore } from '@/stores/users'

const avatarApi = vi.hoisted(() => ({
    listAvatarPresets: vi.fn(),
    chooseAvatarPreset: vi.fn(),
    uploadAvatar: vi.fn(),
    removeAvatar: vi.fn(),
    fetchAvatar: vi.fn(),
    fetchAvatarPreset: vi.fn(),
}))

vi.mock('@/profiles/avatarApi', () => avatarApi)

const { default: AdminUsersView } = await import('../AdminUsersView.vue')

const admin = {
    id: 'admin',
    name: 'Admin',
    initials: 'A',
    color: '#1f6fd6',
    role: 'Admin' as const,
    isBuiltIn: true,
    hasPin: false,
    canImportFiles: false,
    createdAt: new Date(Date.UTC(2026, 10, 1)).toISOString(),
}
const anna = {
    id: 'anna',
    name: 'Anna',
    initials: 'A',
    color: '#2e7d32',
    role: 'User' as const,
    isBuiltIn: false,
    hasPin: false,
    canImportFiles: false,
    createdAt: new Date(Date.UTC(2026, 10, 2)).toISOString(),
}

async function mountView(profileId = 'admin') {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/admin/users')
    const session = useSessionStore()
    session.$patch({
        token: 'token',
        sessionId: 'session',
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        profile: { ...admin, id: profileId, role: 'Admin' },
        language: 'en',
    })
    const users = useUsersStore()
    const load = vi.spyOn(users, 'load').mockImplementation(async () => {
        users.users = [anna, admin]
        users.status = 'ready'
    })
    const wrapper = mount(AdminUsersView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, router, users, session, load }
}

describe('AdminUsersView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        avatarApi.listAvatarPresets.mockReset().mockResolvedValue(['bubble', 'leaf'])
        avatarApi.chooseAvatarPreset.mockReset().mockResolvedValue({})
        avatarApi.removeAvatar.mockReset().mockResolvedValue(undefined)
        avatarApi.fetchAvatar.mockReset().mockResolvedValue(undefined)
        avatarApi.fetchAvatarPreset.mockReset().mockResolvedValue(undefined)
    })

    it('lists the profiles with role, built-in state and actions', async () => {
        const { wrapper } = await mountView()

        expect(wrapper.get('[data-part="admin-nav-item"][aria-current="page"]').text()).toBe(
            'Profiles',
        )

        expect(wrapper.get('[data-part="view"]').attributes('data-view')).toBe('admin-users')
        const items = wrapper.findAll('[data-part="user-item"]')
        expect(items.map((item) => item.get('[data-part="user-name"]').text())).toEqual([
            'Anna',
            'Admin',
        ])
        expect(items[1]?.attributes('data-state')).toBe('built-in')
        expect(items[1]?.findAll('[data-part="badge"]').map((badge) => badge.text())).toEqual([
            'Admin',
            'Built-in',
        ])
        expect(items[0]?.get('[data-part="user-meta"]').text()).toContain('Created')
        const deleteAdmin = items[1]?.find('[data-part="user-actions"] [data-item="delete"]')
        expect(deleteAdmin?.attributes('disabled')).toBeDefined()
        expect(deleteAdmin?.attributes('title')).toBe(
            'The built-in admin profile cannot be deleted.',
        )
        wrapper.unmount()
    })

    it('deletes a profile after the confirmation and reloads the list', async () => {
        const { wrapper, users, load } = await mountView()
        const remove = vi.spyOn(users, 'remove').mockResolvedValue()

        await wrapper.findAll('[data-part="user-item"]')[0]?.findAll('button')[2]?.trigger('click')
        await flushPromises()
        expect(document.body.textContent).toContain(
            'Delete the profile Anna? This cannot be undone.',
        )
        const confirm = wrapper
            .findAll('[data-part="dialog-footer"] button')
            .find((button) => button.text() === 'Delete')
        await confirm?.trigger('click')
        await flushPromises()

        expect(remove).toHaveBeenCalledWith('anna')
        expect(load).toHaveBeenCalledTimes(2)
        wrapper.unmount()
    })

    it('reports a failed deletion', async () => {
        const { wrapper, users } = await mountView()
        vi.spyOn(users, 'remove').mockRejectedValue(new TypeError('Failed to fetch'))

        await wrapper.findAll('[data-part="user-item"]')[0]?.findAll('button')[2]?.trigger('click')
        const confirm = wrapper
            .findAll('[data-part="dialog-footer"] button')
            .find((button) => button.text() === 'Delete')
        await confirm?.trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="alert"]').text()).toBe('The profile could not be deleted.')
        wrapper.unmount()
    })

    it('leads to the profile selection after deleting the own profile', async () => {
        const { wrapper, users, session, router } = await mountView('anna')
        vi.spyOn(users, 'remove').mockResolvedValue()

        await wrapper.findAll('[data-part="user-item"]')[0]?.findAll('button')[2]?.trigger('click')
        const confirm = wrapper
            .findAll('[data-part="dialog-footer"] button')
            .find((button) => button.text() === 'Delete')
        await confirm?.trigger('click')
        await flushPromises()

        expect(router.currentRoute.value.name).toBe('profiles')
        expect(session.isAuthenticated).toBe(false)
        wrapper.unmount()
    })

    it('removes the PIN of a profile after the confirmation', async () => {
        const { wrapper, users, load } = await mountView()
        users.users = [{ ...anna, hasPin: true }, admin]
        load.mockImplementation(async () => {
            users.users = [{ ...anna, hasPin: true }, admin]
            users.status = 'ready'
        })
        await flushPromises()
        const resetPin = vi.spyOn(users, 'resetPin').mockResolvedValue()
        const items = wrapper.findAll('[data-part="user-item"]')
        expect(items[0]?.findAll('[data-part="badge"]').map((badge) => badge.text())).toEqual([
            'User',
            'PIN',
        ])
        expect(items[1]?.find('[data-item="reset-pin"]').exists()).toBe(false)

        const button = items[0]?.get('[data-item="reset-pin"]')
        expect(button?.attributes('title')).toBe('Remove the PIN of Anna')
        await button?.trigger('click')
        await flushPromises()
        expect(document.body.textContent).toContain(
            'Remove the PIN of Anna? Anyone can then select',
        )
        await wrapper.get('[data-item="confirm-reset-pin"]').trigger('click')
        await flushPromises()

        expect(resetPin).toHaveBeenCalledWith('anna')
        expect(wrapper.get('[data-part="alert"]').text()).toBe('The PIN of Anna was removed.')
        expect(load).toHaveBeenCalledTimes(2)
        wrapper.unmount()
    })

    it('reports a PIN that ADMIN_PIN sets', async () => {
        const { wrapper, users, load } = await mountView()
        load.mockImplementation(async () => {
            users.users = [anna, { ...admin, hasPin: true }]
            users.status = 'ready'
        })
        await users.load()
        await flushPromises()
        vi.spyOn(users, 'resetPin').mockRejectedValue({
            code: 'pin.managed_by_environment',
            status: 409,
        })

        await wrapper
            .findAll('[data-part="user-item"]')[1]
            ?.get('[data-item="reset-pin"]')
            .trigger('click')
        await flushPromises()
        await wrapper.get('[data-item="confirm-reset-pin"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="alert"]').text()).toContain('(ADMIN_PIN)')
        wrapper.unmount()
    })

    it('changes the avatar of another profile', async () => {
        const { wrapper, load } = await mountView()

        const button = wrapper.findAll('[data-part="user-item"]')[0]?.get('[data-item="avatar"]')
        expect(button?.attributes('title')).toBe('Change the picture of Anna')
        await button?.trigger('click')
        await flushPromises()
        await wrapper.get('[data-part="avatar-preset"][data-item="leaf"]').trigger('click')
        await wrapper.get('[data-item="save-avatar"]').trigger('click')
        await flushPromises()

        expect(avatarApi.chooseAvatarPreset).toHaveBeenCalledWith(
            { kind: 'user', id: 'anna' },
            'leaf',
        )
        expect(load).toHaveBeenCalledTimes(2)
        wrapper.unmount()
    })
})
