// Logic of the page of the wanted songs: its filters and sort orders, who wants a song in which
// playlist, and the comparison of a wanted song with a possible match of the library.

import {
    WantedTrackSortObject,
    WantedTrackStateObject,
    type LibrarySong,
    type WantedTrack,
    type WantedTrackSort,
    type WantedTrackState,
    type WantedTrackWish,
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

/** The playlists of one profile that want a song. */
export interface WishGroup {
    readonly userId: string
    readonly userName: string
    readonly playlists: readonly { readonly id: string; readonly name: string }[]
}

/** The wishes of a song grouped by profile, in the order the API lists them. */
export function wishGroupsOf(wishes: readonly WantedTrackWish[] | null | undefined): WishGroup[] {
    const groups = new Map<
        string,
        { userName: string; playlists: { id: string; name: string }[] }
    >()
    for (const wish of wishes ?? []) {
        const userId = wish.userId ?? ''
        const group = groups.get(userId) ?? { userName: wish.userName ?? '', playlists: [] }
        if (wish.playlistId && !group.playlists.some((item) => item.id === wish.playlistId)) {
            group.playlists.push({ id: wish.playlistId, name: wish.playlistName ?? '' })
        }

        groups.set(userId, group)
    }

    return [...groups].map(([userId, group]) => ({ userId, ...group }))
}

/** Largest difference of two durations that still counts as the same song (as on the server). */
const durationToleranceMilliseconds = 3000

/** A name as the server compares it: lower case, without accents, only letters and digits. */
export function nameKey(value: string | null | undefined): string {
    return (value ?? '')
        .normalize('NFKD')
        .replace(/\p{M}/gu, '')
        .toLowerCase()
        .replace(/[^\p{L}\p{N}]/gu, '')
}

export type ComparisonField = 'title' | 'artist' | 'album' | 'duration'

/** One line of the comparison of a wanted song with a song of the library. */
export interface ComparisonRow {
    readonly field: ComparisonField
    readonly wanted: string | null
    readonly library: string | null
    /** "same", "different" or "unknown" (one side has no value). */
    readonly state: 'same' | 'different' | 'unknown'
}

function compareTexts(wanted: string | null, library: string | null): ComparisonRow['state'] {
    if (!wanted || !library) {
        return 'unknown'
    }

    return nameKey(wanted) === nameKey(library) ? 'same' : 'different'
}

/**
 * The wanted song beside a possible match: title, artist, album and duration, each marked as the
 * same (compared like the server compares names), different or unknown.
 */
export function comparisonOf(
    track: WantedTrack,
    song: LibrarySong,
    formatDuration: (milliseconds: number) => string,
): ComparisonRow[] {
    const artists = (song.artists ?? []).join(', ') || null
    const wantedDuration = track.durationMilliseconds ?? null
    const songDuration = song.durationMilliseconds ?? null
    const songArtists = (song.artists ?? []).map(nameKey)
    const artistState: ComparisonRow['state'] =
        !track.artist || songArtists.length === 0
            ? 'unknown'
            : songArtists.includes(nameKey(track.artist)) ||
                nameKey(track.artist) === nameKey(artists)
              ? 'same'
              : 'different'
    return [
        {
            field: 'title',
            wanted: track.title ?? null,
            library: song.title ?? null,
            state: compareTexts(track.title ?? null, song.title ?? null),
        },
        { field: 'artist', wanted: track.artist ?? null, library: artists, state: artistState },
        {
            field: 'album',
            wanted: track.album ?? null,
            library: song.album ?? null,
            state: compareTexts(track.album ?? null, song.album ?? null),
        },
        {
            field: 'duration',
            wanted: wantedDuration === null ? null : formatDuration(wantedDuration),
            library: songDuration === null ? null : formatDuration(songDuration),
            state:
                wantedDuration === null || songDuration === null
                    ? 'unknown'
                    : Math.abs(wantedDuration - songDuration) <= durationToleranceMilliseconds
                      ? 'same'
                      : 'different',
        },
    ]
}
