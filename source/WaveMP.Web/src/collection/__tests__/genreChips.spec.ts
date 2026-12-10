import { describe, expect, it } from 'vitest'
import type { Genre, Mood } from '@/api/generated/schema'
import {
    genreChipLimit,
    genreChipsOf,
    moodChipLimit,
    moodChipsOf,
    namedChipsOf,
} from '../genreChips'
import { fixture } from '@/api/__tests__/fixtures'

describe('genreChipsOf', () => {
    it('keeps the order of the API, most songs first', () => {
        const chips = genreChipsOf([
            fixture({ name: 'Rock', trackCount: 30 }),
            fixture({ name: 'Jazz', trackCount: 12 }),
            fixture({ name: 'Ambient', trackCount: 3 }),
        ])

        expect(chips.map((genre) => genre.name)).toEqual(['Rock', 'Jazz', 'Ambient'])
    })

    it('leaves out genres without a name and names that repeat in another case', () => {
        const chips = genreChipsOf([
            fixture({ name: 'Pop' }),
            fixture({ name: '  ' }),
            fixture({ name: 'pop' }),
            fixture({ name: 'Électro' }),
        ])

        expect(chips.map((genre) => genre.name)).toEqual(['Pop', 'Électro'])
    })

    it('offers at most the limit of chips', () => {
        const genres = Array.from({ length: genreChipLimit + 5 }, (_, index): Genre =>
            fixture({ name: `Genre ${index}` }),
        )

        expect(genreChipsOf(genres)).toHaveLength(genreChipLimit)
        expect(genreChipsOf([])).toEqual([])
    })
})

describe('moodChipsOf', () => {
    it('keeps the order of the API and leaves out empty and repeated names', () => {
        const chips = moodChipsOf([
            fixture({ name: 'Happy', trackCount: 9 }),
            fixture({ name: '' }),
            fixture({ name: 'HAPPY' }),
            fixture({ name: 'Träumerisch', trackCount: 2 }),
        ])

        expect(chips.map((mood) => mood.name)).toEqual(['Happy', 'Träumerisch'])
    })

    it('offers at most the limit of chips', () => {
        const moods = Array.from({ length: moodChipLimit + 1 }, (_, index): Mood =>
            fixture({ name: `Mood ${index}` }),
        )

        expect(moodChipsOf(moods)).toHaveLength(moodChipLimit)
        expect(namedChipsOf(moods, 2).map((mood) => mood.name)).toEqual(['Mood 0', 'Mood 1'])
    })
})
