import { describe, expect, it } from 'vitest'
import type { Track } from '@/api/generated/schema'
import type { AutoplayEntry } from '../autoplay'
import type { Queue } from '../queue'
import {
    isSameStation,
    personalStation,
    plainStation,
    playingRadioOf,
    radioChoiceOf,
    radioExcluded,
    radioMaxTracks,
    radioPlayed,
    radioSkipped,
    stationKindName,
    stationOf,
} from '../radio'
import { fixture } from '@/api/__tests__/fixtures'

function track(id: string): Track {
    return fixture({ id, title: id })
}

function queueOf(ids: string[], index: number): Queue {
    return {
        items: ids.map((id) => ({ key: `k${id}`, track: track(id) })),
        index,
        shuffle: false,
        original: null,
    }
}

function entry(id: string): AutoplayEntry {
    return { key: `w${id}`, track: track(id) }
}

describe('radio', () => {
    it('counts the queue up to the current entry as played, the oldest first', () => {
        expect(radioPlayed(queueOf(['a', 'b', 'c', 'd'], 1))).toEqual(['a', 'b'])
        expect(radioPlayed(queueOf([], -1))).toEqual([])
    })

    it('excludes the songs after the current entry, the waiting and the removed ones', () => {
        const excluded = radioExcluded(
            queueOf(['a', 'b', 'c'], 0),
            [entry('w'), entry('b')],
            ['gone'],
        )

        expect(excluded).toEqual(['gone', 'c', 'w', 'b'])
    })

    it('sends at most the last songs of a long radio, each once', () => {
        const ids = Array.from({ length: radioMaxTracks + 10 }, (_, at) => `t${at}`)

        const played = radioPlayed(queueOf([...ids, 't0'], ids.length))

        expect(played).toHaveLength(radioMaxTracks)
        expect(played.at(-1)).toBe('t0')
        expect(played[0]).toBe('t11')
        expect(radioSkipped(['a', 'b', 'a'])).toEqual(['b', 'a'])
    })

    it('reads the radio of a message or saved state and writes it back', () => {
        expect(radioChoiceOf({ station: { kind: 'Genre', seedId: 'g' }, name: 'Rock' })).toEqual({
            station: { kind: 'Genre', seedId: 'g' },
            name: 'Rock',
        })
        expect(radioChoiceOf({ station: { kind: 'Personal', seedId: 'x' }, name: null })).toEqual({
            station: personalStation,
        })
        expect(radioChoiceOf({ station: { kind: 'Genre' }, name: 'Rock' })).toBeNull()
        expect(
            radioChoiceOf(fixture({ station: { kind: 'Unknown' as never, seedId: 'g' } })),
        ).toBeNull()
        expect(radioChoiceOf(null)).toBeNull()
        expect(radioChoiceOf(undefined)).toBeNull()

        expect(plainStation({ kind: 'Personal', seedId: 'x' })).toEqual({ kind: 'Personal' })
        expect(playingRadioOf({ station: stationOf('Track', 't') })).toEqual({
            station: { kind: 'Track', seedId: 't' },
            name: null,
        })
    })

    it('tells stations apart by kind and seed', () => {
        expect(isSameStation(personalStation, { kind: 'Personal' })).toBe(true)
        expect(isSameStation(stationOf('Genre', 'rock'), stationOf('Genre', 'rock'))).toBe(true)
        expect(isSameStation(stationOf('Genre', 'rock'), stationOf('Genre', 'pop'))).toBe(false)
        expect(isSameStation(stationOf('Artist', 'rock'), stationOf('Genre', 'rock'))).toBe(false)
        expect(isSameStation(null, personalStation)).toBe(false)
        expect(stationKindName(stationOf('Track', 's'))).toBe('track')
        expect(stationKindName(null)).toBeUndefined()
    })
})
