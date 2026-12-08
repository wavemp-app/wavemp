import { describe, expect, it } from 'vitest'
import type { LibrarySong, WantedTrack } from '@/api/generated/models'
import {
    comparisonOf,
    isWantedSort,
    isWantedState,
    nameKey,
    wantedStateOf,
    wishGroupsOf,
} from '../presentation'

const wanted: WantedTrack = {
    id: 'wanted-1',
    title: 'Blood In The Cut',
    artist: 'K Flay',
    album: 'Solutions',
    durationMilliseconds: 215_000,
    possibleMatches: [],
}

function seconds(milliseconds: number): string {
    return `${Math.round(milliseconds / 1000)}s`
}

describe('wanted songs', () => {
    it('compares names like the server: without case, accents and punctuation', () => {
        expect(nameKey('K.Flay')).toBe('kflay')
        expect(nameKey('K/DA')).toBe('kda')
        expect(nameKey('Grüße aus Köln!')).toBe('grußeauskoln')
        expect(nameKey('Ärzte')).toBe('arzte')
        expect(nameKey(null)).toBe('')
    })

    it('marks each field of a possible match as the same, different or unknown', () => {
        const song: LibrarySong = {
            id: 'track-1',
            title: 'Blood in the Cut (Live)',
            artists: ['Other', 'K.Flay'],
            album: null,
            durationMilliseconds: 217_500,
        }

        expect(comparisonOf(wanted, song, seconds)).toEqual([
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
        expect(
            comparisonOf(wanted, { ...song, durationMilliseconds: 219_000 }, seconds)[3]!.state,
        ).toBe('different')
        expect(comparisonOf({ ...wanted, artist: null }, song, seconds)[1]!.state).toBe('unknown')
    })

    it('groups the wishes by profile without the same playlist twice', () => {
        expect(
            wishGroupsOf([
                { userId: 'u1', userName: 'Anna', playlistId: 'p1', playlistName: 'Mix' },
                { userId: 'u2', userName: 'Ben', playlistId: 'p2', playlistName: 'Road' },
                { userId: 'u1', userName: 'Anna', playlistId: 'p3', playlistName: 'Car' },
                { userId: 'u1', userName: 'Anna', playlistId: 'p1', playlistName: 'Mix' },
            ]),
        ).toEqual([
            {
                userId: 'u1',
                userName: 'Anna',
                playlists: [
                    { id: 'p1', name: 'Mix' },
                    { id: 'p3', name: 'Car' },
                ],
            },
            { userId: 'u2', userName: 'Ben', playlists: [{ id: 'p2', name: 'Road' }] },
        ])
        expect(wishGroupsOf(undefined)).toEqual([])
    })

    it('tells the state of a song and accepts only known filters', () => {
        expect(wantedStateOf(wanted)).toEqual(['wanted'])
        expect(
            wantedStateOf({
                ...wanted,
                declinedAt: new Date(),
                possibleMatches: [{ score: 80, track: { id: 't' } }],
            }),
        ).toEqual(['declined', 'possible-match'])
        expect(isWantedState('PossibleMatches')).toBe(true)
        expect(isWantedState('All')).toBe(false)
        expect(isWantedSort('Wishes')).toBe(true)
        expect(isWantedSort('Album')).toBe(false)
    })
})
