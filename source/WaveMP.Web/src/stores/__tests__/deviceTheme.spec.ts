import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { Device, DeviceTheme, SetDeviceTheme } from '@/api/generated/schema'
import { getDeviceTheme, setDeviceTheme } from '@/devices/api'
import { loadDeviceThemeState, saveDeviceThemeState } from '@/themes/deviceTheme'
import { devicesDependencies, useDevicesStore } from '../devices'
import { useDeviceThemeStore } from '../deviceTheme'
import { useSessionStore } from '../session'

vi.mock('@/devices/api', () => ({
    createHubTicket: vi.fn(),
    getHandoverState: vi.fn(),
    listDevices: vi.fn(),
    renameDevice: vi.fn(),
    forgetDevice: vi.fn(),
    getDeviceTheme: vi.fn(),
    setDeviceTheme: vi.fn(),
}))

const profileAnswer: DeviceTheme = {
    scope: 'Profile',
    theme: { id: 'daylight', appearance: 'Light' },
}

function own(id: string, appearance: 'System' | 'Light' | 'Dark'): DeviceTheme {
    return { scope: 'Device', theme: { id, appearance } }
}

/** Answers PUT like the server: the theme the device shows now. */
function answer(body: SetDeviceTheme): DeviceTheme {
    return body.scope === 'Device' ? own(body.id ?? '', body.appearance ?? 'System') : profileAnswer
}

function device(id: string, ownTheme: Device['ownTheme']): Device {
    return {
        id,
        name: id,
        reportedName: id,
        customName: null,
        type: 'Desktop',
        online: true,
        remoteControl: false,
        active: false,
        lastActiveAt: '2026-12-15T08:00:00Z',
        ownTheme,
    }
}

function signIn(profileId = 'anna') {
    const session = useSessionStore()
    session.$patch({
        token: `token-${profileId}`,
        sessionId: 'session',
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        profile: {
            id: profileId,
            name: profileId,
            initials: 'A',
            color: '#2e7d32',
            role: 'User',
            isBuiltIn: false,
            hasPin: false,
            avatarVersion: null,
            avatarPresetId: null,
        },
        theme: { id: 'daylight', appearance: 'light' },
    })
    return session
}

const original = { ...devicesDependencies }

describe('device theme store', () => {
    beforeEach(() => {
        localStorage.clear()
        setActivePinia(createPinia())
        devicesDependencies.deviceId = () => 'me'
        vi.mocked(getDeviceTheme).mockReset().mockResolvedValue(profileAnswer)
        vi.mocked(setDeviceTheme)
            .mockReset()
            .mockImplementation((_, body) => Promise.resolve(answer(body)))
    })

    afterEach(() => {
        Object.assign(devicesDependencies, original)
    })

    it('shows the theme of the profile on a device without a theme of its own', async () => {
        signIn()
        const store = useDeviceThemeStore()
        await flushPromises()

        expect(getDeviceTheme).toHaveBeenCalledWith('me')
        expect(store.scope).toBe('profile')
        expect(store.shown).toEqual({ id: 'daylight', appearance: 'light' })
    })

    it('shows the own theme of this device from the server and remembers it', async () => {
        vi.mocked(getDeviceTheme).mockResolvedValue(own('petal', 'Dark'))
        signIn()
        const store = useDeviceThemeStore()
        await flushPromises()

        expect(store.scope).toBe('device')
        expect(store.shown).toEqual({ id: 'petal', appearance: 'dark' })
        expect(loadDeviceThemeState('anna')).toEqual({ own: { id: 'petal', appearance: 'dark' } })
    })

    it('shows the remembered own theme until the server answers and while offline', async () => {
        saveDeviceThemeState('anna', { own: { id: 'pinstripe', appearance: 'system' } })
        vi.mocked(getDeviceTheme).mockRejectedValue(new Error('offline'))
        signIn()
        const store = useDeviceThemeStore()

        expect(store.shown.id).toBe('pinstripe')
        await flushPromises()
        expect(store.shown.id).toBe('pinstripe')
    })

    it('starts the own theme of this device as a copy of the theme of the profile', async () => {
        signIn()
        const store = useDeviceThemeStore()
        await flushPromises()

        await store.setScope('device')

        expect(setDeviceTheme).toHaveBeenCalledWith('me', {
            scope: 'Device',
            id: 'daylight',
            appearance: 'Light',
        })
        expect(store.scope).toBe('device')
        expect(store.shown).toEqual({ id: 'daylight', appearance: 'light' })
    })

    it('changes only the theme of this device while it has its own', async () => {
        const session = signIn()
        const store = useDeviceThemeStore()
        await flushPromises()
        await store.setScope('device')

        await store.update({ id: 'petal' })
        await store.update({ appearance: 'dark' })

        expect(vi.mocked(setDeviceTheme).mock.calls.at(-1)).toEqual([
            'me',
            { scope: 'Device', id: 'petal', appearance: 'Dark' },
        ])
        expect(store.shown).toEqual({ id: 'petal', appearance: 'dark' })
        expect(session.theme).toEqual({ id: 'daylight', appearance: 'light' })
    })

    it('shows the theme of the profile again after a reset, also its later changes', async () => {
        vi.mocked(getDeviceTheme).mockResolvedValue(own('petal', 'Dark'))
        const session = signIn()
        const store = useDeviceThemeStore()
        await flushPromises()

        await store.setScope('profile')
        session.theme = { id: 'clear-glass', appearance: 'dark' }

        expect(setDeviceTheme).toHaveBeenCalledWith('me', { scope: 'Profile' })
        expect(store.scope).toBe('profile')
        expect(store.shown).toEqual({ id: 'clear-glass', appearance: 'dark' })
        expect(loadDeviceThemeState('anna')).toEqual({ own: null })
    })

    it('shows the saved theme again when saving fails', async () => {
        signIn()
        const store = useDeviceThemeStore()
        await flushPromises()
        vi.mocked(setDeviceTheme).mockRejectedValue(new Error('offline'))

        await expect(store.setScope('device')).rejects.toThrow('offline')

        expect(store.scope).toBe('profile')
    })

    it('follows a reset of this device on another device', async () => {
        vi.mocked(getDeviceTheme).mockResolvedValue(own('petal', 'Dark'))
        signIn()
        const store = useDeviceThemeStore()
        const devices = useDevicesStore()
        await flushPromises()

        devices.devices = [
            device('other', { id: 'accent', appearance: 'Light' }),
            device('me', null),
        ]
        await flushPromises()

        expect(store.scope).toBe('profile')
        expect(store.shown.id).toBe('daylight')
    })

    it('keeps a change of this device that is still being saved', async () => {
        signIn()
        const store = useDeviceThemeStore()
        const devices = useDevicesStore()
        await flushPromises()
        let finish: (value: DeviceTheme) => void = () => {}
        vi.mocked(setDeviceTheme).mockReturnValue(
            new Promise((resolve) => {
                finish = resolve
            }),
        )

        const saving = store.setScope('device')
        devices.devices = [device('me', null)]
        await flushPromises()

        expect(store.scope).toBe('device')
        finish(own('daylight', 'Light'))
        await saving
        expect(store.scope).toBe('device')
    })

    it('takes the theme of the next profile', async () => {
        saveDeviceThemeState('ben', { own: { id: 'accent', appearance: 'dark' } })
        vi.mocked(getDeviceTheme).mockResolvedValue(own('petal', 'Dark'))
        signIn('anna')
        const store = useDeviceThemeStore()
        await flushPromises()
        vi.mocked(getDeviceTheme).mockReturnValue(new Promise(() => {}))

        signIn('ben')
        await flushPromises()

        expect(store.shown).toEqual({ id: 'accent', appearance: 'dark' })
    })
})
