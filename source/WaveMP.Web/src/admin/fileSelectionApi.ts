// Requests of the file selection per song (admins only). The only place of the web app that calls
// these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/admin/fileSelectionApi')).

import { ref } from 'vue'
import { apiClient, type QueryOf } from '@/api/client'
import type {
    TrackFileSelection,
    TrackFileSummaryPage,
    UpdateTrackFileSelection,
} from '@/api/generated/schema'

export type FileSelectionQuery = QueryOf<'ListFileSelections'>

/**
 * Counts the changes of a file selection in this tab, so the overview kept in the background
 * loads its list again when the admin comes back after a change.
 */
export const fileSelectionRevision = ref(0)

/** The songs with the number of their files per category and the state of their selection. */
export async function listFileSelections(
    query: FileSelectionQuery,
): Promise<TrackFileSummaryPage | undefined> {
    return (await apiClient.GET('/api/v1/file-selections', { params: { query } })).data
}

/** Which audio, video and cover file a song uses, and which files it can use. */
export async function getTrackFileSelection(id: string): Promise<TrackFileSelection | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}/file-selection', { params: { path: { id } } }))
        .data
}

/** Replaces the selection of a song; a category without a file id uses the automatic choice. */
export async function setTrackFileSelection(
    id: string,
    selection: UpdateTrackFileSelection,
): Promise<TrackFileSelection | undefined> {
    const { data } = await apiClient.PUT('/api/v1/tracks/{id}/file-selection', {
        params: { path: { id } },
        body: selection,
    })
    fileSelectionRevision.value++
    return data
}

/** Removes the selection of a song, so every category uses the automatic choice again. */
export async function resetTrackFileSelection(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/tracks/{id}/file-selection', { params: { path: { id } } })
    fileSelectionRevision.value++
}
