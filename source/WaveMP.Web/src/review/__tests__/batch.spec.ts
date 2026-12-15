import { describe, expect, it } from 'vitest'
import type { TrackMetadataSelection } from '@/api/generated/schema'
import {
    batchChanges,
    batchFormOf,
    chooseAllInOrder,
    chooseInOrder,
    differentFields,
    emptyBatchForm,
    emptyOrderedSelection,
    invalidBatchFields,
    pictureToBase64,
    pruneOrdered,
    type BatchField,
} from '../batch'

const order = ['a', 'b', 'c', 'd']

describe('selection in order', () => {
    it('selects a song alone with a plain click', () => {
        const selection = chooseInOrder({ ids: ['a', 'b'], anchor: 'a' }, order, 'c', 'only')

        expect(selection).toEqual({ ids: ['c'], anchor: 'c' })
    })

    it('adds songs at the end in the order they are chosen and takes them out again', () => {
        let selection = chooseInOrder(emptyOrderedSelection, order, 'c', 'toggle')
        selection = chooseInOrder(selection, order, 'a', 'toggle')
        selection = chooseInOrder(selection, order, 'd', 'toggle')

        expect(selection.ids).toEqual(['c', 'a', 'd'])
        expect(chooseInOrder(selection, order, 'a', 'toggle').ids).toEqual(['c', 'd'])
    })

    it('selects a range in the order of the list, whichever way it goes', () => {
        const start = chooseInOrder(emptyOrderedSelection, order, 'd', 'only')

        expect(chooseInOrder(start, order, 'b', 'range')).toEqual({
            ids: ['b', 'c', 'd'],
            anchor: 'd',
        })
    })

    it('ignores songs that cannot be selected and starts a range without anchor alone', () => {
        const selection = { ids: ['a'], anchor: 'a' }

        expect(chooseInOrder(selection, order, 'reviewed', 'toggle')).toBe(selection)
        expect(chooseInOrder(emptyOrderedSelection, order, 'b', 'range').ids).toEqual(['b'])
    })

    it('selects all songs in the order of the list', () => {
        expect(chooseAllInOrder(order)).toEqual({ ids: order, anchor: 'a' })
    })

    it('drops songs that left the list and keeps the order of the others', () => {
        const selection = { ids: ['d', 'b', 'a'], anchor: 'b' }

        expect(pruneOrdered(selection, ['a', 'd'])).toEqual({ ids: ['d', 'a'], anchor: undefined })
        expect(pruneOrdered(selection, order)).toBe(selection)
    })
})

function values(overrides: Partial<TrackMetadataSelection> = {}): TrackMetadataSelection {
    return {
        artists: {
            state: 'Same',
            artists: [
                { name: 'Band', role: 'Main' },
                { name: 'Guest', role: 'Featured' },
            ],
        },
        album: { state: 'Same', value: 'Album' },
        albumArtists: { state: 'Same', names: ['Band'] },
        year: { state: 'Different', value: null },
        discNumber: { state: 'Same', value: 1 },
        genre: { state: 'Different', value: null },
        mood: { state: 'Same', value: null },
        ...overrides,
    }
}

describe('form of several songs', () => {
    it('shows the shared values and leaves the different ones empty', () => {
        expect(batchFormOf(values())).toEqual({
            artists: [
                { name: 'Band', role: 'Main' },
                { name: 'Guest', role: 'Featured' },
            ],
            album: 'Album',
            albumArtists: [{ name: 'Band', role: 'Main' }],
            year: '',
            discNumber: '1',
            genre: '',
            mood: '',
        })
        expect([...differentFields(values())]).toEqual(['year', 'genre'])
    })

    it('sends only the fields the admin changed, an emptied field as null', () => {
        const form = {
            ...batchFormOf(values()),
            album: '  New   Album ',
            genre: '',
            year: '2020',
            mood: 'Ignored',
        }
        const touched = new Set<BatchField>(['album', 'genre', 'year'])

        expect(batchChanges(form, touched)).toEqual({ album: 'New Album', genre: null, year: 2020 })
    })

    it('sends changed artists as lists, the album artists without roles', () => {
        const form = {
            ...emptyBatchForm(),
            artists: [{ name: ' Band ', role: 'Main' as const }],
            albumArtists: [],
        }

        expect(batchChanges(form, new Set<BatchField>(['artists', 'albumArtists']))).toEqual({
            artists: [{ name: 'Band', role: 'Main' }],
            albumArtists: [],
        })
    })

    it('removes an emptied number and rejects numbers out of range', () => {
        const form = { ...emptyBatchForm(), year: '', discNumber: '0' }
        const touched = new Set<BatchField>(['year', 'discNumber'])

        expect(invalidBatchFields(form, touched)).toEqual(['discNumber'])
        expect(invalidBatchFields(form, new Set())).toEqual([])
        expect(batchChanges(form, touched)).toEqual({ year: null })
    })

    it('turns a picture into base64 for the request', async () => {
        const picture = new Blob([new Uint8Array([0xff, 0xd8, 0xff, 0x00])])

        expect(await pictureToBase64(picture)).toBe('/9j/AA==')
    })
})
