// How the web app shows an import of a library file: which file it takes, the message keys of the
// states of the playlists and of the failures, and the parts the profile may choose. The server
// reads the file, finds the songs and counts everything; the web app only shows its counts.

import type { LibraryImport, LibraryImportPlaylistStatus } from '@/api/generated/schema'
import type { LibraryImportParts } from './api'

/** File types of the file dialog: the XML export of the library. */
export const libraryFileTypes = '.xml'

/** Largest file the server reads (64 MiB, PlaylistOptions.MaxImportFileBytes). */
export const maxLibraryFileBytes = 64 * 1024 * 1024

export interface PlaylistStatusPresentation {
    /** Token for data-state of the row. */
    readonly token: string
    readonly labelKey: string
}

const playlistStatuses: Readonly<Record<LibraryImportPlaylistStatus, PlaylistStatusPresentation>> =
    {
        New: { token: 'new', labelKey: 'libraryImport.playlistStates.new' },
        Imported: { token: 'imported', labelKey: 'libraryImport.playlistStates.imported' },
        Exists: { token: 'exists', labelKey: 'libraryImport.playlistStates.exists' },
        TooLarge: { token: 'too-large', labelKey: 'libraryImport.playlistStates.tooLarge' },
        Skipped: { token: 'skipped', labelKey: 'libraryImport.playlistStates.skipped' },
    }

export function playlistStatusPresentation(
    status: LibraryImportPlaylistStatus,
): PlaylistStatusPresentation {
    return playlistStatuses[status]
}

/** Number of playlists of the preview that an import creates, as the server marked them. */
export function newPlaylistCount(summary: LibraryImport): number {
    return summary.playlists.filter((playlist) => playlist.status === 'New').length
}

/** The parts the profile may switch on for the preview: those of which the file has something. */
export interface PartAvailability {
    readonly playlists: boolean
    readonly ratings: boolean
    readonly plays: boolean
    readonly datesAdded: boolean
}

export function availableParts(summary: LibraryImport): PartAvailability {
    return {
        playlists: newPlaylistCount(summary) > 0,
        ratings: summary.newRatingCount > 0,
        plays: summary.playedSongCount > 0,
        datesAdded: summary.mayChangeDatesAdded && summary.earlierDateAddedCount > 0,
    }
}

/** The first choice of the parts: everything the file has. */
export function initialParts(summary: LibraryImport): LibraryImportParts {
    return { ...availableParts(summary) }
}

/** Whether the choice takes over anything at all. */
export function choosesAnything(parts: LibraryImportParts): boolean {
    return parts.playlists || parts.ratings || parts.plays || parts.datesAdded
}

/** Number of unmatched songs that the summary counts but does not name. */
export function unlistedSongCount(summary: LibraryImport): number {
    return Math.max(0, summary.unmatchedCount - summary.unmatchedSongs.length)
}

/** Message key of a file the server cannot read or import. */
export function failureKey(code: string | null | undefined, importing: boolean): string {
    switch (code) {
        case 'libraryimport.unrecognized':
            return 'libraryImport.errors.unrecognized'
        case 'libraryimport.empty':
            return 'libraryImport.errors.empty'
        case 'libraryimport.too_large':
            return 'libraryImport.errors.tooLarge'
        default:
            return importing
                ? 'libraryImport.errors.importFailed'
                : 'libraryImport.errors.previewFailed'
    }
}
