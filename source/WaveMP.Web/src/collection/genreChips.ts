// The chips of the home page: the largest genres and moods of the library as shortcuts to their
// pages. Pure functions only; src/components/collection/GenreChips.vue and MoodChips.vue load and
// show them.

import type { Genre, Mood } from '@/api/generated/schema'

/** How many genres the row offers at most: the largest ones, by their number of songs. */
export const genreChipLimit = 12

/** How many moods the row offers at most: the largest ones, by their number of songs. */
export const moodChipLimit = 12

/** An entry of a chip row: a genre or a mood, found by its name. */
export interface NamedChip {
    readonly name?: string | null
}

/**
 * The entries to show as chips, in the order of the API (most songs first): only entries with a
 * name, each name once (the API joins entries that differ in case, a page may still repeat one
 * after a change of the library) and at most limit of them.
 */
export function namedChipsOf<T extends NamedChip>(items: readonly T[], limit: number): T[] {
    const seen = new Set<string>()
    const chips: T[] = []
    for (const item of items) {
        const name = item.name?.trim()
        if (!name || seen.has(name.toLocaleLowerCase())) {
            continue
        }

        seen.add(name.toLocaleLowerCase())
        chips.push(item)
        if (chips.length === limit) {
            break
        }
    }

    return chips
}

/** The genres to show as chips (see namedChipsOf). */
export function genreChipsOf(genres: readonly Genre[]): Genre[] {
    return namedChipsOf(genres, genreChipLimit)
}

/** The moods to show as chips (see namedChipsOf). */
export function moodChipsOf(moods: readonly Mood[]): Mood[] {
    return namedChipsOf(moods, moodChipLimit)
}
