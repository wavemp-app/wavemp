// Presentation of the imports: tokens of their status as data-state and the message keys of their
// status, stage, error code and the refusals of an upload. Pure functions only.

import type { Import, ImportErrorCode, ImportStage, ImportStatus } from '@/api/generated/schema'
import type { ImportRefusal } from './api'

interface StatusPresentation {
    /** Token of data-state and of the badge. */
    readonly token: string
    readonly labelKey: string
}

const statuses: Readonly<Record<ImportStatus, StatusPresentation>> = {
    Uploading: { token: 'uploading', labelKey: 'imports.statuses.uploading' },
    Queued: { token: 'queued', labelKey: 'imports.statuses.queued' },
    Processing: { token: 'processing', labelKey: 'imports.statuses.processing' },
    Imported: { token: 'imported', labelKey: 'imports.statuses.imported' },
    Rejected: { token: 'rejected', labelKey: 'imports.statuses.rejected' },
    Failed: { token: 'failed', labelKey: 'imports.statuses.failed' },
}

const unknownStatus: StatusPresentation = { token: 'unknown', labelKey: 'imports.statuses.unknown' }

export function importStatusPresentation(status: string | null | undefined): StatusPresentation {
    return statuses[status as ImportStatus] ?? unknownStatus
}

const stages: Readonly<Record<ImportStage, string>> = {
    Checking: 'imports.stages.checking',
    ReadingTags: 'imports.stages.readingTags',
    DetectingDuplicates: 'imports.stages.detectingDuplicates',
    Moving: 'imports.stages.moving',
    AddingToLibrary: 'imports.stages.addingToLibrary',
    LookingUpMetadata: 'imports.stages.lookingUpMetadata',
}

/** Message key of the step a running import is at; null for none or an unknown one. */
export function importStageKey(stage: string | null | undefined): string | null {
    return stages[stage as ImportStage] ?? null
}

const errors: Readonly<Record<ImportErrorCode, string>> = {
    unsupported_format: 'imports.errors.unsupportedFormat',
    unreadable: 'imports.errors.unreadable',
    protected: 'imports.errors.protected',
    already_exists: 'imports.errors.alreadyExists',
    too_large: 'imports.errors.tooLarge',
    incomplete: 'imports.errors.incomplete',
    upload_expired: 'imports.errors.uploadExpired',
    no_media_source: 'imports.errors.noMediaSource',
    media_source_not_writable: 'imports.errors.mediaSourceNotWritable',
    invalid_target: 'imports.errors.invalidTarget',
    file_missing: 'imports.errors.fileMissing',
    duplicate: 'imports.errors.duplicate',
    unexpected: 'imports.errors.unexpected',
}

/** Message key of why an import was rejected or failed; null without a code. */
export function importErrorKey(code: string | null | undefined): string | null {
    if (!code) {
        return null
    }

    return errors[code as ImportErrorCode] ?? 'imports.errors.unexpected'
}

const refusals: Readonly<Record<ImportRefusal, string>> = {
    unsupportedFormat: 'imports.errors.unsupportedFormat',
    tooLarge: 'imports.errors.tooLarge',
    empty: 'imports.errors.empty',
    invalidName: 'imports.errors.invalidName',
    error: 'imports.errors.uploadFailed',
}

export function importRefusalKey(reason: ImportRefusal): string {
    return refusals[reason]
}

/** Whether the import is still on its way: it cannot be removed while the server processes it. */
export function isImportRunning(item: Pick<Import, 'status'>): boolean {
    return item.status === 'Queued' || item.status === 'Processing'
}

/** Share of the file the server has received, between 0 and 1. */
export function uploadedShare(item: Pick<Import, 'receivedBytes' | 'sizeBytes'>): number {
    return item.sizeBytes > 0 ? Math.min(1, Math.max(0, item.receivedBytes / item.sizeBytes)) : 0
}
