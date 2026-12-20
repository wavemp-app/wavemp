// Requests of the clean-up of the library (admins only): the categories of files without a link to
// the library with their number and size, the files of a category page by page, and the removal of
// the selected categories. The only place of the web app that calls these endpoints, so components
// and tests can replace it as a whole (vi.mock('@/admin/libraryCleanupApi')).

import { apiClient } from '@/api/client'
import type {
    LibraryCleanup,
    LibraryCleanupCategory,
    LibraryCleanupFilePage,
    LibraryCleanupResult,
} from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'

/** What became of a removal: done with its result, refused while a scan or a move runs, or failed. */
export type LibraryCleanupRemovalOutcome =
    | { readonly status: 'done'; readonly result: LibraryCleanupResult }
    | { readonly status: 'busy' | 'error' }

/** Looks at the folders and counts the files of every category; changes nothing. */
export async function getLibraryCleanup(): Promise<LibraryCleanup | undefined> {
    return (await apiClient.GET('/api/v1/library-cleanup')).data
}

/** One page of the files of a category, as the last look at the folders found them. */
export async function listLibraryCleanupFiles(
    category: LibraryCleanupCategory,
    offset: number,
    limit: number,
): Promise<LibraryCleanupFilePage | undefined> {
    return (
        await apiClient.GET('/api/v1/library-cleanup/files', {
            params: { query: { category, offset, limit } },
        })
    ).data
}

/** Removes the files of the categories: into the trash, deleted, or the cache cleared. */
export async function removeLibraryCleanupFiles(
    categories: readonly LibraryCleanupCategory[],
): Promise<LibraryCleanupRemovalOutcome> {
    try {
        const { data } = await apiClient.POST('/api/v1/library-cleanup/removals', {
            body: { categories: [...categories] },
        })
        return data ? { status: 'done', result: data } : { status: 'error' }
    } catch (error) {
        return { status: problemCodeOf(error) === 'cleanup.busy' ? 'busy' : 'error' }
    }
}
