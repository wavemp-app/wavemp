// The radio: endless music the server chooses while it plays (POST /api/v1/me/radio/next). It runs
// on the machinery of autoplay: its songs wait below the queue and move into it when they are due.
// Unlike autoplay, the radio does not follow a list but a station (the personal radio, a genre, a
// mood, an artist, an album or a song) and tells the server the songs it played and those the user
// skipped, so the following choices adjust. Pure functions, so the store and its tests share the
// rules.

import {
    RadioStationKindObject,
    type PlayingRadio,
    type RadioStation,
    type RadioStationKind,
} from '@/api/generated/models'
import type { Queue } from './queue'
import type { AutoplayEntry } from './autoplay'

/** Most songs of each list a request carries, as the API allows it. */
export const radioMaxTracks = 500

/** A running radio: its station and the name the player shows for it (none for the personal one). */
export interface RadioChoice {
    readonly station: RadioStation
    /** The name of the genre, mood, artist, album or song; undefined for the personal radio. */
    readonly name?: string
}

/** The personal radio of the profile. */
export const personalStation: RadioStation = { kind: RadioStationKindObject.Personal }

/** The radio of a genre, mood, artist, album or song. */
export function stationOf(kind: RadioStationKind, seedId: string): RadioStation {
    return { kind, seedId }
}

/**
 * The radio a hub message or a saved playback state names, as the player keeps it: a plain station
 * (the personal radio without seed) and its name. Null without one, for an unknown kind and for a
 * radio other than the personal one without its seed.
 */
export function radioChoiceOf(playing: PlayingRadio | null | undefined): RadioChoice | null {
    const kind = playing?.station?.kind
    const seedId = playing?.station?.seedId
    const kinds: readonly string[] = Object.values(RadioStationKindObject)
    if (!kind || !kinds.includes(kind)) {
        return null
    }

    if (kind !== RadioStationKindObject.Personal && !seedId) {
        return null
    }

    const station =
        kind === RadioStationKindObject.Personal ? personalStation : stationOf(kind, seedId!)
    return playing?.name ? { station, name: playing.name } : { station }
}

/** The station of a radio as messages and saved states carry it: only its kind and seed. */
export function plainStation(station: RadioStation): RadioStation {
    return station.kind === RadioStationKindObject.Personal || !station.seedId
        ? { kind: station.kind }
        : { kind: station.kind, seedId: station.seedId }
}

/** A radio of the player as a hub message names it: its station and name. */
export function playingRadioOf(choice: RadioChoice): PlayingRadio {
    return { station: plainStation(choice.station), name: choice.name ?? null }
}

/** Whether two stations are the same radio. */
export function isSameStation(a: RadioStation | null | undefined, b: RadioStation): boolean {
    return (
        !!a &&
        a.kind === b.kind &&
        (a.kind === RadioStationKindObject.Personal || (a.seedId ?? null) === (b.seedId ?? null))
    )
}

/** The kind of a station as an attribute value: personal, genre, mood, artist, album or track. */
export function stationKindName(station: RadioStation | null | undefined): string | undefined {
    return station?.kind?.toLowerCase()
}

function idsOf(items: readonly { readonly track: { readonly id?: string | null } }[]): string[] {
    return items.map((item) => item.track.id).filter((id): id is string => !!id)
}

function lastUnique(ids: readonly string[]): string[] {
    const seen = new Set<string>()
    const unique: string[] = []
    for (let at = ids.length - 1; at >= 0 && unique.length < radioMaxTracks; at--) {
        const id = ids[at]!
        if (!seen.has(id)) {
            seen.add(id)
            unique.unshift(id)
        }
    }

    return unique
}

/** The songs the radio played so far: the queue up to the current entry, the oldest first. */
export function radioPlayed(queue: Queue): string[] {
    return lastUnique(idsOf(queue.items.slice(0, Math.max(0, queue.index + 1))))
}

/**
 * Songs the radio must not choose: those after the current entry in the queue, those waiting below
 * it and those the user removed there.
 */
export function radioExcluded(
    queue: Queue,
    waiting: readonly AutoplayEntry[],
    dismissed: Iterable<string> = [],
): string[] {
    return lastUnique([
        ...dismissed,
        ...idsOf(queue.items.slice(Math.max(0, queue.index + 1))),
        ...idsOf(waiting),
    ])
}

/** The songs of the radio the user skipped, the last ones. */
export function radioSkipped(skipped: Iterable<string>): string[] {
    return lastUnique([...skipped])
}
