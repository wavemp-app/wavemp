// Groups of tracks: the groups of the server for the song lists (see listGroups), the discs of an
// album page and the plain list. Pure functions only; the views translate the texts (unknown
// album, discs).

import type { Album, ArtistCredit, ArtistReference, Track } from '@/api/generated/models'
import { artistsOf } from './artists'
import { groupKindOf, groupRuns, type GroupKind, type UnknownGroupKind } from './listGroups'

/** Cover shown for a group: the cover of its album, or of one of its tracks without album. */
export interface GroupCover {
    readonly kind: 'album' | 'track'
    readonly id: string
    readonly available: boolean
}

export interface TrackGroup {
    /** Stable key: the key of the group of the server, the disc or "list". */
    readonly id: string
    /**
     * What the tracks of a group of the server have in common (data-kind of list-group); none for
     * the discs of an album page and for a plain list.
     */
    readonly kind?: GroupKind
    /** What an "unknown" group is unknown for. */
    readonly unknown?: UnknownGroupKind
    /** The letter or digit of a group of the kind "letter" ("#" for names without one). */
    readonly letter?: string
    /** The genre of a group of the kind "genre". */
    readonly genreName?: string
    /**
     * Position of the first track of the group in the whole list (0-based), also when only a
     * window of the list is loaded; a group cut at the start of the window starts at its first
     * loaded track.
     */
    readonly position: number
    readonly albumId?: string
    /** Album title; null for tracks without album (the view shows "Unknown album"). */
    readonly title: string | null
    /** Disc number of a group of one disc of an album (the view shows "Disc n"). */
    readonly disc?: number
    /** The one group of a plain list: it has no heading and no cover or details. */
    readonly untitled?: boolean
    /** Album artist, for tracks without album the artist of the first track. */
    readonly artist: ArtistReference | null
    /** All album artists, for tracks without album all artists of the first track. */
    readonly artists: readonly ArtistCredit[]
    readonly isCompilation: boolean
    readonly year: number | null
    readonly genre: string | null
    readonly cover: GroupCover | null
    readonly tracks: readonly Track[]
}

function coverOf(albumId: string | undefined, hasCover: boolean, tracks: readonly Track[]) {
    if (albumId) {
        return { kind: 'album', id: albumId, available: hasCover } as const
    }

    const withCover = tracks.find((track) => track.hasCover)
    return withCover?.id ? ({ kind: 'track', id: withCover.id, available: true } as const) : null
}

/**
 * The tracks of a page of a song list under the groups the server gives them (see listGroups):
 * albums, artists, genres, years, letters or unknown. A sort order without groups gives a plain
 * list. Year and genre of an album come from its first track that has one; the cover of an artist
 * from its first track with a cover. start is the position of the first track in the whole list,
 * when the tracks are a window of it; unknown tells what an "unknown" group misses.
 */
export function groupTracksByListGroup(
    tracks: readonly Track[],
    start = 0,
    unknown: UnknownGroupKind = 'album',
): TrackGroup[] {
    const runs = groupRuns(tracks, (track) => track.group, start)
    if (!runs) {
        return groupTracksAsList(tracks, start)
    }

    return runs.map((run): TrackGroup => {
        const { group, items } = run
        const kind = groupKindOf(group.kind)
        const album = kind === 'album' ? (group.album ?? null) : null
        const artist = kind === 'artist' ? (group.artist ?? null) : null
        const albumId = album?.id ?? undefined
        const shows = kind === 'album' || kind === 'artist'
        return {
            id: run.id,
            kind,
            unknown: kind === 'unknown' ? unknown : undefined,
            letter: kind === 'letter' ? (group.letter ?? undefined) : undefined,
            genreName: kind === 'genre' ? (group.genre?.name ?? undefined) : undefined,
            position: run.position,
            albumId,
            title: album?.title ?? null,
            artist: album ? (album.artist ?? null) : artist,
            artists: album ? artistsOf(album) : artistsOf({ artist }),
            isCompilation: album?.isCompilation ?? false,
            year:
                kind === 'year'
                    ? (group.year ?? null)
                    : shows
                      ? (items.find((track) => track.year)?.year ?? null)
                      : null,
            genre: shows ? (items.find((track) => track.genre)?.genre ?? null) : null,
            cover: shows ? coverOf(albumId, group.hasCover ?? false, items) : null,
            tracks: items,
        }
    })
}

/**
 * The tracks of an album page: one group with the album title, or one group per disc as soon as
 * the album has more than one disc, in the order of the discs. The groups take the artist and the
 * compilation flag of the album, if given, so the list can tell the songs of other artists.
 */
export function groupTracksByDisc(
    tracks: readonly Track[],
    albumTitle: string,
    album?: Pick<Album, 'artist' | 'artists' | 'isCompilation'>,
): TrackGroup[] {
    const discs = [...new Set(tracks.map((track) => track.discNumber ?? 1))]
    const base: Omit<TrackGroup, 'id' | 'position' | 'tracks'> = {
        title: albumTitle,
        artist: album?.artist ?? null,
        artists: artistsOf(album),
        isCompilation: album?.isCompilation ?? false,
        year: null,
        genre: null,
        cover: null,
    }

    if (discs.length < 2) {
        return [{ ...base, id: 'album', position: 0, tracks }]
    }

    // The position counts the tracks of the discs shown before, in the order of the discs.
    let position = 0
    return discs
        .sort((a, b) => a - b)
        .map((disc) => {
            const discTracks = tracks.filter((track) => (track.discNumber ?? 1) === disc)
            const group = { ...base, id: `disc:${disc}`, position, disc, tracks: discTracks }
            position += discTracks.length
            return group
        })
}

/**
 * The tracks as a plain list: one group without heading, cover and details that holds all tracks
 * in their order (the view "List" of the view options). No group for an empty list. start is the
 * position of the first track in the whole list, when the tracks are a window of it.
 */
export function groupTracksAsList(tracks: readonly Track[], start = 0): TrackGroup[] {
    if (tracks.length === 0) {
        return []
    }

    return [
        {
            id: 'list',
            position: start,
            title: null,
            untitled: true,
            artist: null,
            artists: [],
            isCompilation: false,
            year: null,
            genre: null,
            cover: null,
            tracks,
        },
    ]
}
