import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { Device } from '@/api/generated/schema'
import DeviceThemes from '../DeviceThemes.vue'
import { getDeviceTheme, listDevices, setDeviceTheme } from '@/devices/api'
import { createWaveMpI18n } from '@/i18n'
import { devicesDependencies } from '@/stores/devices'
import { useSessionStore } from '@/stores/session'
import { fixture } from '@/api/__tests__/fixtures'

vi.mock('@/devices/api', () => ({
    createHubTicket: vi.fn(),
    getHandoverState: vi.fn(),
    listDevices: vi.fn(),
    renameDevice: vi.fn(),
    forgetDevice: vi.fn(),
    getDeviceTheme: vi.fn(),
    setDeviceTheme: vi.fn(),
}))

function device(id: string, name: string, ownTheme: Device['ownTheme']): Device {
    return {
        id,
        name,
        reportedName: name,
        customName: null,
        type: id === 'iphone' ? 'Phone' : 'Desktop',
        online: true,
        remoteControl: false,
        active: false,
        lastActiveAt: '2026-12-15T08:00:00Z',
        ownTheme,
    }
}

const mac = device('mac', 'Safari · macOS', { id: 'pinstripe', appearance: 'System' })
const iphone = device('iphone', 'Safari · iPhone', { id: 'accent', appearance: 'Dark' })

const original = { ...devicesDependencies }
let wrapper: VueWrapper | null = null

async function mountList(devices: Device[]) {
    vi.mocked(listDevices).mockResolvedValue(fixture({ items: devices, total: devices.length }))
    wrapper = mount(DeviceThemes, { global: { plugins: [createWaveMpI18n('en')] } })
    await flushPromises()
    return wrapper
}

describe('DeviceThemes', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        devicesDependencies.deviceId = () => 'iphone'
        useSessionStore().$patch({
            token: 'token',
            sessionId: 'session',
            expiresAt: new Date(Date.now() + 60_000).toISOString(),
            profile: {
                id: 'anna',
                name: 'Anna',
                initials: 'A',
                color: '#2e7d32',
                role: 'User',
                isBuiltIn: false,
                hasPin: false,
                avatarVersion: null,
                avatarPresetId: null,
            },
        })
        vi.mocked(listDevices).mockReset()
        vi.mocked(getDeviceTheme)
            .mockReset()
            .mockResolvedValue({ scope: 'Device', theme: { id: 'accent', appearance: 'Dark' } })
        vi.mocked(setDeviceTheme)
            .mockReset()
            .mockResolvedValue({
                scope: 'Profile',
                theme: { id: 'midnight', appearance: 'System' },
            })
    })

    afterEach(() => {
        wrapper?.unmount()
        wrapper = null
        Object.assign(devicesDependencies, original)
    })

    it('lists the devices with a theme of their own with their theme', async () => {
        const view = await mountList([mac, iphone])

        expect(listDevices).toHaveBeenCalledWith(0, expect.any(Number), true)
        const group = view.get('[data-part="device-themes"]')
        expect(group.attributes('data-state')).toBe('ready')
        expect(group.attributes('aria-labelledby')).toBe(
            view.get('[data-part="device-themes-title"]').attributes('id'),
        )
        const items = view.findAll('[data-part="device-theme-item"]')
        expect(
            items.map((item) => [
                item.get('[data-part="label"]').text(),
                item.get('[data-part="device-meta"]').text(),
                item.attributes('data-state'),
            ]),
        ).toEqual([
            ['Safari · macOS', 'Pinstripe', undefined],
            ['Safari · iPhone', 'This device · Accent, Dark', 'current'],
        ])
        expect(items[0]?.get('[data-item="reset-device-theme"]').text()).toContain(
            'Use the theme of the profile',
        )
    })

    it('shows nothing while no device has a theme of its own', async () => {
        const view = await mountList([])

        expect(view.find('[data-part="device-themes"]').exists()).toBe(false)
    })

    it('lets another device show the theme of the profile again', async () => {
        const view = await mountList([mac, iphone])
        vi.mocked(listDevices).mockResolvedValue(fixture({ items: [iphone], total: 1 }))

        await view.findAll('[data-item="reset-device-theme"]')[0]?.trigger('click')
        await flushPromises()

        expect(setDeviceTheme).toHaveBeenCalledWith('mac', { scope: 'Profile' })
        expect(view.findAll('[data-part="device-theme-item"]')).toHaveLength(1)
        expect(view.get('[data-part="alert"]').text()).toContain(
            'Safari · macOS shows the theme of the profile again.',
        )
    })

    it('lets this device show the theme of the profile again at once', async () => {
        const view = await mountList([iphone])
        vi.mocked(listDevices).mockResolvedValue(fixture({ items: [], total: 0 }))

        await view.get('[data-item="reset-device-theme"]').trigger('click')
        await flushPromises()

        expect(setDeviceTheme).toHaveBeenCalledWith('iphone', { scope: 'Profile' })
        expect(view.find('[data-part="device-theme-item"]').exists()).toBe(false)
    })

    it('names a device that is gone', async () => {
        const view = await mountList([mac])
        vi.mocked(setDeviceTheme).mockRejectedValue({ status: 404, code: 'device.not_found' })

        await view.get('[data-item="reset-device-theme"]').trigger('click')
        await flushPromises()

        expect(view.get('[data-part="alert"]').text()).toBe('This device is no longer known.')
    })

    it('says when the list cannot be loaded', async () => {
        vi.mocked(listDevices).mockRejectedValue(new Error('offline'))
        wrapper = mount(DeviceThemes, { global: { plugins: [createWaveMpI18n('en')] } })
        await flushPromises()

        expect(wrapper.get('[data-part="device-themes"]').attributes('data-state')).toBe('error')
    })
})
