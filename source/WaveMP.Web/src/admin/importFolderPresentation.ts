// Presentation of the watched import folder: tokens and message keys of its states, the polling
// intervals offered and the options for duplicates. Pure functions and constants only.

import type { ImportDuplicateHandling, ImportFolderState } from '@/api/generated/schema'

interface IntervalOption {
    readonly seconds: number
    readonly labelKey: string
}

/** Polling intervals offered; the server accepts 10 to 3600 seconds. */
export const importFolderIntervalOptions: readonly IntervalOption[] = [
    { seconds: 10, labelKey: 'adminImportFolder.intervals.every10Seconds' },
    { seconds: 30, labelKey: 'adminImportFolder.intervals.every30Seconds' },
    { seconds: 60, labelKey: 'adminImportFolder.intervals.everyMinute' },
    { seconds: 300, labelKey: 'adminImportFolder.intervals.every5Minutes' },
    { seconds: 900, labelKey: 'adminImportFolder.intervals.every15Minutes' },
    { seconds: 3600, labelKey: 'adminImportFolder.intervals.everyHour' },
]

/** Message key of an interval that is not offered, with the placeholder seconds. */
export const customImportFolderIntervalKey = 'adminImportFolder.intervals.custom'

interface StatePresentation {
    /** Token of data-state and of the badge. */
    readonly token: string
    readonly labelKey: string
    /** What the admin can do about it. */
    readonly hintKey: string
}

const states: Readonly<Record<ImportFolderState, StatePresentation>> = {
    Disabled: {
        token: 'disabled',
        labelKey: 'adminImportFolder.states.disabled',
        hintKey: 'adminImportFolder.hints.disabled',
    },
    Missing: {
        token: 'missing',
        labelKey: 'adminImportFolder.states.missing',
        hintKey: 'adminImportFolder.hints.missing',
    },
    NotWritable: {
        token: 'not-writable',
        labelKey: 'adminImportFolder.states.notWritable',
        hintKey: 'adminImportFolder.hints.notWritable',
    },
    Watching: {
        token: 'watching',
        labelKey: 'adminImportFolder.states.watching',
        hintKey: 'adminImportFolder.hints.watching',
    },
}

const unknownState: StatePresentation = {
    token: 'unknown',
    labelKey: 'adminImportFolder.states.unknown',
    hintKey: 'adminImportFolder.hints.missing',
}

export function importFolderStatePresentation(state: string | null | undefined): StatePresentation {
    return states[state as ImportFolderState] ?? unknownState
}

interface DuplicateOption {
    readonly value: ImportDuplicateHandling
    /** data-item of the segment. */
    readonly item: string
    readonly labelKey: string
}

/** What happens to a file whose song is already in the library. */
export const importDuplicateOptions: readonly DuplicateOption[] = [
    { value: 'Review', item: 'review', labelKey: 'adminImportFolder.duplicates.review' },
    { value: 'Skip', item: 'skip', labelKey: 'adminImportFolder.duplicates.skip' },
]

export function isImportDuplicateHandling(value: unknown): value is ImportDuplicateHandling {
    return importDuplicateOptions.some((option) => option.value === value)
}
