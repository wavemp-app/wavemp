// Logic of the editor of several songs in the review inbox: the selection in the order the admin
// chose the songs, the form with the fields the admin changed and the request with only those
// fields. The values the songs share or that differ, and what a change changes in how many songs,
// come from the server (PreviewTrackMetadataBatch).

import {
    type TrackMetadataBatchChanges,
    type TrackMetadataBatchField,
    type TrackMetadataSelection,
} from '@/api/generated/schema'
import type { SelectionMode } from '@/components/base/selection'
import type { ArtistEntry } from '@/library/artists'
import { normalizeText, parseMetadataNumber } from '@/library/metadata'

/** The selection: ids in the order the admin chose them, and the song a range starts at. */
export interface OrderedSelection {
    readonly ids: readonly string[]
    readonly anchor: string | undefined
}

export const emptyOrderedSelection: OrderedSelection = { ids: [], anchor: undefined }

/**
 * The selection after a click on a song of the list (order: the songs that can be selected, in
 * the order of the list). A plain click selects only the song, Ctrl or Cmd adds it at the end of
 * the selection or takes it out, Shift selects the songs from the anchor to the song in the order
 * of the list. Songs that cannot be selected change nothing.
 */
export function chooseInOrder(
    selection: OrderedSelection,
    order: readonly string[],
    id: string,
    mode: SelectionMode,
): OrderedSelection {
    if (!order.includes(id)) {
        return selection
    }

    if (mode === 'toggle') {
        return {
            ids: selection.ids.includes(id)
                ? selection.ids.filter((selected) => selected !== id)
                : [...selection.ids, id],
            anchor: id,
        }
    }

    if (mode === 'range' && selection.anchor !== undefined && order.includes(selection.anchor)) {
        const from = order.indexOf(selection.anchor)
        const to = order.indexOf(id)
        return {
            ids: order.slice(Math.min(from, to), Math.max(from, to) + 1),
            anchor: selection.anchor,
        }
    }

    return { ids: [id], anchor: id }
}

/** All songs that can be selected, in the order of the list. */
export function chooseAllInOrder(order: readonly string[]): OrderedSelection {
    return { ids: [...order], anchor: order[0] }
}

/** The selection without the songs that can no longer be selected; the order stays. */
export function pruneOrdered(
    selection: OrderedSelection,
    order: readonly string[],
): OrderedSelection {
    const open = new Set(order)
    const ids = selection.ids.filter((id) => open.has(id))
    const anchor =
        selection.anchor !== undefined && open.has(selection.anchor) ? selection.anchor : undefined
    return ids.length === selection.ids.length && anchor === selection.anchor
        ? selection
        : { ids, anchor }
}

/** The fields of the editor of several songs; the title is never changed for several songs. */
export type BatchField =
    'artists' | 'album' | 'albumArtists' | 'year' | 'discNumber' | 'genre' | 'mood'

export type BatchTextField = 'album' | 'genre' | 'mood'
export type BatchNumberField = 'year' | 'discNumber'
export type BatchArtistField = 'artists' | 'albumArtists'

export const batchTextFields: readonly BatchTextField[] = ['album', 'genre', 'mood']
export const batchNumberFields: readonly BatchNumberField[] = ['year', 'discNumber']

/** The values of the form: the texts as entered, the artists in their order. */
export type BatchForm = Record<BatchTextField | BatchNumberField, string> &
    Record<BatchArtistField, ArtistEntry[]>

export function emptyBatchForm(): BatchForm {
    return {
        artists: [],
        album: '',
        albumArtists: [],
        year: '',
        discNumber: '',
        genre: '',
        mood: '',
    }
}

/** data-field of each field in the theme API, the same as in the editor of one song. */
export const batchDataFields: Readonly<Record<BatchField, string>> = {
    artists: 'artist',
    album: 'album',
    albumArtists: 'album-artist',
    year: 'year',
    discNumber: 'disc',
    genre: 'genre',
    mood: 'mood',
}

/** The fields whose values differ between the songs. */
export function differentFields(values: TrackMetadataSelection): Set<BatchField> {
    const fields = Object.keys(batchDataFields) as BatchField[]
    return new Set(fields.filter((field) => values[field].state === 'Different'))
}

/** The form of the values of the songs: the shared values, empty where the songs differ. */
export function batchFormOf(values: TrackMetadataSelection): BatchForm {
    const same = (field: BatchField) => values[field].state === 'Same'
    const text = (field: BatchTextField) => (same(field) ? (values[field].value ?? '') : '')
    const number = (field: BatchNumberField) => {
        const value = same(field) ? values[field].value : null
        return value === null || value === undefined ? '' : String(value)
    }
    return {
        artists: same('artists')
            ? (values.artists.artists ?? [])
                  .filter((artist) => !!artist.name)
                  .map((artist) => ({ name: artist.name!, role: artist.role ?? 'Main' }))
            : [],
        album: text('album'),
        albumArtists: same('albumArtists')
            ? (values.albumArtists.names ?? []).map((name) => ({ name, role: 'Main' }))
            : [],
        year: number('year'),
        discNumber: number('discNumber'),
        genre: text('genre'),
        mood: text('mood'),
    }
}

/** The fields whose values cannot be sent: numbers that are no whole number in the limits. */
export function invalidBatchFields(
    form: BatchForm,
    touched: ReadonlySet<BatchField>,
): BatchNumberField[] {
    return batchNumberFields.filter(
        (field) => touched.has(field) && parseMetadataNumber(form[field]) === undefined,
    )
}

/**
 * The changes of the request: only the fields the admin changed, so every other field stays as it
 * is in each song. An empty field removes the value from all songs (null).
 */
export function batchChanges(
    form: BatchForm,
    touched: ReadonlySet<BatchField>,
): TrackMetadataBatchChanges {
    const changes: TrackMetadataBatchChanges = {}
    for (const field of batchTextFields) {
        if (touched.has(field)) {
            const value = normalizeText(form[field])
            changes[field] = value === '' ? null : value
        }
    }
    for (const field of batchNumberFields) {
        const value = parseMetadataNumber(form[field])
        if (touched.has(field) && value !== undefined) {
            changes[field] = value
        }
    }
    if (touched.has('artists')) {
        changes.artists = form.artists.map((entry) => ({
            name: normalizeText(entry.name),
            role: entry.role,
        }))
    }
    if (touched.has('albumArtists')) {
        changes.albumArtists = form.albumArtists.map((entry) => ({
            name: normalizeText(entry.name),
        }))
    }
    return changes
}

/** data-field and message key of each field of the summary of the changes. */
export const batchChangeLabels: Readonly<Record<TrackMetadataBatchField, string>> = {
    Artists: 'reviewBatch.changes.artists',
    Album: 'reviewBatch.changes.album',
    AlbumArtists: 'reviewBatch.changes.albumArtists',
    Year: 'reviewBatch.changes.year',
    TrackNumber: 'reviewBatch.changes.trackNumber',
    DiscNumber: 'reviewBatch.changes.discNumber',
    Genre: 'reviewBatch.changes.genre',
    Mood: 'reviewBatch.changes.mood',
    Cover: 'reviewBatch.changes.cover',
}

/** data-field of a field of the summary, the same as the fields of the editor. */
export const batchChangeDataFields: Readonly<Record<TrackMetadataBatchField, string>> = {
    Artists: 'artist',
    Album: 'album',
    AlbumArtists: 'album-artist',
    Year: 'year',
    TrackNumber: 'number',
    DiscNumber: 'disc',
    Genre: 'genre',
    Mood: 'mood',
    Cover: 'cover',
}

/** The picture as base64 for the cover of the request. */
export async function pictureToBase64(file: Blob): Promise<string> {
    const bytes = new Uint8Array(await file.arrayBuffer())
    const chunk = 0x8000
    let binary = ''
    for (let start = 0; start < bytes.length; start += chunk) {
        binary += String.fromCharCode(...bytes.subarray(start, start + chunk))
    }
    return btoa(binary)
}
