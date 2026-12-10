// Requests of the review inbox (admins only). The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/review/api')).

import { apiClient, type QueryOf } from '@/api/client'
import type {
    TrackReviewPage,
    TrackReviewState,
    TrackReviewStatus,
    TrackReviewSummary,
    UpdatedTrackReviews,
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
