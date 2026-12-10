// Requests of the statistics, the shared recaps and the conversion of recap videos. The only place
// of the web app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/recaps/api')).

import { apiClient } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type {
    ListeningStatistics,
    RecapPeriod,
    RecapShare,
    RecapSharePage,
    RecapShareScope,
    SharedRecap,
} from '@/api/generated/schema'
import { formatDay, type CalendarDay } from './periods'

/** Length of the rankings of the statistics page; the story shows the first five. */
export const statisticsRankingLength = 25

/** The story of a shared recap needs five entries per ranking. */
const storyRankingTop = 5

/**
 * What statistics to load: a period that ends today, whose days the server counts, or a custom
 * period with its days (from null: from the first play on).
 */
export interface StatisticsRequest {
    readonly period: RecapPeriod
    readonly from: CalendarDay | null
    readonly to: CalendarDay | null
    readonly timeZone: string
    readonly top?: number
}

export async function getStatistics(
    request: StatisticsRequest,
): Promise<ListeningStatistics | undefined> {
    return (
        await apiClient.GET('/api/v1/me/stats', {
            params: {
                query: {
                    period: request.period,
                    from: request.from ? formatDay(request.from) : undefined,
                    to: request.to ? formatDay(request.to) : undefined,
                    timeZone: request.timeZone,
                    top: request.top ?? statisticsRankingLength,
                },
            },
        })
    ).data
}

/** A recap to share: the period, and the days of a custom period (the server counts the others). */
export interface ShareRequest {
    readonly period: RecapPeriod
    readonly from: CalendarDay | null
    readonly to: CalendarDay | null
    readonly timeZone: string
    readonly design: string
}

export async function listRecapShares(
    scope: RecapShareScope,
    offset: number,
    limit: number,
): Promise<RecapSharePage | undefined> {
    return (
        await apiClient.GET('/api/v1/recap-shares', {
            params: { query: { scope, offset, limit } },
        })
    ).data
}

/** Shares a recap with the other profiles; sharing the same days again changes its design. */
export async function shareRecap(request: ShareRequest): Promise<RecapShare | undefined> {
    return (
        await apiClient.POST('/api/v1/recap-shares', {
            body: {
                period: request.period,
                from: request.from ? formatDay(request.from) : undefined,
                to: request.to ? formatDay(request.to) : undefined,
                timeZone: request.timeZone,
                design: request.design,
            },
        })
    ).data
}

export async function stopSharingRecap(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/recap-shares/{id}', { params: { path: { id } } })
}

export async function getSharedRecap(
    id: string,
    top = storyRankingTop,
): Promise<SharedRecap | undefined> {
    return (
        await apiClient.GET('/api/v1/recap-shares/{id}/statistics', {
            params: { path: { id }, query: { top } },
        })
    ).data
}

/** Converts a recorded video (WebM, Matroska or MP4) into MP4 with H.264 and AAC. */
export async function convertRecapVideo(video: Blob): Promise<Blob> {
    const type = video.type.split(';')[0]?.trim() || 'video/webm'
    const { data: converted } = await apiClient.POST('/api/v1/me/recap-videos', {
        ...fileBody(video, type),
        parseAs: 'blob',
    })
    if (!converted) {
        throw new Error('The server returned no video.')
    }
    return converted.type === 'video/mp4' ? converted : new Blob([converted], { type: 'video/mp4' })
}
