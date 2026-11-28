import { describe, expect, it } from 'vitest'
import { genreChipLimit, genreChipsOf } from '../genreChips'

describe('genreChipsOf', () => {
    it('keeps the order of the API, most songs first', () => {
        const chips = genreChipsOf([
            { name: 'Rock', trackCount: 30 },
            { name: 'Jazz', trackCount: 12 },
            { name: 'Ambient', trackCount: 3 },
        ])

        expect(chips.map((genre) => genre.name)).toEqual(['Rock', 'Jazz', 'Ambient'])
    })

    it('leaves out genres without a name and names that repeat in another case', () => {
        const chips = genreChipsOf([
            { name: 'Pop' },
            { name: '  ' },
            { name: null },
            { name: 'pop' },
            { name: 'Électro' },
        ])

        expect(chips.map((genre) => genre.name)).toEqual(['Pop', 'Électro'])
    })

    it('offers at most the limit of chips', () => {
        const genres = Array.from({ length: genreChipLimit + 5 }, (_, index) => ({
            name: `Genre ${index}`,
        }))

        expect(genreChipsOf(genres)).toHaveLength(genreChipLimit)
        expect(genreChipsOf([])).toEqual([])
    })
})
