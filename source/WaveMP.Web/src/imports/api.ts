// Requests of the import of audio and video files: every file is uploaded in parts with its offset,
// so a lost part is sent again from where the server stands and large videos need no single long
// request. The only place of the web app that calls these endpoints, so components and tests can
// replace it as a whole (vi.mock('@/imports/api')).

import { apiClient, type QueryOf } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type { Import, ImportPage } from '@/api/generated/schema'
import { fieldErrorsOf, problemCodeOf, statusOf } from '@/api/problems'

export type ImportQuery = QueryOf<'ListImports'>

/** Bytes of one part; the server takes at most 64 MiB. */
export const importPartBytes = 8 * 1024 * 1024

/** How often a part is sent again after the connection failed, each time from the server's offset. */
const partAttempts = 3

/** Why the server did not take a file before its upload started. */
export type ImportRefusal = 'unsupportedFormat' | 'tooLarge' | 'empty' | 'invalidName' | 'error'

/** What became of an upload in the browser; the import itself goes on on the server. */
export type ImportUploadResult =
    | { readonly kind: 'uploaded'; readonly item: Import }
    | { readonly kind: 'refused'; readonly reason: ImportRefusal }
    | { readonly kind: 'failed'; readonly item: Import | null }
    | { readonly kind: 'canceled' }

export interface ImportUploadOptions {
    /** The import exists on the server; its parts follow. */
    readonly started?: (item: Import) => void
    /** The server took a part; item.receivedBytes counts what it has. */
    readonly progress?: (item: Import) => void
    /** Stops sending parts; the import stays on the server until it is removed. */
    readonly signal?: AbortSignal
}

/** One page of the imports, newest first; admins see those of every profile unless mine is set. */
export async function listImports(query: ImportQuery): Promise<ImportPage | undefined> {
    return (await apiClient.GET('/api/v1/imports', { params: { query } })).data
}

export async function getImport(id: string): Promise<Import | undefined> {
    return (await apiClient.GET('/api/v1/imports/{id}', { params: { path: { id } } })).data
}

/** Removes an import from the list; an upload that is not complete is canceled. */
export async function deleteImport(
    id: string,
): Promise<'deleted' | 'notFound' | 'inProgress' | 'error'> {
    try {
        await apiClient.DELETE('/api/v1/imports/{id}', { params: { path: { id } } })
        return 'deleted'
    } catch (error) {
        switch (problemCodeOf(error)) {
            case 'import.not_found':
                return 'notFound'
            case 'import.in_progress':
                return 'inProgress'
            default:
                return 'error'
        }
    }
}

function refusalOf(error: unknown): ImportRefusal {
    switch (problemCodeOf(error)) {
        case 'import.unsupported_format':
            return 'unsupportedFormat'
        case 'import.too_large':
            return 'tooLarge'
        default:
            if (statusOf(error) !== 400) {
                return 'error'
            }

            return fieldErrorsOf(error).includes('sizeBytes') ? 'empty' : 'invalidName'
    }
}

function aborted(signal: AbortSignal | undefined): boolean {
    return signal?.aborted ?? false
}

/** Sends one part of the file from the offset; the answer is the import with the bytes the server has. */
export async function appendImportPart(
    id: string,
    offset: number,
    part: Blob,
    signal?: AbortSignal,
): Promise<Import | undefined> {
    const response = await apiClient.PATCH('/api/v1/imports/{id}/content', {
        params: { path: { id }, query: { offset } },
        ...fileBody(part, 'application/octet-stream'),
        signal,
    })
    return response.data
}

/**
 * Uploads a file into the import: the server checks name and size first, then the parts follow
 * one after the other. After a failed part the next attempt starts where the server stands.
 */
export async function uploadImport(
    file: File,
    options: ImportUploadOptions = {},
): Promise<ImportUploadResult> {
    let item: Import
    try {
        const created = await apiClient.POST('/api/v1/imports/uploads', {
            body: { fileName: file.name, sizeBytes: file.size },
            signal: options.signal,
        })
        if (!created.data) {
            return { kind: 'refused', reason: 'error' }
        }

        item = created.data
    } catch (error) {
        return aborted(options.signal)
            ? { kind: 'canceled' }
            : { kind: 'refused', reason: refusalOf(error) }
    }

    options.started?.(item)
    let failures = 0
    while (item.status === 'Uploading' && item.receivedBytes < file.size) {
        if (aborted(options.signal)) {
            return { kind: 'canceled' }
        }

        const end = Math.min(file.size, item.receivedBytes + importPartBytes)
        try {
            item =
                (await appendImportPart(
                    item.id,
                    item.receivedBytes,
                    file.slice(item.receivedBytes, end),
                    options.signal,
                )) ?? item
            failures = 0
            options.progress?.(item)
        } catch (error) {
            if (aborted(options.signal)) {
                return { kind: 'canceled' }
            }

            failures += 1
            const known = await getImport(item.id).catch(() => undefined)
            if (
                !known ||
                failures >= partAttempts ||
                problemCodeOf(error) === 'import.not_uploading'
            ) {
                return { kind: 'failed', item: known ?? item }
            }

            // The server has the bytes it counted (also after a part that arrived although its
            // answer was lost); the next part starts there.
            item = known
        }
    }

    return { kind: 'uploaded', item }
}
