// Requests of the deletion of songs and single files of them (admins only): what a deletion
// removes, and the deletion itself, whose files go into the trash. The only place of the web app
// that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/admin/trackDeletionApi')).

import { apiClient } from '@/api/client'
import type { TrackDeletion } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'

/** Why a deletion or its preview failed; nothing was deleted. */
export type TrackDeletionFailure =
    'notFound' | 'fileNotFound' | 'sourceUnavailable' | 'notDeletable' | 'error'

/** What a deletion or its preview gave: what goes (or went), or why it failed. */
export type TrackDeletionOutcome =
    | { readonly status: 'done'; readonly deletion: TrackDeletion }
    | { readonly status: TrackDeletionFailure }

function failureOf(error: unknown): TrackDeletionOutcome {
    switch (problemCodeOf(error)) {
        case 'track.not_found':
            return { status: 'notFound' }
        case 'track.file_not_found':
            return { status: 'fileNotFound' }
        case 'track.source_unavailable':
            return { status: 'sourceUnavailable' }
        case 'track.not_deletable':
            return { status: 'notDeletable' }
        default:
            return { status: 'error' }
    }
}

async function outcomeOf(
    request: Promise<TrackDeletion | undefined>,
): Promise<TrackDeletionOutcome> {
    try {
        const deletion = await request
        return deletion ? { status: 'done', deletion } : { status: 'error' }
    } catch (error) {
        return failureOf(error)
    }
}

/**
 * What deleting the song (without files) or the files of it removes; changes nothing. Deleting the
 * last audio and video files deletes the whole song (deletesSong).
 */
export function previewTrackDeletion(
    trackId: string,
    fileIds?: readonly string[],
): Promise<TrackDeletionOutcome> {
    const path = { params: { path: { id: trackId } } }
    return outcomeOf(
        fileIds?.length
            ? apiClient
                  .POST('/api/v1/tracks/{id}/file-deletions/preview', {
                      ...path,
                      body: { fileIds: [...fileIds] },
                  })
                  .then((response) => response.data)
            : apiClient
                  .GET('/api/v1/tracks/{id}/deletion-preview', path)
                  .then((response) => response.data),
    )
}

/** Deletes the song (without files) or the files of it; the files go into the trash. */
export function deleteTrack(
    trackId: string,
    fileIds?: readonly string[],
): Promise<TrackDeletionOutcome> {
    const path = { params: { path: { id: trackId } } }
    return outcomeOf(
        fileIds?.length
            ? apiClient
                  .POST('/api/v1/tracks/{id}/file-deletions', {
                      ...path,
                      body: { fileIds: [...fileIds] },
                  })
                  .then((response) => response.data)
            : apiClient.DELETE('/api/v1/tracks/{id}', path).then((response) => response.data),
    )
}
