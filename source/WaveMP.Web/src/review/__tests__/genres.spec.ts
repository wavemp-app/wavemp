import { describe, expect, it } from 'vitest'
import type { TrackReview } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import { createWaveMpI18n } from '@/i18n'
import {
    genreSourceKey,
    genreSourceToken,
    hasOpenProposal,
    proposalIds,
    appliedGenres,
    replaceReviews,
    settleApplied,
    type GenreProposalState,
} from '../genres'

function item(trackId: string, genre?: string): TrackReview {
    return fixture({
        trackId,
        title: trackId,
        genreProposal: genre
            ? { genre, source: 'LastFmArtist', lookedUpAt: '2026-12-29T08:00:00Z' }
            : null,
    })
}

const i18n = createWaveMpI18n('en').global

describe('proposed genres of the review inbox', () => {
    it('names every source of the API and shows an unknown source as other', () => {
        expect(genreSourceKey('MusicBrainzReleaseGroup')).toBe(
            'reviewInbox.genres.sources.musicBrainzReleaseGroup',
        )
        expect(genreSourceKey('Estimate')).toBe('reviewInbox.genres.sources.other')
        expect(genreSourceKey(undefined)).toBe('reviewInbox.genres.sources.other')
        expect(i18n.t(genreSourceKey('Discogs'))).toBe('From Discogs')
    })

    it('marks the source as data-state token', () => {
        expect(genreSourceToken('MusicBrainzRecording')).toBe('music-brainz-recording')
        expect(genreSourceToken('LastFmTrack')).toBe('last-fm-track')
        expect(genreSourceToken('Discogs')).toBe('discogs')
        expect(genreSourceToken('Estimate')).toBe('other')
        expect(genreSourceToken(null)).toBe('other')
    })

    it('shows a proposal until it was applied or dismissed in this tab', () => {
        const settled = new Map<string, GenreProposalState>([['b', 'dismissed']])

        expect(hasOpenProposal(item('a', 'Grunge'), settled)).toBe(true)
        expect(hasOpenProposal(item('b', 'Grunge'), settled)).toBe(false)
        expect(hasOpenProposal(item('c'), settled)).toBe(false)
    })

    it('applies the selected songs with an open proposal in the order of the selection', () => {
        const items = [item('a', 'Grunge'), item('b'), item('c', 'Rock'), item('d', 'Pop')]
        const settled = new Map<string, GenreProposalState>([['d', 'applied']])

        expect(proposalIds(items, ['c', 'b', 'a', 'd', 'x'], settled)).toEqual(['c', 'a'])
    })

    it('marks only the songs the server wrote as applied', () => {
        const settled = settleApplied(new Map([['a', 'dismissed']]), {
            appliedCount: 1,
            skippedCount: 1,
            tracks: [
                { trackId: 'b', outcome: 'Applied', genre: 'Grunge' },
                { trackId: 'c', outcome: 'NotWritable', genre: 'Rock' },
            ],
            reviews: [],
        })

        expect([...settled]).toEqual([
            ['a', 'dismissed'],
            ['b', 'applied'],
        ])
        expect(settleApplied(new Map(), undefined).size).toBe(0)
    })

    it('keeps the genres the server wrote per song', () => {
        const written = appliedGenres(new Map([['a', 'Pop']]), {
            appliedCount: 1,
            skippedCount: 1,
            tracks: [
                { trackId: 'b', outcome: 'Applied', genre: 'Grunge' },
                { trackId: 'c', outcome: 'NotWritable', genre: 'Rock' },
            ],
            reviews: [],
        })

        expect([...written]).toEqual([
            ['a', 'Pop'],
            ['b', 'Grunge'],
        ])
    })

    it('puts the songs the server answered with in place of the ones of the list', () => {
        const list = [item('a', 'Grunge'), item('b'), item('c', 'Rock')]
        const written = { ...item('a'), missingTags: [] }

        const next = replaceReviews(list, [written, item('unknown')])

        expect(next).toEqual([written, list[1], list[2]])
        expect(replaceReviews(list, undefined)).toEqual(list)
    })
})
