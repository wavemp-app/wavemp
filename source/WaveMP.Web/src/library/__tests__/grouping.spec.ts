import { describe, expect, it } from 'vitest'
import type { ListItemGroup, Track } from '@/api/generated/schema'
import { groupTracksAsList, groupTracksByDisc, groupTracksByListGroup } from '../grouping'
import { fixture } from '@/api/__tests__/fixtures'

const alpha = { id: 'alpha', name: 'Alpha Band' }
const beta = { id: 'beta', name: 'Beta Singer' }
const first = {
    id: 'first',
    title: 'First Album',
    artist: alpha,
    artists: [],
    isCompilation: false,
}
const hits = { id: 'hits', title: 'Hits', artist: null, artists: [], isCompilation: true }

function track(id: string, values: Partial<Track> = {}): Track {
    return fixture({ id, title: id, hasAudio: true, hasVideo: false, hasCover: false, ...values })
}

const firstGroup: ListItemGroup = {
    key: 'album:first',
    kind: 'Album',
    album: first,
    letter: 'A',
    hasCover: true,
}
const hitsGroup: ListItemGroup = {
    key: 'album:hits',
    kind: 'Album',
    album: hits,
    letter: '#',
    hasCover: false,
}
const betaGroup: ListItemGroup = fixture({
    key: 'artist:beta',
    kind: 'Artist',
    artist: beta,
    letter: 'B',
})

describe('groupTracksByListGroup', () => {
    it('puts consecutive tracks of one group of the server under one heading', () => {
        const groups = groupTracksByListGroup([
            track('one', { album: first, group: firstGroup, year: 2001, genre: 'Rock' }),
            track('two', { album: first, group: firstGroup }),
            track('hit', { album: hits, group: hitsGroup, year: 2005 }),
        ])

        expect(groups).toHaveLength(2)
        expect(groups[0]).toMatchObject({
            id: 'album:first',
            kind: 'album',
            albumId: 'first',
            title: 'First Album',
            artist: alpha,
            isCompilation: false,
            year: 2001,
            genre: 'Rock',
            cover: { kind: 'album', id: 'first', available: true },
        })
        expect(groups[0]?.tracks.map((item) => item.id)).toEqual(['one', 'two'])
        expect(groups[1]).toMatchObject({
            title: 'Hits',
            artist: null,
            isCompilation: true,
            cover: { kind: 'album', id: 'hits', available: false },
        })
    })

    it('shows an artist group with the artist and the cover of one of its tracks', () => {
        const groups = groupTracksByListGroup([
            track('clip', { artist: beta, group: betaGroup, hasVideo: true }),
            track('song', { artist: beta, group: betaGroup, hasCover: true }),
        ])

        expect(groups).toHaveLength(1)
        expect(groups[0]).toMatchObject({
            id: 'artist:beta',
            kind: 'artist',
            title: null,
            artist: beta,
            cover: { kind: 'track', id: 'song', available: true },
        })
    })

    it('takes letter, genre and year of their groups as the server gives them', () => {
        const letter = (key: string): ListItemGroup => ({
            key,
            kind: 'Letter',
            letter: key,
            hasCover: false,
        })
        const groups = groupTracksByListGroup([
            track('\ud83c\udfb5 Chillout', { group: letter('C') }),
            track('Celine', { group: letter('C') }),
            track('!!!', { group: letter('#') }),
            track('rock', {
                group: {
                    key: 'genre:1',
                    kind: 'Genre',
                    genre: { id: '1', name: 'Rock' },
                    hasCover: false,
                },
            }),
            track('old', {
                group: { key: 'year:1999', kind: 'Year', year: 1999, hasCover: false },
            }),
        ])

        expect(groups.map((group) => [group.id, group.kind, group.tracks.length])).toEqual([
            ['C', 'letter', 2],
            ['#', 'letter', 1],
            ['genre:1', 'genre', 1],
            ['year:1999', 'year', 1],
        ])
        expect(groups.map((group) => group.letter)).toEqual(['C', '#', undefined, undefined])
        expect(groups[2]).toMatchObject({ genreName: 'Rock', cover: null, genre: null })
        expect(groups[3]).toMatchObject({ year: 1999, cover: null })
    })

    it('tells what an unknown group misses after the sort order', () => {
        const unknown: ListItemGroup = fixture({ key: 'unknown', kind: 'Unknown', letter: '#' })

        expect(groupTracksByListGroup([track('loose', { group: unknown })])[0]).toMatchObject({
            kind: 'unknown',
            unknown: 'album',
        })
        expect(
            groupTracksByListGroup([track('loose', { group: unknown })], 0, 'genre')[0]?.unknown,
        ).toBe('genre')
    })

    it('shows a plain list while the tracks have no groups (a sort order without groups)', () => {
        const groups = groupTracksByListGroup([track('one', { album: first }), track('two')], 7)

        expect(groups).toHaveLength(1)
        expect(groups[0]).toMatchObject({ id: 'list', untitled: true, position: 7 })
    })

    it('gives every group the position of its first track in the whole list', () => {
        const tracks = [
            track('one', { group: firstGroup }),
            track('two', { group: firstGroup }),
            track('hit', { group: hitsGroup }),
        ]

        expect(groupTracksByListGroup(tracks).map((group) => group.position)).toEqual([0, 2])
        expect(groupTracksByListGroup(tracks, 4200).map((group) => group.position)).toEqual([
            4200, 4202,
        ])
    })

    it('computes no group of its own: the keys of the server decide', () => {
        const groups = groupTracksByListGroup([
            track('one', { album: first, group: betaGroup }),
            track('two', { album: hits, group: betaGroup }),
        ])

        expect(groups.map((group) => group.id)).toEqual(['artist:beta'])
    })
})

describe('groupTracksByDisc', () => {
    it('keeps one group with the album title for a single disc', () => {
        const groups = groupTracksByDisc([track('one', { discNumber: 1 }), track('two')], 'Album')

        expect(groups).toHaveLength(1)
        expect(groups[0]).toMatchObject({ id: 'album', title: 'Album', position: 0 })
        expect(groups[0]?.disc).toBeUndefined()
    })

    it('makes one group per disc from two discs on', () => {
        const groups = groupTracksByDisc(
            [
                track('a', { discNumber: 2 }),
                track('b', { discNumber: 1 }),
                track('c', { discNumber: 2 }),
            ],
            'Album',
        )

        expect(groups.map((group) => [group.disc, group.tracks.map((item) => item.id)])).toEqual([
            [1, ['b']],
            [2, ['a', 'c']],
        ])
        expect(groups.map((group) => group.position)).toEqual([0, 1])
    })

    it('gives every disc the artist and the compilation flag of the album', () => {
        const tracks = [track('a', { discNumber: 1 }), track('b', { discNumber: 2 })]

        expect(
            groupTracksByDisc(tracks, 'Hits', hits).map((group) => [
                group.artist,
                group.isCompilation,
            ]),
        ).toEqual([
            [null, true],
            [null, true],
        ])
        expect(groupTracksByDisc(tracks.slice(0, 1), 'First Album', first)[0]).toMatchObject({
            artist: alpha,
            isCompilation: false,
        })
        expect(groupTracksByDisc(tracks, 'Album')[0]).toMatchObject({
            artist: null,
            isCompilation: false,
        })
    })
})

describe('groupTracksAsList', () => {
    it('puts all tracks into one group without title, cover and details, in their order', () => {
        const tracks = [
            track('two', { album: first, artist: alpha, year: 2001, genre: 'Rock' }),
            track('hit', { album: hits, artist: beta, hasCover: true }),
            track('loose', { artist: beta }),
            track('one', { album: first, artist: alpha }),
        ]

        const groups = groupTracksAsList(tracks)

        expect(groups).toHaveLength(1)
        expect(groups[0]).toMatchObject({
            id: 'list',
            title: null,
            untitled: true,
            artist: null,
            isCompilation: false,
            year: null,
            genre: null,
            cover: null,
        })
        expect(groups[0]?.albumId).toBeUndefined()
        expect(groups[0]?.tracks.map((item) => item.id)).toEqual(['two', 'hit', 'loose', 'one'])
        expect(groups[0]?.position).toBe(0)
        expect(groupTracksAsList(tracks, 300)[0]?.position).toBe(300)
    })

    it('keeps growing with the pages of a long list in one group', () => {
        const page = (start: number) =>
            Array.from({ length: 100 }, (_, index) =>
                track(`song-${start + index}`, {
                    album: {
                        ...first,
                        id: `album-${Math.floor((start + index) / 10)}`,
                        artists: [],
                    },
                }),
            )

        const loaded = [...page(0), ...page(100)]
        const groups = groupTracksAsList(loaded)

        expect(groups).toHaveLength(1)
        expect(groups[0]?.tracks).toHaveLength(200)
        expect(groups[0]?.tracks[150]?.id).toBe('song-150')
    })

    it('has no group for an empty list', () => {
        expect(groupTracksAsList([])).toEqual([])
    })

    it('is never untitled when grouped by the server or by disc', () => {
        const tracks = [track('one', { album: first, artist: alpha, group: firstGroup })]

        expect(groupTracksByListGroup(tracks)[0]?.untitled).toBeUndefined()
        expect(groupTracksByDisc(tracks, 'First Album')[0]?.untitled).toBeUndefined()
    })
})
