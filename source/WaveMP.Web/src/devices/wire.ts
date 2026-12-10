// Decoding of the members of hub messages that use schemas of the REST API (Device, Track). The
// SignalR client hands over plain JSON, the same JSON a REST answer has (e.g. dates as ISO
// strings, a missing album as null), so the player and the views do not tell where a song came
// from. Decoding only drops what is no object where the schema expects one.

import type { Device, Track } from '@/api/generated/schema'
import type {
    DeviceList,
    DeviceQueueResult,
    DeviceSessionSnapshot,
    ReceivedCommand,
    RegisterResult,
} from './protocol'

function isObject(value: unknown): value is Record<string, unknown> {
    return value !== null && typeof value === 'object' && !Array.isArray(value)
}

function decodeList<T>(value: unknown, decode: (item: unknown) => T | null): T[] {
    return Array.isArray(value)
        ? value.flatMap((item) => {
              const decoded = decode(item)
              return decoded === null ? [] : [decoded]
          })
        : []
}

/** A song of a hub message as the REST API describes it; null for anything else. */
export function decodeTrack(value: unknown): Track | null {
    return isObject(value) ? (value as unknown as Track) : null
}

/** A device of a hub message as the REST API describes it; null for anything else. */
export function decodeDevice(value: unknown): Device | null {
    return isObject(value) ? (value as unknown as Device) : null
}

export function decodeDeviceList(value: DeviceList): DeviceList {
    return { devices: decodeList(value?.devices, decodeDevice) }
}

export function decodeRegisterResult(value: RegisterResult): RegisterResult {
    const snapshot: DeviceSessionSnapshot | null = value?.snapshot ?? null
    return {
        status: value.status,
        errors: value.errors ?? [],
        snapshot: snapshot
            ? { ...snapshot, devices: decodeList(snapshot.devices, decodeDevice) }
            : null,
    }
}

export function decodeQueueResult(value: DeviceQueueResult): DeviceQueueResult {
    const queue = value?.queue ?? null
    return {
        status: value.status,
        queue: queue
            ? {
                  ...queue,
                  items: (queue.items ?? []).map((entry) => ({
                      ...entry,
                      track: decodeTrack(entry.track),
                  })),
                  waiting: (queue.waiting ?? []).map((entry) => ({
                      ...entry,
                      track: decodeTrack(entry.track),
                  })),
              }
            : null,
    }
}

export function decodeReceivedCommand(value: ReceivedCommand): ReceivedCommand {
    return {
        ...value,
        tracks:
            value.tracks === null || value.tracks === undefined
                ? null
                : decodeList(value.tracks, decodeTrack),
    }
}
