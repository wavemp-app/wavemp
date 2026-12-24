// Logic of the import of playlists from files: which files the dialog accepts, what the preview of
// the server says about each song, which playlists the profile chose and under which names, and
// the messages of failures. The server reads the file; the web app only sends it and shows the
// result, so native apps can import the same way.

import {
    type ImportPlaylists,
    type PlaylistFileFormat,
    type PlaylistImportPreview,
    type PreviewedPlaylist,
    type PreviewedSong,
} from '@/api/generated/schema'
import { playlistNameMaxLength } from './presentation'

/**
 * File types of the file dialog: playlists (M3U, M3U8, WPL, ZPL, ASX, PLS, B4S, XSPF, JSPF),
 * tables of export tools (CSV, TSV, JSON) and the music library XML.
 */
export const playlistFileTypes =
    '.m3u,.m3u8,.csv,.tsv,.txt,.json,.xml,.wpl,.zpl,.asx,.pls,.b4s,.xspf,.jspf'

/** Largest file the server reads (64 MiB, PlaylistOptions.MaxImportFileBytes). */
export const maxPlaylistFileBytes = 64 * 1024 * 1024

/** Songs shown per playlist before the button "Show all songs". */
export const previewSongLimit = 50

/** What the import does with a song, as data-state of its row. */
export type ImportSongState = 'in-library' | 'wanted'

export function songStateOf(song: PreviewedSong): ImportSongState {
    return song.status === 'InLibrary' ? 'in-library' : 'wanted'
}

/** The songs a playlist of the preview takes from the library, and those it keeps as wanted. */
export interface ImportCounts {
    readonly songs: number
    readonly inLibrary: number
    readonly wanted: number
    /** Wanted songs the library may have under other tags; an admin checks them. */
    readonly possibleMatches: number
}

/** The counts of a playlist of the preview, as the server counted them. */
export function importCountsOf(playlist: PreviewedPlaylist): ImportCounts {
    return {
        songs: playlist.songCount ?? 0,
        inLibrary: playlist.inLibraryCount ?? 0,
        wanted: playlist.wantedCount ?? 0,
        possibleMatches: playlist.possibleMatchCount ?? 0,
    }
}

/** Title and artists of a song of the preview, e.g. "Blood in the Cut – K.Flay". */
export function artistsText(song: PreviewedSong): string {
    return (song.artists ?? []).filter((artist) => artist.trim() !== '').join(', ')
}

/** Message key of the format the server recognized, e.g. playlistImport.formats.xspf. */
export function formatLabelKey(format: PlaylistFileFormat | null | undefined): string {
    switch (format) {
        case 'AppleMusicLibrary':
            return 'playlistImport.formats.musicLibrary'
        case 'AppleMusic':
            return 'playlistImport.formats.appleMusic'
        case undefined:
        case null:
            return 'playlistImport.formats.m3u'
        default:
            return `playlistImport.formats.${format.toLowerCase()}`
    }
}

/** A playlist of the preview as the profile wants it: imported or not, under which name. */
export interface ImportChoice {
    include: boolean
    name: string
}

/**
 * The first choices for a preview: every playlist under the name of the file or service (for a
 * playlist an earlier import created, its name of now). A music library holds many playlists, so
 * the profile picks; a single playlist is always included. The saved songs of a service have no
 * name of their own; they get <likedSongsName> in the language of the user.
 */
export function initialChoices(
    preview: PlaylistImportPreview,
    likedSongsName = '',
): ImportChoice[] {
    return (preview.playlists ?? []).map((playlist) => {
        const name =
            !playlist.name && playlist.sourceKind === 'LikedSongs' ? likedSongsName : playlist.name
        return { include: true, name: (name ?? '').slice(0, playlistNameMaxLength) }
    })
}

/** Whether the import updates the playlist an earlier import of the same source created. */
export function updatesPlaylist(playlist: PreviewedPlaylist): boolean {
    return !!playlist.existingPlaylistId
}

/** Why the name of a chosen playlist cannot be used: empty or too long; undefined if it can. */
export function nameProblemOf(choice: ImportChoice): 'required' | 'tooLong' | undefined {
    if (!choice.include) {
        return undefined
    }

    const name = choice.name.trim()
    if (name === '') {
        return 'required'
    }

    return name.length > playlistNameMaxLength ? 'tooLong' : undefined
}

/** The body of the import: the chosen playlists with their names and all their songs. */
export function importBodyOf(
    preview: PlaylistImportPreview,
    choices: readonly ImportChoice[],
): ImportPlaylists {
    return {
        playlists: (preview.playlists ?? []).flatMap((playlist, index) => {
            const choice = choices[index]
            if (!choice?.include || (playlist.songs ?? []).length === 0) {
                return []
            }

            return [
                {
                    name: choice.name.trim(),
                    source: playlist.source ?? null,
                    songs: (playlist.songs ?? []).map((song) => ({
                        title: song.title,
                        artists: song.artists ?? [],
                        album: song.album ?? null,
                        durationMilliseconds: song.durationMilliseconds ?? null,
                        path: song.path ?? null,
                        isrc: song.isrc ?? null,
                    })),
                },
            ]
        }),
    }
}

/** Message key of a file the server cannot read. */
export function previewFailureKey(code: string | null | undefined): string {
    switch (code) {
        case 'playlist.import_unrecognized':
            return 'playlistImport.errors.unrecognized'
        case 'playlist.import_empty':
            return 'playlistImport.errors.empty'
        case 'playlist.import_too_large':
            return 'playlistImport.errors.tooLarge'
        case 'playlist.import_mapping_invalid':
            return 'playlistImport.errors.mappingInvalid'
        case 'playlist.upload_not_found':
            return 'playlistImport.errors.uploadExpired'
        default:
            return 'playlistImport.errors.previewFailed'
    }
}

/** Message key of an import the server refused. */
export function importFailureKey(code: string | null | undefined): string {
    switch (code) {
        case 'playlist.full':
            return 'playlistImport.errors.full'
        case 'playlist.import_too_large':
            return 'playlistImport.errors.tooLarge'
        default:
            return 'playlistImport.errors.importFailed'
    }
}
