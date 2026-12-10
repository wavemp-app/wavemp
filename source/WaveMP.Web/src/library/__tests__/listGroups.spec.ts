import { describe, expect, it } from 'vitest'
import type { ListItemGroup } from '@/api/generated/schema'
import { groupKindOf, groupRuns, otherGroupLetter } from '../listGroups'

interface Item {
    readonly name: string
    readonly group?: ListItemGroup | null
}

const letter = (key: string): ListItemGroup => ({
    key,
    kind: 'Letter',
    letter: key,
    hasCover: false,
})

describe('groupRuns', () => {
    it('puts consecutive entries with the same key of the server under one group', () => {
        const items: Item[] = [
            { name: '\ud83c\udfb5 Chillout', group: letter('C') },
            { name: 'Celine', group: letter('C') },
            { name: '(Dance)', group: letter('D') },
            { name: '2Pac', group: letter('2') },
            { name: '\u0416anna', group: letter('\u0416') },
            { name: '!!!', group: letter(otherGroupLetter) },
            { name: '\u2605\u2605', group: letter(otherGroupLetter) },
        ]

        const runs = groupRuns(items, (item) => item.group)

        expect(runs?.map((run) => [run.id, run.position, run.items.length])).toEqual([
            ['C', 0, 2],
            ['D', 2, 1],
            ['2', 3, 1],
            ['\u0416', 4, 1],
            ['#', 5, 2],
        ])
        expect(runs?.[0]?.group).toBe(items[0]?.group)
    })

    it('counts the positions from the start of a window of the list', () => {
        const runs = groupRuns(
            [
                { name: 'a', group: letter('A') },
                { name: 'b', group: letter('B') },
            ],
            (item) => item.group,
            300,
        )

        expect(runs?.map((run) => run.position)).toEqual([300, 301])
    })

    it('computes no group of its own from the names', () => {
        const runs = groupRuns(
            [
                { name: 'Alpha', group: letter('Z') },
                { name: 'Beta', group: letter('Z') },
            ],
            (item) => item.group,
        )

        expect(runs?.map((run) => run.id)).toEqual(['Z'])
    })

    it('gives no groups while an entry has none (a sort order without groups)', () => {
        expect(groupRuns([{ name: 'a', group: letter('A') }, { name: 'b' }], (i) => i.group)).toBe(
            undefined,
        )
        expect(groupRuns([{ name: 'a', group: null }], (item) => item.group)).toBe(undefined)
        expect(groupRuns<Item>([], (item) => item.group)).toEqual([])
    })
})

describe('groupKindOf', () => {
    it('maps the kinds of the API and treats an unknown kind as unknown', () => {
        expect(groupKindOf('Album')).toBe('album')
        expect(groupKindOf('Genre')).toBe('genre')
        expect(groupKindOf('Letter')).toBe('letter')
        expect(groupKindOf(undefined)).toBe('unknown')
        expect(groupKindOf('Other' as never)).toBe('unknown')
    })
})
