// The mapping view of the general playlist import: which fields a column can fill, the separators
// of a table, the request of each live preview and the messages of its problems. The server reads
// the table, applies a mapping or a preset and counts the songs; the web app only keeps what the
// user chose and shows what the server returns.

import type {
    MappingProblem,
    PlaylistField,
    PlaylistImportPreset,
    PlaylistMapping,
    PlaylistMappingRequest,
    PlaylistTableColumn,
    TableDelimiter,
} from '@/api/generated/schema'

/** The fields of the dropdown below each column, in this order. */
export const playlistFields: readonly PlaylistField[] = [
    'Ignore',
    'Title',
    'Artists',
    'Album',
    'AlbumArtist',
    'Duration',
    'TrackNumber',
    'Year',
    'Isrc',
    'Path',
    'Position',
    'Playlist',
]

/** The separators of a delimited table, in the order of the button group. */
export const tableDelimiters: readonly TableDelimiter[] = ['Comma', 'Semicolon', 'Tab', 'Pipe']

/** Value of the preset select without a preset. */
export const noPreset = ''

/** Message key of a field, e.g. playlistImport.fields.title. */
export function fieldLabelKey(field: PlaylistField): string {
    return `playlistImport.fields.${field.charAt(0).toLowerCase()}${field.slice(1)}`
}

/** Message key of a separator, e.g. playlistImport.delimiters.semicolon. */
export function delimiterLabelKey(delimiter: TableDelimiter): string {
    return `playlistImport.delimiters.${delimiter.toLowerCase()}`
}

/** What the user chose in the mapping view; sent with every live preview. */
export interface MappingChoice {
    readonly delimiter: TableDelimiter | null
    readonly hasHeader: boolean | null
    /** The preset to apply; null when the user maps the columns. */
    readonly presetId: string | null
    /** The field of each column by its key; null for the proposal of the server. */
    readonly columns: ReadonlyMap<string, PlaylistField> | null
}

/** The first choice: everything as the server detects and proposes it. */
export const proposedChoice: MappingChoice = {
    delimiter: null,
    hasHeader: null,
    presetId: null,
    columns: null,
}

/** The choice of a mapping the server returned, as the starting point of the next change. */
export function choiceOf(mapping: PlaylistMapping): MappingChoice {
    return {
        delimiter: mapping.delimiter ?? null,
        hasHeader: mapping.hasHeader,
        presetId: mapping.presetId ?? null,
        columns: new Map(mapping.columns.map((column) => [column.key, column.field])),
    }
}

/** A column gets another field: the user maps the columns from now on, without preset. */
export function withField(
    mapping: PlaylistMapping,
    key: string,
    field: PlaylistField,
): MappingChoice {
    const columns = new Map(mapping.columns.map((column) => [column.key, column.field]))
    columns.set(key, field)
    return { ...choiceOf(mapping), presetId: null, columns }
}

/** Another preset (or none): the server applies it, or proposes a mapping again without one. */
export function withPreset(mapping: PlaylistMapping, presetId: string): MappingChoice {
    return {
        delimiter: mapping.delimiter ?? null,
        hasHeader: mapping.hasHeader,
        presetId: presetId === noPreset ? null : presetId,
        columns: null,
    }
}

/**
 * Another separator or header line changes the columns: the server reads the table again and
 * proposes a mapping for it.
 */
export function withTable(
    mapping: PlaylistMapping,
    change: { delimiter?: TableDelimiter; hasHeader?: boolean },
): MappingChoice {
    return {
        delimiter: change.delimiter ?? mapping.delimiter ?? null,
        hasHeader: change.hasHeader ?? mapping.hasHeader,
        presetId: null,
        columns: null,
    }
}

/** The body of a mapping preview, an import preview or a saved preset for the choice. */
export function mappingRequestOf(choice: MappingChoice): PlaylistMappingRequest {
    return {
        delimiter: choice.delimiter,
        hasHeader: choice.hasHeader,
        presetId: choice.presetId,
        columns: choice.columns
            ? [...choice.columns].map(([column, field]) => ({ column, field }))
            : null,
    }
}

/** Heading of a column: its name in the file, or "Column 3" for a table without header line. */
export function columnHeading(
    column: PlaylistTableColumn,
    index: number,
    t: (key: string, values: Record<string, unknown>) => string,
): string {
    return column.name ?? t('playlistImport.mapping.columnNumber', { number: index + 1 })
}

/** The rows of samples under the headings: row i holds the i-th sample of each column. */
export function sampleRows(columns: readonly PlaylistTableColumn[]): string[][] {
    const count = Math.max(0, ...columns.map((column) => column.samples.length))
    return Array.from({ length: count }, (_, row) =>
        columns.map((column) => column.samples[row] ?? ''),
    )
}

/** Message key and values of a problem of the mapping. */
export function problemMessageOf(problem: MappingProblem): {
    key: string
    field?: PlaylistField
} {
    switch (problem.code) {
        case 'TitleRequired':
            return { key: 'playlistImport.mapping.problems.titleRequired' }
        case 'DuplicateField':
            return {
                key: 'playlistImport.mapping.problems.duplicateField',
                field: problem.field ?? undefined,
            }
        default:
            return { key: 'playlistImport.mapping.problems.noSongs' }
    }
}

/** Whether the preset is one of the profile, which it may delete. */
export function isPersonalPreset(preset: PlaylistImportPreset | undefined): boolean {
    return preset?.kind === 'Personal'
}

/** Message key of a mapping preview or a saved preset the server refused. */
export function mappingFailureKey(code: string | null | undefined): string {
    switch (code) {
        case 'playlist.upload_not_found':
            return 'playlistImport.errors.uploadExpired'
        case 'playlist.import_preset_not_found':
            return 'playlistImport.errors.presetNotFound'
        case 'playlist.import_preset_limit_reached':
            return 'playlistImport.errors.presetLimit'
        case 'playlist.import_mapping_invalid':
            return 'playlistImport.errors.mappingInvalid'
        default:
            return 'playlistImport.errors.mappingFailed'
    }
}
