// Requests of merging songs and splitting a song (admins only): the possible duplicates of a song,
// the songs marked as "not the same song", the merge and the split with their previews. The only
// place of the web app that calls these endpoints, so components and tests can replace it as a
// whole (vi.mock('@/admin/trackMergeApi')).

import { apiClient } from '@/api/client'
import type {
    TrackDistinctionPage,
    TrackDuplicatePage,
    TrackMerge,
    TrackSplit,
} from '@/api/generated/schema'
import { problemCodeOf, statusOf } from '@/api/problems'

/** Why a merge or its preview failed; nothing was changed. */
export type TrackMergeFailure =
    | 'invalid'
    | 'notFound'
    | 'fileNotFound'
    | 'sourcesDiffer'
    | 'sourceUnavailable'
    | 'nameTaken'
    | 'notMovable'
    | 'error'

/** Why a split or its preview failed; nothing was changed. */
export type TrackSplitFailure =
    | 'invalidName'
    | 'notFound'
    | 'fileNotFound'
    | 'needsMedia'
    | 'sourceUnavailable'
    | 'nameTaken'
    | 'notMovable'
    | 'error'

/** What a merge or its preview gave: what happens (or happened), or why it failed. */
export type TrackMergeOutcome =
    { readonly status: 'done'; readonly merge: TrackMerge } | { readonly status: TrackMergeFailure }

/** What a split or its preview gave: what happens (or happened), or why it failed. */
export type TrackSplitOutcome =
    { readonly status: 'done'; readonly split: TrackSplit } | { readonly status: TrackSplitFailure }

/** The songs to merge and the audio file and video to keep (none: the ones WaveMP proposes). */
export interface TrackMergeRequest {
    readonly trackIds: readonly string[]
    readonly audioFileId?: string | null
    readonly videoFileId?: string | null
}

/** The files of a song that become a new song, and its base name (none: the proposed one). */
export interface TrackSplitRequest {
    readonly fileIds: readonly string[]
    readonly baseName?: string | null
}

function commonFailureOf(
    error: unknown,
): 'notFound' | 'fileNotFound' | 'sourceUnavailable' | 'nameTaken' | 'notMovable' | null {
    switch (problemCodeOf(error)) {
        case 'track.not_found':
            return 'notFound'
        case 'track.file_not_found':
            return 'fileNotFound'
        case 'track.source_unavailable':
            return 'sourceUnavailable'
        case 'track.name_taken':
            return 'nameTaken'
        case 'track.not_movable':
            return 'notMovable'
        default:
            return null
    }
}

function mergeFailureOf(error: unknown): TrackMergeFailure {
    if (problemCodeOf(error) === 'track.sources_differ') {
        return 'sourcesDiffer'
    }

    return commonFailureOf(error) ?? (statusOf(error) === 400 ? 'invalid' : 'error')
}

function splitFailureOf(error: unknown): TrackSplitFailure {
    if (problemCodeOf(error) === 'track.split_needs_media') {
        return 'needsMedia'
    }

    return commonFailureOf(error) ?? (statusOf(error) === 400 ? 'invalidName' : 'error')
}

function mergeBody(request: TrackMergeRequest) {
    return {
        trackIds: [...request.trackIds],
        audioFileId: request.audioFileId ?? null,
        videoFileId: request.videoFileId ?? null,
    }
}

async function mergeOutcomeOf(
    request: Promise<TrackMerge | undefined>,
): Promise<TrackMergeOutcome> {
    try {
        const merge = await request
        return merge ? { status: 'done', merge } : { status: 'error' }
    } catch (error) {
        return { status: mergeFailureOf(error) }
    }
}

async function splitOutcomeOf(
    request: Promise<TrackSplit | undefined>,
): Promise<TrackSplitOutcome> {
    try {
        const split = await request
        return split ? { status: 'done', split } : { status: 'error' }
    } catch (error) {
        return { status: splitFailureOf(error) }
    }
}

/** What merging the songs does; changes nothing. */
export function previewTrackMerge(request: TrackMergeRequest): Promise<TrackMergeOutcome> {
    return mergeOutcomeOf(
        apiClient
            .POST('/api/v1/track-merges/preview', { body: mergeBody(request) })
            .then((response) => response.data),
    )
}

/** Merges the songs into one; files it does not keep go into the trash. */
export function mergeTracks(request: TrackMergeRequest): Promise<TrackMergeOutcome> {
    return mergeOutcomeOf(
        apiClient
            .POST('/api/v1/track-merges', { body: mergeBody(request) })
            .then((response) => response.data),
    )
}

/** What splitting the song does, with its files and the proposed base name; changes nothing. */
export function previewTrackSplit(
    trackId: string,
    request: TrackSplitRequest,
): Promise<TrackSplitOutcome> {
    return splitOutcomeOf(
        apiClient
            .POST('/api/v1/tracks/{id}/splits/preview', {
                params: { path: { id: trackId } },
                body: { fileIds: [...request.fileIds], baseName: request.baseName ?? null },
            })
            .then((response) => response.data),
    )
}

/** Splits the chosen files off into a new song; they are renamed, never copied. */
export function splitTrack(
    trackId: string,
    request: TrackSplitRequest,
): Promise<TrackSplitOutcome> {
    return splitOutcomeOf(
        apiClient
            .POST('/api/v1/tracks/{id}/splits', {
                params: { path: { id: trackId } },
                body: { fileIds: [...request.fileIds], baseName: request.baseName ?? null },
            })
            .then((response) => response.data),
    )
}

/** The possible duplicates of a song, with the kind of merge each would be. */
export async function listTrackDuplicates(
    trackId: string,
    page: { offset: number; limit: number },
): Promise<TrackDuplicatePage | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/duplicates', {
            params: { path: { id: trackId }, query: page },
        })
    ).data
}

/** The songs marked as "not the same song" as a song, newest first. */
export async function listTrackDistinctions(
    trackId: string,
    page: { offset: number; limit: number },
): Promise<TrackDistinctionPage | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/distinctions', {
            params: { path: { id: trackId }, query: page },
        })
    ).data
}

/** Marks two songs as "not the same song"; they are never suggested as duplicates again. */
export async function markTracksDistinct(trackId: string, otherId: string): Promise<void> {
    await apiClient.PUT('/api/v1/tracks/{id}/distinctions/{otherId}', {
        params: { path: { id: trackId, otherId } },
    })
}

/** Takes back that two songs are "not the same song". */
export async function unmarkTracksDistinct(trackId: string, otherId: string): Promise<void> {
    await apiClient.DELETE('/api/v1/tracks/{id}/distinctions/{otherId}', {
        params: { path: { id: trackId, otherId } },
    })
}
