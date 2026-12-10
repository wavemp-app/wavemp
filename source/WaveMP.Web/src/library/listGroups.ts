// The groups of the library lists as the server forms them. The server sorts and groups every list
// with one and the same key: each entry of a page carries its group (key, kind, letter, album,
// artist, genre or year), and the group endpoints return the groups of the whole list. The app
// only shows them: it puts the loaded entries of one group under one heading and computes no sort
// keys, letters or groups of its own. Pure functions only; the views translate the texts.

import type { ListGroupKind, ListItemGroup } from '@/api/generated/schema'

/** The group of the names without any letter or digit; always the last group of a list. */
export const otherGroupLetter = '#'

/** What the entries of a group have in common (data-kind of the group parts). */
export type GroupKind = 'album' | 'artist' | 'genre' | 'year' | 'letter' | 'unknown'

/**
 * What an "unknown" group is unknown for: the album (songs without album and artist), the artist,
 * the genre or the year. It follows from the sort order of the list.
 */
export type UnknownGroupKind = 'album' | 'artist' | 'genre' | 'year'

const kinds: Readonly<Record<ListGroupKind, GroupKind>> = {
    Album: 'album',
    Artist: 'artist',
    Genre: 'genre',
    Year: 'year',
    Letter: 'letter',
    Unknown: 'unknown',
}

/** The kind of a group of the API; unknown for a kind this app does not know yet. */
export function groupKindOf(kind: ListGroupKind | null | undefined): GroupKind {
    return (kind && kinds[kind]) || 'unknown'
}

/** Entries of one group that follow each other in the loaded part of a list. */
export interface GroupRun<T> {
    /** The key of the group, unique in the list. */
    readonly id: string
    /** The group as the server describes it (of the first entry of the run). */
    readonly group: ListItemGroup
    /** Position of the first entry of the run in the whole list (0-based). */
    readonly position: number
    readonly items: readonly T[]
}

/**
 * The entries under their groups: consecutive entries with the same group key stand under one
 * heading. undefined when an entry has no group, so the list is shown without groups (a sort
 * order without groups). start is the position of the first entry in the whole list, when the
 * entries are a window of it.
 */
export function groupRuns<T>(
    items: readonly T[],
    groupOf: (item: T) => ListItemGroup | null | undefined,
    start = 0,
): GroupRun<T>[] | undefined {
    const runs: { id: string; group: ListItemGroup; position: number; items: T[] }[] = []
    for (const [index, item] of items.entries()) {
        const group = groupOf(item)
        if (!group?.key) {
            return undefined
        }

        const last = runs[runs.length - 1]
        if (last && last.id === group.key) {
            last.items.push(item)
        } else {
            runs.push({ id: group.key, group, position: start + index, items: [item] })
        }
    }

    return runs
}
