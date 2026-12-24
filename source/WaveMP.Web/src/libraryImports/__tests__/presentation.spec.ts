import { describe, expect, it } from 'vitest'
import type { LibraryImport } from '@/api/generated/schema'
import {
    availableParts,
    choosesAnything,
    failureKey,
    initialParts,
    newPlaylistCount,
    playlistStatusPresentation,
    unlistedSongCount,
} from '../presentation'

function summary(overrides: Partial<LibraryImport> = {}): LibraryImport {
    return {
        songCount: 10,
        matchedCount: 8,
        unmatchedCount: 2,
        unmatchedSongs: [{ title: 'Gone', artists: ['Nobody'] }],
        ratingCount: 3,
        newRatingCount: 2,
        playedSongCount: 4,
        playCount: 17,
        earlierDateAddedCount: 5,
        mayChangeDatesAdded: true,
        playlists: [
            { name: 'New', status: 'New', songCount: 2, inLibraryCount: 1, wantedCount: 1 },
            { name: 'Old', status: 'Exists', songCount: 1, inLibraryCount: 1, wantedCount: 0 },
        ],
        ...overrides,
    }
}

describe('library import presentation', () => {
    it('offers the parts of which the file has something', () => {
        expect(availableParts(summary())).toEqual({
            playlists: true,
            ratings: true,
            plays: true,
            datesAdded: true,
        })
        expect(
            availableParts(
                summary({
                    newRatingCount: 0,
                    playedSongCount: 0,
                    playlists: [],
                    mayChangeDatesAdded: false,
                }),
            ),
        ).toEqual({ playlists: false, ratings: false, plays: false, datesAdded: false })
        expect(initialParts(summary({ earlierDateAddedCount: 0 })).datesAdded).toBe(false)
    })

    it('counts the new playlists and the songs the summary does not name', () => {
        expect(newPlaylistCount(summary())).toBe(1)
        expect(unlistedSongCount(summary())).toBe(1)
        expect(unlistedSongCount(summary({ unmatchedCount: 0, unmatchedSongs: [] }))).toBe(0)
    })

    it('needs at least one part', () => {
        const none = { playlists: false, ratings: false, plays: false, datesAdded: false }
        expect(choosesAnything(none)).toBe(false)
        expect(choosesAnything({ ...none, plays: true })).toBe(true)
    })

    it('shows the state of a playlist as a token and a label', () => {
        expect(playlistStatusPresentation('TooLarge')).toEqual({
            token: 'too-large',
            labelKey: 'libraryImport.playlistStates.tooLarge',
        })
        expect(playlistStatusPresentation('Imported').token).toBe('imported')
    })

    it('translates the problems of the server', () => {
        expect(failureKey('libraryimport.unrecognized', false)).toBe(
            'libraryImport.errors.unrecognized',
        )
        expect(failureKey('libraryimport.empty', true)).toBe('libraryImport.errors.empty')
        expect(failureKey('libraryimport.too_large', false)).toBe('libraryImport.errors.tooLarge')
        expect(failureKey(undefined, false)).toBe('libraryImport.errors.previewFailed')
        expect(failureKey('user.not_found', true)).toBe('libraryImport.errors.importFailed')
    })
})
