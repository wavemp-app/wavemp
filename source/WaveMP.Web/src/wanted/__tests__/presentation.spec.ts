import { describe, expect, it } from 'vitest'
import type { WantedTrack, WantedTrackPossibleMatch } from '@/api/generated/schema'
import { comparisonOf, isWantedSort, isWantedState, wantedStateOf } from '../presentation'
import { fixture } from '@/api/__tests__/fixtures'

const wanted: WantedTrack = fixture({
    id: 'wanted-1',
    title: 'Blood In The Cut',
    artist: 'K Flay',
    album: 'Solutions',
    durationMilliseconds: 215_000,
    possibleMatches: [],
})

function seconds(milliseconds: number): string {
    return `${Math.round(milliseconds / 1000)}s`
}

describe('wanted songs', () => {
    it('shows each field of a possible match with the state of the server', () => {
        const match: WantedTrackPossibleMatch = fixture({
            score: 80,
            track: {
                id: 'track-1',
                title: 'Blood in the Cut (Live)',
                artists: ['Other', 'K.Flay'],
                album: null,
                durationMilliseconds: 217_500,
                hasAudio: true,
            },
            comparison: { title: 'Different', artist: 'Same', album: 'Unknown', duration: 'Same' },
        })

        expect(comparisonOf(wanted, match, seconds)).toEqual([
            {
                field: 'title',
                wanted: 'Blood In The Cut',
                library: 'Blood in the Cut (Live)',
                state: 'different',
            },
            { field: 'artist', wanted: 'K Flay', library: 'Other, K.Flay', state: 'same' },
            { field: 'album', wanted: 'Solutions', library: null, state: 'unknown' },
            { field: 'duration', wanted: '215s', library: '218s', state: 'same' },
        ])
    })

    it('shows a field the server did not compare as unknown', () => {
        const match: WantedTrackPossibleMatch = fixture({
            score: 80,
            track: fixture({ id: 'track-1', title: 'X' }),
        })

        expect(comparisonOf(wanted, match, seconds).map((row) => row.state)).toEqual([
            'unknown',
            'unknown',
            'unknown',
            'unknown',
        ])
    })

    it('tells the state of a song and accepts only known filters', () => {
        expect(wantedStateOf(wanted)).toEqual(['wanted'])
        expect(
            wantedStateOf({
                ...wanted,
                declinedAt: new Date().toISOString(),
                possibleMatches: [fixture({ score: 80, track: fixture({ id: 't' }) })],
            }),
        ).toEqual(['declined', 'possible-match'])
        expect(isWantedState('PossibleMatches')).toBe(true)
        expect(isWantedState('All')).toBe(false)
        expect(isWantedSort('Wishes')).toBe(true)
        expect(isWantedSort('Album')).toBe(false)
    })
})
