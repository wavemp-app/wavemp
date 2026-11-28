// The genre chips of the home page: the largest genres of the library as shortcuts to their pages.
// Pure functions only; src/components/collection/GenreChips.vue loads and shows them.

import type { Genre } from '@/api/generated/models'

/** How many genres the row offers at most: the largest ones, by their number of songs. */
export const genreChipLimit = 12

/**
 * The genres to show as chips, in the order of the API (most songs first): only genres with a
 * name, each name once (the API joins genres that differ in case, a page may still repeat one
 * after a change of the library) and at most genreChipLimit of them.
 */
export function genreChipsOf(genres: readonly Genre[]): Genre[] {
    const seen = new Set<string>()
    const chips: Genre[] = []
    for (const genre of genres) {
        const name = genre.name?.trim()
        if (!name || seen.has(name.toLocaleLowerCase())) {
            continue
        }

        seen.add(name.toLocaleLowerCase())
        chips.push(genre)
        if (chips.length === genreChipLimit) {
            break
        }
    }

    return chips
}
