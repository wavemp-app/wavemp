import { describe, expect, it } from 'vitest'
import type { ListGroup, Track } from '@/api/generated/schema'
import { groupTracksByDisc } from '../grouping'
import {
    discOverviewGroups,
    gridMove,
    groupIndexAt,
    letterBarMinimum,
    overviewLetters,
    showsLetterBar,
    overviewGroups,
    type OverviewGroup,
} from '../groupOverview'
import { fixture } from '@/api/__tests__/fixtures'

const album = { id: 'album-1', title: 'Blue', artist: { id: 'artist-1', name: 'Band' } }

describe('overviewGroups', () => {
    it('takes the groups of the server as they are, with their kind and letter', () => {
        const groups: ListGroup[] = [
            {
                key: 'album:album-1',
                kind: 'Album',
                position: 0,
                count: 12,
                album: fixture(album),
                hasCover: true,
                letter: 'B',
            },
            {
                key: 'artist:artist-2',
                kind: 'Artist',
                position: 12,
                count: 3,
                artist: { id: 'artist-2', name: 'Solo' },
                letter: 'S',
                hasCover: false,
            },
            {
                key: 'unknown',
                kind: 'Unknown',
                position: 15,
                count: 1,
                letter: '#',
                hasCover: false,
            },
        ]

        expect(overviewGroups(groups, 'album')).toEqual([
            {
                id: 'group-0-0',
                kind: 'album',
                position: 0,
                count: 12,
                album,
                hasCover: true,
                letter: 'B',
            },
            {
                id: 'group-12-1',
                kind: 'artist',
                position: 12,
                count: 3,
                artist: { id: 'artist-2', name: 'Solo' },
                letter: 'S',
            },
            {
                id: 'group-15-2',
                kind: 'unknown',
                unknown: 'album',
                position: 15,
                count: 1,
                letter: '#',
            },
        ])
    })

    it('makes genres, letters and years, and names what an unknown group misses', () => {
        const groups: ListGroup[] = [
            {
                key: 'genre:g',
                kind: 'Genre',
                position: 0,
                count: 2,
                genre: { id: 'g', name: 'Pop' },
                hasCover: false,
            },
            { key: 'C', kind: 'Letter', position: 2, count: 4, letter: 'C', hasCover: false },
            { key: 'year:1999', kind: 'Year', position: 6, count: 1, year: 1999, hasCover: false },
            { key: 'unknown', kind: 'Unknown', position: 7, count: 5, hasCover: false },
        ]

        const byGenre = overviewGroups(groups, 'genre')
        expect(byGenre.map((group) => [group.kind, group.position, group.count])).toEqual([
            ['genre', 0, 2],
            ['letter', 2, 4],
            ['year', 6, 1],
            ['unknown', 7, 5],
        ])
        expect(byGenre[0]?.genre?.name).toBe('Pop')
        expect(byGenre[1]?.letter).toBe('C')
        expect(byGenre[2]?.year).toBe(1999)
        expect(byGenre[3]?.unknown).toBe('genre')
        expect(overviewGroups(groups, 'year')[3]?.unknown).toBe('year')
    })
})

describe('discOverviewGroups', () => {
    it('makes one group per disc with its position and number of songs', () => {
        const tracks = [
            { id: 'a', discNumber: 1 },
            { id: 'b', discNumber: 2 },
            { id: 'c', discNumber: 1 },
            { id: 'd', discNumber: 2 },
            { id: 'e', discNumber: 2 },
        ].map((track) => fixture<Track>(track))

        expect(
            discOverviewGroups(groupTracksByDisc(tracks, 'Album')).map((group) => [
                group.kind,
                group.disc,
                group.position,
                group.count,
            ]),
        ).toEqual([
            ['disc', 1, 0, 2],
            ['disc', 2, 2, 3],
        ])
    })
})

function groupsAt(...ranges: [number, number][]): OverviewGroup[] {
    return ranges.map(([position, count], index) => ({
        id: `g${index}`,
        kind: 'letter',
        position,
        count,
    }))
}

describe('groupIndexAt', () => {
    it('finds the group whose entries contain the position', () => {
        const groups = groupsAt([0, 3], [3, 1], [4, 10], [14, 2])
        expect(groupIndexAt(groups, 0)).toBe(0)
        expect(groupIndexAt(groups, 2)).toBe(0)
        expect(groupIndexAt(groups, 3)).toBe(1)
        expect(groupIndexAt(groups, 9)).toBe(2)
        expect(groupIndexAt(groups, 15)).toBe(3)
    })

    it('finds nothing outside the groups or without a position', () => {
        const groups = groupsAt([0, 3], [3, 1])
        expect(groupIndexAt(groups, 4)).toBe(-1)
        expect(groupIndexAt(groups, undefined)).toBe(-1)
        expect(groupIndexAt([], 0)).toBe(-1)
    })

    it('stays fast for thousands of groups', () => {
        const groups = groupsAt(
            ...Array.from({ length: 5000 }, (_, i): [number, number] => [i * 3, 3]),
        )
        expect(groupIndexAt(groups, 14_999)).toBe(4999)
        expect(groupIndexAt(groups, 7_500)).toBe(2500)
    })
})

function lettered(count: number, letters: string): OverviewGroup[] {
    return Array.from({ length: count }, (_, index) => ({
        id: `g${index}`,
        kind: 'album',
        position: index,
        count: 1,
        letter: letters[index % letters.length],
    }))
}

describe('showsLetterBar', () => {
    it('needs 30 groups with at least two letters', () => {
        expect(letterBarMinimum).toBe(30)
        expect(showsLetterBar(lettered(29, 'AB'))).toBe(false)
        expect(showsLetterBar(lettered(30, 'AB'))).toBe(true)
        expect(showsLetterBar(lettered(30, 'A'))).toBe(false)
        expect(
            showsLetterBar(groupsAt(...Array.from({ length: 40 }, (): [number, number] => [0, 1]))),
        ).toBe(false)
    })
})

describe('overviewLetters', () => {
    it('lists the letters of the groups once each, in their order, with the first group', () => {
        const groups = lettered(8, '2AACCZ##')
        const letters = overviewLetters(groups)

        expect(letters).toEqual([
            { letter: '2', index: 0 },
            { letter: 'A', index: 1 },
            { letter: 'C', index: 3 },
            { letter: 'Z', index: 5 },
            { letter: '#', index: 6 },
        ])
    })

    it('shows the letters of other scripts as the server gives them', () => {
        const letters = overviewLetters(lettered(3, 'A\u0416#'))

        expect(letters.map((entry) => entry.letter)).toEqual(['A', '\u0416', '#'])
    })

    it('skips groups without a letter', () => {
        const groups = groupsAt([0, 1], [1, 1])

        expect(overviewLetters(groups)).toEqual([])
    })
})

describe('gridMove', () => {
    const layout = { count: 10, columns: 3, rows: 2 }

    it('moves by tiles and rows with the arrow keys and stays at the edges', () => {
        expect(gridMove('ArrowRight', 4, layout)).toBe(5)
        expect(gridMove('ArrowLeft', 4, layout)).toBe(3)
        expect(gridMove('ArrowDown', 4, layout)).toBe(7)
        expect(gridMove('ArrowUp', 4, layout)).toBe(1)
        expect(gridMove('ArrowLeft', 0, layout)).toBe(0)
        expect(gridMove('ArrowRight', 9, layout)).toBe(9)
        expect(gridMove('ArrowUp', 1, layout)).toBe(1)
        // Below the tile 8 there is none: it stays.
        expect(gridMove('ArrowDown', 8, layout)).toBe(8)
    })

    it('moves to the ends and by the rows in view', () => {
        expect(gridMove('Home', 5, layout)).toBe(0)
        expect(gridMove('End', 5, layout)).toBe(9)
        expect(gridMove('PageDown', 1, layout)).toBe(7)
        expect(gridMove('PageDown', 7, layout)).toBe(9)
        expect(gridMove('PageUp', 8, layout)).toBe(2)
        expect(gridMove('PageUp', 2, layout)).toBe(0)
    })

    it('ignores other keys and empty grids', () => {
        expect(gridMove('Enter', 1, layout)).toBeNull()
        expect(gridMove('ArrowDown', 0, { count: 0, columns: 1, rows: 1 })).toBeNull()
    })
})
