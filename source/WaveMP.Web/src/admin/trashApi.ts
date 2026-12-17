// Requests of the trash of the media folders (admins only): the files in it, their number and
// size, and restoring, deleting for good and emptying. The only place of the web app that calls
// these endpoints, so components and tests can replace it as a whole (vi.mock('@/admin/trashApi')).

import { apiClient, type QueryOf } from '@/api/client'
import type {
    TrashedFilePage,
    TrashedFileSort,
    TrashEmptyResult,
    TrashSummary,
} from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'

export type TrashedFileQuery = QueryOf<'ListTrashedFiles'>

/** What became of a file the admin restored. */
export type TrashRestoreResult =
    'restored' | 'notFound' | 'targetExists' | 'fileMissing' | 'sourceUnavailable' | 'error'

/** What became of a file the admin deleted for good. */
export type TrashDeleteResult = 'deleted' | 'notFound' | 'sourceUnavailable' | 'error'

interface TrashSortOption {
    readonly value: TrashedFileSort
    /** data-item of the segment. */
    readonly item: string
    readonly labelKey: string
}

/** Sort orders of the list: newest first, by path, by size (largest first). */
export const trashSorts: readonly TrashSortOption[] = [
    { value: 'TrashedAt', item: 'trashed-at', labelKey: 'adminTrash.sorts.trashedAt' },
    { value: 'Path', item: 'path', labelKey: 'adminTrash.sorts.path' },
    { value: 'Size', item: 'size', labelKey: 'adminTrash.sorts.size' },
]

export function isTrashSort(value: unknown): value is TrashedFileSort {
    return trashSorts.some((option) => option.value === value)
}

/** One page of the files in the trash; the largest first when sorted by size. */
export async function listTrashedFiles(
    query: TrashedFileQuery,
): Promise<TrashedFilePage | undefined> {
    const direction = query.sort === 'Size' ? { direction: 'Desc' as const } : {}
    return (
        await apiClient.GET('/api/v1/trash/files', {
            params: { query: { ...direction, ...query } },
        })
    ).data
}

/** Number and total size of the files in the trash and how long they are kept. */
export async function getTrashSummary(): Promise<TrashSummary | undefined> {
    return (await apiClient.GET('/api/v1/trash/summary')).data
}

/** Puts a file back at its original path; nothing is ever replaced. */
export async function restoreTrashedFile(id: string): Promise<TrashRestoreResult> {
    try {
        await apiClient.POST('/api/v1/trash/files/{id}/restorations', {
            params: { path: { id } },
        })
        return 'restored'
    } catch (error) {
        switch (problemCodeOf(error)) {
            case 'trash.file_not_found':
                return 'notFound'
            case 'trash.target_exists':
                return 'targetExists'
            case 'trash.file_missing':
                return 'fileMissing'
            case 'trash.source_unavailable':
                return 'sourceUnavailable'
            default:
                return 'error'
        }
    }
}

/** Deletes a file of the trash for good. */
export async function deleteTrashedFile(id: string): Promise<TrashDeleteResult> {
    try {
        await apiClient.DELETE('/api/v1/trash/files/{id}', { params: { path: { id } } })
        return 'deleted'
    } catch (error) {
        switch (problemCodeOf(error)) {
            case 'trash.file_not_found':
                return 'notFound'
            case 'trash.source_unavailable':
                return 'sourceUnavailable'
            default:
                return 'error'
        }
    }
}

/** Deletes every file of the trash for good; the answer counts what was deleted and what not. */
export async function emptyTrash(): Promise<TrashEmptyResult | undefined> {
    return (await apiClient.DELETE('/api/v1/trash/files')).data
}
