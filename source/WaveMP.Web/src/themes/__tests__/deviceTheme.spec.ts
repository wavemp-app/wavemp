import { beforeEach, describe, expect, it } from 'vitest'
import type { Device } from '@/api/generated/schema'
import {
    deviceThemeStateOf,
    deviceThemeStorageKey,
    firstThemeChoice,
    loadDeviceThemeState,
    saveDeviceThemeState,
    scopeOf,
    shownThemeChoice,
    toDeviceThemeState,
    toSetDeviceTheme,
} from '../deviceTheme'

const profileTheme = { id: 'daylight', appearance: 'light' } as const
const petal = { id: 'petal', appearance: 'dark' } as const

function device(ownTheme: Device['ownTheme']): Device {
    return {
        id: 'iphone',
        name: 'Safari · iPhone',
        reportedName: 'Safari · iPhone',
        customName: null,
        type: 'Phone',
        online: true,
        remoteControl: false,
        active: false,
        lastActiveAt: '2026-12-15T08:00:00Z',
        ownTheme,
    }
}

describe('device theme', () => {
    beforeEach(() => {
        localStorage.clear()
    })

    it('takes the own theme of a device from an answer of the API', () => {
        expect(
            toDeviceThemeState({ scope: 'Device', theme: { id: 'petal', appearance: 'Dark' } }),
        ).toEqual({ own: petal })
        expect(
            toDeviceThemeState({
                scope: 'Profile',
                theme: { id: 'daylight', appearance: 'Light' },
            }),
        ).toEqual({ own: null })
        expect(
            toDeviceThemeState({ scope: 'Device', theme: { id: 'Bad Id', appearance: 'Dark' } }),
        ).toBeNull()
        expect(toDeviceThemeState(undefined)).toBeNull()
    })

    it('takes the own theme of a device of the list of devices', () => {
        expect(deviceThemeStateOf(device({ id: 'petal', appearance: 'Dark' }))).toEqual({
            own: petal,
        })
        expect(deviceThemeStateOf(device(null))).toEqual({ own: null })
    })

    it('sends a theme of its own or the theme of the profile', () => {
        expect(toSetDeviceTheme({ own: petal })).toEqual({
            scope: 'Device',
            id: 'petal',
            appearance: 'Dark',
        })
        expect(toSetDeviceTheme({ own: null })).toEqual({ scope: 'Profile' })
    })

    it('shows the own theme of the device, otherwise the theme of the profile', () => {
        expect(shownThemeChoice(profileTheme, { own: petal })).toEqual(petal)
        expect(shownThemeChoice(profileTheme, { own: null })).toEqual(profileTheme)
        expect(scopeOf({ own: petal })).toBe('device')
        expect(scopeOf({ own: null })).toBe('profile')
    })

    it('remembers the own theme of this device per profile', () => {
        saveDeviceThemeState('anna', { own: petal })
        saveDeviceThemeState('ben', { own: { id: 'pinstripe', appearance: 'system' } })

        expect(loadDeviceThemeState('anna')).toEqual({ own: petal })
        expect(loadDeviceThemeState('ben').own?.id).toBe('pinstripe')
        expect(loadDeviceThemeState('carla')).toEqual({ own: null })

        saveDeviceThemeState('anna', { own: null })
        saveDeviceThemeState('ben', { own: null })
        expect(loadDeviceThemeState('anna')).toEqual({ own: null })
        expect(localStorage.getItem(deviceThemeStorageKey)).toBeNull()
    })

    it('ignores invalid remembered data', () => {
        localStorage.setItem(deviceThemeStorageKey, '{"anna":{"id":"Bad Id","appearance":"dark"}}')
        expect(loadDeviceThemeState('anna')).toEqual({ own: null })

        localStorage.setItem(deviceThemeStorageKey, 'not json')
        expect(loadDeviceThemeState('anna')).toEqual({ own: null })
    })

    describe('first paint', () => {
        it('shows the remembered own theme of this device', () => {
            saveDeviceThemeState('anna', { own: petal })

            expect(firstThemeChoice('anna', profileTheme)).toEqual(petal)
        })

        it('shows the theme of the profile without an own theme of this device', () => {
            saveDeviceThemeState('ben', { own: petal })

            expect(firstThemeChoice('anna', profileTheme)).toEqual(profileTheme)
        })

        it('shows the theme of the profile without storage', () => {
            expect(firstThemeChoice('anna', profileTheme, null)).toEqual(profileTheme)
        })
    })
})
