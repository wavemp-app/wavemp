// Requests of the review inbox (admins only). The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/review/api')).

import { apiClient, type QueryOf } from '@/api/client'
import type {
    GenreProposalApplication,
    PreviewTrackMetadataBatch,
    ProtectedFilePage,
    TrackMetadataBatchPreview,
    TrackMetadataBatchResult,
    TrackReviewPage,
    TrackReviewState,
    TrackReviewStatus,
    TrackReviewSummary,
    UpdatedTrackReviews,
    UpdateTrackMetadataBatch,
} from '@/api/generated/schema'

export type TrackReviewQuery = QueryOf<'ListTrackReviews'>

/** The songs of a review status (unreviewed by default) with the tags their file lacks. */
export async function listTrackReviews(
    query: TrackReviewQuery,
): Promise<TrackReviewPage | undefined> {
    return (await apiClient.GET('/api/v1/track-reviews', { params: { query } })).data
}

/** The number of unreviewed and reviewed songs. */
export async function getTrackReviewSummary(): Promise<TrackReviewSummary | undefined> {
    return (await apiClient.GET('/api/v1/track-reviews/summary')).data
}

/** The review status of a song. */
export async function getTrackReview(id: string): Promise<TrackReviewState | undefined> {
    return (await apiClient.GET('/api/v1/tracks/{id}/review', { params: { path: { id } } })).data
}

/** Sets the review status of a song; reviewed by the current profile now. */
export async function setTrackReview(
    id: string,
    status: TrackReviewStatus,
): Promise<TrackReviewState | undefined> {
    return (
        await apiClient.PUT('/api/v1/tracks/{id}/review', {
            params: { path: { id } },
            body: { status },
        })
    ).data
}

/** Sets the review status of up to 500 songs at once. */
export async function setTrackReviews(
    trackIds: readonly string[],
    status: TrackReviewStatus,
): Promise<UpdatedTrackReviews | undefined> {
    return (
        await apiClient.POST('/api/v1/track-reviews/batch', {
            body: { trackIds: [...trackIds], status },
        })
    ).data
}

/**
 * The values a selection of songs shares or that differ, and what the changes would change in how
 * many songs; nothing is written.
 */
export async function previewTrackMetadataBatch(
    request: PreviewTrackMetadataBatch,
): Promise<TrackMetadataBatchPreview | undefined> {
    return (await apiClient.POST('/api/v1/track-metadata/batch/preview', { body: request })).data
}

/** Writes the changes into up to 500 songs at once, optionally with the same cover for all. */
export async function updateTrackMetadataBatch(
    request: UpdateTrackMetadataBatch,
): Promise<TrackMetadataBatchResult | undefined> {
    return (await apiClient.POST('/api/v1/track-metadata/batch', { body: request })).data
}

/** The copy-protected audio and video files of the media folders, which no song plays. */
export async function listProtectedFiles(
    offset: number,
    limit: number,
): Promise<ProtectedFilePage | undefined> {
    return (
        await apiClient.GET('/api/v1/protected-files', { params: { query: { offset, limit } } })
    ).data
}

/**
 * Writes the proposed genres of up to 500 songs into their audio files; songs without a proposal,
 * without audio file or with a file that cannot be written are skipped and reported.
 */
export async function applyGenreProposals(
    trackIds: readonly string[],
): Promise<GenreProposalApplication | undefined> {
    return (
        await apiClient.POST('/api/v1/genre-proposals/applications', {
            body: { trackIds: [...trackIds] },
        })
    ).data
}

/** Dismisses the proposed genre of a song; it is not looked up again. */
export async function dismissGenreProposal(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/tracks/{id}/genre-proposal', { params: { path: { id } } })
}

/** Starts the lookup of missing genres now; it runs in the background. */
export async function startGenreLookup(): Promise<void> {
    await apiClient.POST('/api/v1/jobs/{id}/runs', { params: { path: { id: 'genre-lookup' } } })
}
