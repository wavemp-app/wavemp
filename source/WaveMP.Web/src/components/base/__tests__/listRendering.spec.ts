import { describe, expect, it } from 'vitest'
import {
    keepUnchangedGroups,
    listChunkTarget,
    maxListBudget,
    minListBudget,
    nextListBudget,
    nextListChunk,
    rowKey,
} from '../listRendering'

const keys = (...names: string[]) => names

describe('drawing a list over several frames', () => {
    it('draws a new list from its top', () => {
        expect(nextListChunk(keys('a', 'b', 'c', 'd'), new Set(), 2)).toEqual({
            keys: ['a', 'b'],
            above: false,
        })
    })

    it('draws the rows appended after the drawn ones in their order', () => {
        expect(nextListChunk(keys('a', 'b', 'c', 'd', 'e'), new Set(['a', 'b']), 2)).toEqual({
            keys: ['c', 'd'],
            above: false,
        })
    })

    it('draws rows inserted above the drawn ones first, the nearest first', () => {
        expect(nextListChunk(keys('x', 'y', 'z', 'a', 'b', 'c'), new Set(['a', 'b']), 2)).toEqual({
            keys: ['y', 'z'],
            above: true,
        })
        expect(nextListChunk(keys('x', 'a', 'b'), new Set(['a', 'b']), 5)).toEqual({
            keys: ['x'],
            above: true,
        })
    })

    it('has nothing to draw when every row is drawn', () => {
        expect(nextListChunk(keys('a', 'b'), new Set(['a', 'b']), 10).keys).toEqual([])
    })

    it('draws at least one row per chunk', () => {
        expect(nextListChunk(keys('a', 'b'), new Set(), 0).keys).toEqual(['a'])
    })

    it('sizes the next chunk to the time of the frame of the last one', () => {
        expect(nextListBudget(25, 25, listChunkTarget)).toBe(25)
        expect(nextListBudget(25, 25, listChunkTarget * 2)).toBe(12)
        expect(nextListBudget(25, 20, (listChunkTarget * 4) / 5)).toBe(25)
    })

    it('grows the chunks by half at most, since a short frame may have waited for the screen', () => {
        expect(nextListBudget(25, 20, listChunkTarget / 4)).toBe(30)
        expect(nextListBudget(25, 2, 1)).toBe(minListBudget)
    })

    it('keeps the chunks within their bounds', () => {
        expect(nextListBudget(25, 25, 10_000)).toBe(minListBudget)
        expect(nextListBudget(25, 50, 0.1)).toBe(maxListBudget)
        expect(nextListBudget(25, 0, 10)).toBe(25)
    })

    it('tells rows of different groups apart', () => {
        expect(rowKey('album:1', 'track')).not.toBe(rowKey('album:2', 'track'))
    })

    it('keeps the objects of groups that did not change', () => {
        const first = [
            { id: 'a', rows: 1 },
            { id: 'b', rows: 2 },
        ]
        const equal = (before: { rows: number }, after: { rows: number }) =>
            before.rows === after.rows
        const one = keepUnchangedGroups(new Map(), first, equal)
        expect(one.groups).toEqual(first)

        const second = [
            { id: 'a', rows: 1 },
            { id: 'b', rows: 3 },
            { id: 'c', rows: 1 },
        ]
        const two = keepUnchangedGroups(one.byId, second, equal)
        expect(two.groups[0]).toBe(first[0])
        expect(two.groups[1]).toBe(second[1])
        expect(two.groups[2]).toBe(second[2])
        expect(two.byId.get('b')).toBe(second[1])
    })
})
