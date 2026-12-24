import { describe, expect, it } from 'vitest'
import type { PlaylistMapping } from '@/api/generated/schema'
import en from '@/locales/en.json'
import {
    choiceOf,
    columnHeading,
    delimiterLabelKey,
    fieldLabelKey,
    isPersonalPreset,
    mappingFailureKey,
    mappingRequestOf,
    noPreset,
    playlistFields,
    problemMessageOf,
    proposedChoice,
    sampleRows,
    tableDelimiters,
    withField,
    withPreset,
    withTable,
} from '../mapping'

const mapping: PlaylistMapping = {
    delimiter: 'Semicolon',
    hasHeader: true,
    rowCount: 2,
    columns: [
        { key: '1', name: 'Song', samples: ['A', 'B'], field: 'Title' },
        { key: '2', name: null, samples: ['X'], field: 'Ignore' },
    ],
    presetId: 'soundiiz',
    detectedPresets: [],
    songs: [],
    songCount: 2,
    playlistCount: 1,
    problems: [],
    canImport: true,
}

function message(key: string): string | undefined {
    return key
        .split('.')
        .reduce<unknown>(
            (node, part) => (node as Record<string, unknown> | undefined)?.[part],
            en,
        ) as string | undefined
}

describe('mapping', () => {
    it('sends nothing but the detection for the first preview', () => {
        expect(mappingRequestOf(proposedChoice)).toEqual({
            delimiter: null,
            hasHeader: null,
            presetId: null,
            columns: null,
        })
    })

    it('keeps the fields of all columns when one column gets another field, without preset', () => {
        expect(mappingRequestOf(withField(mapping, '2', 'Artists'))).toEqual({
            delimiter: 'Semicolon',
            hasHeader: true,
            presetId: null,
            columns: [
                { column: '1', field: 'Title' },
                { column: '2', field: 'Artists' },
            ],
        })
    })

    it('lets the server apply a preset or propose the fields again', () => {
        expect(withPreset(mapping, 'exportify')).toEqual({
            delimiter: 'Semicolon',
            hasHeader: true,
            presetId: 'exportify',
            columns: null,
        })
        expect(withPreset(mapping, noPreset).presetId).toBeNull()
    })

    it('reads the table again after a change of separator or header line', () => {
        expect(withTable(mapping, { delimiter: 'Tab' })).toEqual({
            delimiter: 'Tab',
            hasHeader: true,
            presetId: null,
            columns: null,
        })
        expect(withTable(mapping, { hasHeader: false }).hasHeader).toBe(false)
        expect(withTable({ ...mapping, delimiter: null }, {}).delimiter).toBeNull()
    })

    it('starts the next change from the mapping of the server', () => {
        const choice = choiceOf(mapping)
        expect(choice.presetId).toBe('soundiiz')
        expect([...choice.columns!]).toEqual([
            ['1', 'Title'],
            ['2', 'Ignore'],
        ])
    })

    it('names a column without header by its number and lays the samples out in rows', () => {
        const t = (key: string, values: Record<string, unknown>) => `${key}:${values.number}`
        expect(columnHeading(mapping.columns[0]!, 0, t)).toBe('Song')
        expect(columnHeading(mapping.columns[1]!, 1, t)).toBe(
            'playlistImport.mapping.columnNumber:2',
        )
        expect(sampleRows(mapping.columns)).toEqual([
            ['A', 'X'],
            ['B', ''],
        ])
        expect(sampleRows([])).toEqual([])
    })

    it('has a text for every field, separator and problem', () => {
        for (const field of playlistFields) {
            expect(message(fieldLabelKey(field)), field).toBeTruthy()
        }
        for (const delimiter of tableDelimiters) {
            expect(message(delimiterLabelKey(delimiter)), delimiter).toBeTruthy()
        }
        expect(problemMessageOf({ code: 'DuplicateField', field: 'Album' })).toEqual({
            key: 'playlistImport.mapping.problems.duplicateField',
            field: 'Album',
        })
        for (const code of ['TitleRequired', 'DuplicateField', 'NoSongs'] as const) {
            expect(message(problemMessageOf({ code }).key), code).toBeTruthy()
        }
    })

    it('names the failures of a mapping by their codes', () => {
        for (const code of [
            'playlist.upload_not_found',
            'playlist.import_preset_not_found',
            'playlist.import_preset_limit_reached',
            'playlist.import_mapping_invalid',
            undefined,
        ]) {
            expect(message(mappingFailureKey(code)), code).toBeTruthy()
        }
        expect(mappingFailureKey('playlist.import_preset_limit_reached')).toBe(
            'playlistImport.errors.presetLimit',
        )
    })

    it('lets the profile delete only its own presets', () => {
        expect(isPersonalPreset(undefined)).toBe(false)
        expect(
            isPersonalPreset({
                id: 'x',
                name: 'x',
                kind: 'Personal',
                tableKind: 'Json',
                columns: [],
                sources: [],
            }),
        ).toBe(true)
    })
})
