// The theme of this device: a profile shows the same theme on all its devices, unless a device has
// a theme of its own (GET and PUT /api/v1/me/devices/{deviceId}/theme). The server stores the own
// theme of a device; the web app remembers it per profile in localStorage as well, so the next
// start shows it from the first paint. Pure functions only.

import type { Device, DeviceTheme as ApiDeviceTheme, SetDeviceTheme } from '@/api/generated/schema'
import { parseThemeChoice, toApiAppearance, toThemeChoice, type ThemeChoice } from './choice'

/** Whose theme a device shows: the theme of the profile or a theme of its own. */
export type DeviceThemeScope = 'profile' | 'device'

/** The own theme of a device; null while it shows the theme of the profile. */
export interface DeviceThemeState {
    readonly own: ThemeChoice | null
}

/** The theme of a device as the server names it, or null if the answer holds no valid one. */
export function toDeviceThemeState(
    answer: ApiDeviceTheme | null | undefined,
): DeviceThemeState | null {
    if (answer?.scope === 'Profile') {
        return { own: null }
    }

    const own = answer?.scope === 'Device' ? toThemeChoice(answer.theme) : null
    return own ? { own } : null
}

/** The own theme of a device of the list of devices (also of the real-time connection). */
export function deviceThemeStateOf(device: Device): DeviceThemeState {
    return { own: device.ownTheme ? toThemeChoice(device.ownTheme) : null }
}

/** The choice as the API takes it. */
export function toSetDeviceTheme(state: DeviceThemeState): SetDeviceTheme {
    return state.own
        ? {
              scope: 'Device',
              id: state.own.id,
              appearance: toApiAppearance(state.own.appearance),
          }
        : { scope: 'Profile' }
}

export function scopeOf(state: DeviceThemeState): DeviceThemeScope {
    return state.own ? 'device' : 'profile'
}

/** The theme the device shows: its own theme, otherwise the theme of the profile. */
export function shownThemeChoice(profile: ThemeChoice, state: DeviceThemeState): ThemeChoice {
    return state.own ?? profile
}

/** Key in localStorage: the own theme of this device per profile id. */
export const deviceThemeStorageKey = 'wavemp.device-theme.v1'

function defaultStorage(): Storage | null {
    try {
        return window.localStorage
    } catch {
        return null
    }
}

function readAll(storage: Storage | null): Record<string, unknown> {
    try {
        const raw = storage?.getItem(deviceThemeStorageKey)
        const value: unknown = raw ? JSON.parse(raw) : null
        return typeof value === 'object' && value !== null && !Array.isArray(value)
            ? (value as Record<string, unknown>)
            : {}
    } catch {
        return {}
    }
}

/** The remembered own theme of this device for the profile; none if unknown or invalid. */
export function loadDeviceThemeState(
    profileId: string,
    storage: Storage | null = defaultStorage(),
): DeviceThemeState {
    return { own: parseThemeChoice(readAll(storage)[profileId]) }
}

/** Remembers the own theme of this device for the profile (none removes it). */
export function saveDeviceThemeState(
    profileId: string,
    state: DeviceThemeState,
    storage: Storage | null = defaultStorage(),
): void {
    const all = readAll(storage)
    if (state.own) {
        all[profileId] = state.own
    } else {
        delete all[profileId]
    }

    try {
        if (Object.keys(all).length === 0) {
            storage?.removeItem(deviceThemeStorageKey)
        } else {
            storage?.setItem(deviceThemeStorageKey, JSON.stringify(all))
        }
    } catch {
        // The theme then comes from the server at the next start.
    }
}

/**
 * The theme of the first paint: the remembered own theme of this device for the profile,
 * otherwise the remembered theme of the profile.
 */
export function firstThemeChoice(
    profileId: string,
    profileTheme: ThemeChoice,
    storage: Storage | null = defaultStorage(),
): ThemeChoice {
    return shownThemeChoice(profileTheme, loadDeviceThemeState(profileId, storage))
}
