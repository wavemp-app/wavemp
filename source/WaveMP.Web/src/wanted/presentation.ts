// Presentation of the page of the wanted songs: its filters and sort orders and the comparison of a
// wanted song with a possible match of the library. The server groups the wishes by profile and
// compares the songs; the app only shows the result.

import {
    FieldAgreementObject,
    WantedTrackSortObject,
    WantedTrackStateObject,
    type FieldAgreement,
    type WantedTrack,
    type WantedTrackPossibleMatch,
    type WantedTrackSort,
    type WantedTrackState,
} from '@/api/generated/models'

export interface WantedOption<T extends string> {
    readonly value: T
    /** data-item of the segment. */
    readonly item: string
    readonly labelKey: string
}

/** Which songs the page lists; the API lists the wanted songs by default. */
export const wantedStates: readonly WantedOption<WantedTrackState>[] = [
    {
        value: WantedTrackStateObject.Wanted,
        item: 'wanted',
        labelKey: 'wantedTracks.states.wanted',
    },
    {
        value: WantedTrackStateObject.PossibleMatches,
        item: 'possible-matches',
        labelKey: 'wantedTracks.states.possibleMatches',
    },
    {
        value: WantedTrackStateObject.Declined,
        item: 'declined',
        labelKey: 'wantedTracks.states.declined',
    },
]

/** Sort orders of the list; the API shows the songs wanted last first by default. */
export const wantedSorts: readonly WantedOption<WantedTrackSort>[] = [
    {
        value: WantedTrackSortObject.CreatedAt,
        item: 'created-at',
        labelKey: 'wantedTracks.sorts.createdAt',
    },
    { value: WantedTrackSortObject.Wishes, item: 'wishes', labelKey: 'wantedTracks.sorts.wishes' },
    { value: WantedTrackSortObject.Artist, item: 'artist', labelKey: 'wantedTracks.sorts.artist' },
    { value: WantedTrackSortObject.Title, item: 'title', labelKey: 'wantedTracks.sorts.title' },
]

export function isWantedState(value: unknown): value is WantedTrackState {
    return wantedStates.some((option) => option.value === value)
}

export function isWantedSort(value: unknown): value is WantedTrackSort {
    return wantedSorts.some((option) => option.value === value)
}

/** data-state tokens of a wanted song: wanted or declined, and whether it has possible matches. */
export function wantedStateOf(track: WantedTrack): string[] {
    return [
        track.declinedAt ? 'declined' : 'wanted',
        ...((track.possibleMatches?.length ?? 0) > 0 ? ['possible-match'] : []),
    ]
}

/** The state of a line of the comparison: as the server compared the value; unknown without one. */
function stateOf(agreement: FieldAgreement | null | undefined): ComparisonRow['state'] {
    switch (agreement) {
        case FieldAgreementObject.Same:
            return 'same'
        case FieldAgreementObject.Different:
            return 'different'
        default:
            return 'unknown'
    }
}

export type ComparisonField = 'title' | 'artist' | 'album' | 'duration'

/** One line of the comparison of a wanted song with a song of the library. */
export interface ComparisonRow {
    readonly field: ComparisonField
    readonly wanted: string | null
    readonly library: string | null
    /** "same", "different" or "unknown" (one side has no value), as the server compared them. */
    readonly state: 'same' | 'different' | 'unknown'
}

/**
 * The wanted song beside a possible match: title, artist, album and duration with the states the
 * server gives each of them (same, different or unknown). The app compares nothing itself.
 */
export function comparisonOf(
    track: WantedTrack,
    match: WantedTrackPossibleMatch,
    formatDuration: (milliseconds: number) => string,
): ComparisonRow[] {
    const song = match.track
    const comparison = match.comparison
    const wantedDuration = track.durationMilliseconds ?? null
    const songDuration = song?.durationMilliseconds ?? null
    return [
        {
            field: 'title',
            wanted: track.title ?? null,
            library: song?.title ?? null,
            state: stateOf(comparison?.title),
        },
        {
            field: 'artist',
            wanted: track.artist ?? null,
            library: (song?.artists ?? []).join(', ') || null,
            state: stateOf(comparison?.artist),
        },
        {
            field: 'album',
            wanted: track.album ?? null,
            library: song?.album ?? null,
            state: stateOf(comparison?.album),
        },
        {
            field: 'duration',
            wanted: wantedDuration === null ? null : formatDuration(wantedDuration),
            library: songDuration === null ? null : formatDuration(songDuration),
            state: stateOf(comparison?.duration),
        },
    ]
}
