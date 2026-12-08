// Logic of the import of playlists from files: which files the dialog accepts, what the preview of
// the server says about each song, which playlists the profile chose and under which names, and
// the messages of failures. The server reads the file; the web app only sends it and shows the
// result, so native apps can import the same way.

import {
    ImportSongStatusObject,
    PlaylistFileFormatObject,
    ProblemCodeObject,
    type ImportPlaylists,
    type PlaylistFileFormat,
    type PlaylistImportPreview,
    type PreviewedPlaylist,
    type PreviewedSong,
} from '@/api/generated/models'
import { playlistNameMaxLength } from './presentation'

/** File types of the file dialog: M3U and M3U8, CSV of export tools and the music library XML. */
export const playlistFileTypes = '.m3u,.m3u8,.csv,.txt,.xml'

/** Largest file the server reads (64 MiB, PlaylistOptions.MaxImportFileBytes). */
export const maxPlaylistFileBytes = 64 * 1024 * 1024

/** Songs shown per playlist before the button "Show all songs". */
export const previewSongLimit = 50

/** What the import does with a song, as data-state of its row. */
export type ImportSongState = 'in-library' | 'wanted'

export function songStateOf(song: PreviewedSong): ImportSongState {
    return song.status === ImportSongStatusObject.InLibrary ? 'in-library' : 'wanted'
}

/** The songs a playlist of the preview takes from the library, and those it keeps as wanted. */
export interface ImportCounts {
    readonly songs: number
    readonly inLibrary: number
    readonly wanted: number
    /** Wanted songs the library may have under other tags; an admin checks them. */
    readonly possibleMatches: number
}

export function importCountsOf(playlist: PreviewedPlaylist): ImportCounts {
    const songs = playlist.songs ?? []
    const inLibrary = songs.filter((song) => songStateOf(song) === 'in-library').length
    return {
        songs: songs.length,
        inLibrary,
        wanted: songs.length - inLibrary,
        possibleMatches: songs.filter(
            (song) => songStateOf(song) === 'wanted' && (song.possibleMatchCount ?? 0) > 0,
        ).length,
    }
}

/** Title and artists of a song of the preview, e.g. "Blood in the Cut – K.Flay". */
export function artistsText(song: PreviewedSong): string {
    return (song.artists ?? []).filter((artist) => artist.trim() !== '').join(', ')
}

/** Message key of the format the server recognized. */
export function formatLabelKey(format: PlaylistFileFormat | null | undefined): string {
    switch (format) {
        case PlaylistFileFormatObject.Csv:
            return 'playlistImport.formats.csv'
        case PlaylistFileFormatObject.AppleMusicLibrary:
            return 'playlistImport.formats.musicLibrary'
        default:
            return 'playlistImport.formats.m3u'
    }
}

/** A playlist of the preview as the profile wants it: imported or not, under which name. */
export interface ImportChoice {
    include: boolean
    name: string
}

/**
 * The first choices for a preview: every playlist under the name of the file. A music library
 * holds many playlists, so the profile picks; a single playlist is always included.
 */
export function initialChoices(preview: PlaylistImportPreview): ImportChoice[] {
    return (preview.playlists ?? []).map((playlist) => ({
        include: true,
        name: (playlist.name ?? '').slice(0, playlistNameMaxLength),
    }))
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
                    songs: (playlist.songs ?? []).map((song) => ({
                        title: song.title,
                        artists: song.artists ?? [],
                        album: song.album ?? null,
                        durationMilliseconds: song.durationMilliseconds ?? null,
                        path: song.path ?? null,
                    })),
                },
            ]
        }),
    }
}

/** Message key of a file the server cannot read. */
export function previewFailureKey(code: string | null | undefined): string {
    switch (code) {
        case ProblemCodeObject.PlaylistImport_unrecognized:
            return 'playlistImport.errors.unrecognized'
        case ProblemCodeObject.PlaylistImport_empty:
            return 'playlistImport.errors.empty'
        case ProblemCodeObject.PlaylistImport_too_large:
            return 'playlistImport.errors.tooLarge'
        default:
            return 'playlistImport.errors.previewFailed'
    }
}

/** Message key of an import the server refused. */
export function importFailureKey(code: string | null | undefined): string {
    switch (code) {
        case ProblemCodeObject.PlaylistFull:
            return 'playlistImport.errors.full'
        case ProblemCodeObject.PlaylistImport_too_large:
            return 'playlistImport.errors.tooLarge'
        default:
            return 'playlistImport.errors.importFailed'
    }
}
