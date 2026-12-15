// REST requests of the devices (the hub itself is in connection.ts). The only place of the web app
// that calls these endpoints, so the stores and their tests can replace it as a whole
// (vi.mock('@/devices/api')).

import { apiClient } from '@/api/client'
import type {
    Device,
    DevicePage,
    DeviceTheme,
    PlaybackState,
    SetDeviceTheme,
} from '@/api/generated/schema'

/**
 * A new ticket for the connection to the hub (valid for a minute). Browsers cannot send headers
 * when they open a WebSocket or an event stream, so the ticket goes into the URL instead of the
 * session token.
 */
export async function createHubTicket(): Promise<string> {
    const ticket = (await apiClient.POST('/api/v1/me/device-hub-tickets')).data?.ticket
    if (!ticket) {
        throw new Error('The server answered without a ticket.')
    }

    return ticket
}

/** The playback state the server saved when playback was handed over to this device. */
export async function getHandoverState(): Promise<PlaybackState | undefined> {
    return (await apiClient.GET('/api/v1/me/playback-state')).data
}

/**
 * A page of the devices of the current profile, open ones first; with ownTheme only the devices
 * with (true) or without (false) a theme of their own.
 */
export async function listDevices(
    offset: number,
    limit: number,
    ownTheme?: boolean,
): Promise<DevicePage | undefined> {
    const query = ownTheme === undefined ? { offset, limit } : { offset, limit, ownTheme }
    return (await apiClient.GET('/api/v1/me/devices', { params: { query } })).data
}

/** The theme a device of the current profile shows: its own one or the theme of the profile. */
export async function getDeviceTheme(id: string): Promise<DeviceTheme | undefined> {
    return (
        await apiClient.GET('/api/v1/me/devices/{deviceId}/theme', {
            params: { path: { deviceId: id } },
        })
    ).data
}

/** Gives a device of the current profile a theme of its own, or the theme of the profile again. */
export async function setDeviceTheme(
    id: string,
    body: SetDeviceTheme,
): Promise<DeviceTheme | undefined> {
    return (
        await apiClient.PUT('/api/v1/me/devices/{deviceId}/theme', {
            params: { path: { deviceId: id } },
            body,
        })
    ).data
}

/** Gives a device of the current profile a name. */
export async function renameDevice(id: string, name: string): Promise<Device | undefined> {
    return (
        await apiClient.PATCH('/api/v1/me/devices/{deviceId}', {
            params: { path: { deviceId: id } },
            body: { name },
        })
    ).data
}

/** Forgets a closed device of the current profile. */
export async function forgetDevice(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/devices/{deviceId}', { params: { path: { deviceId: id } } })
}
