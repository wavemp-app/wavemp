// Requests of the replaced lyrics of a song (admins only). The only place of the web app
// that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/lyrics/versionApi')).

import { apiClient } from '@/api/client'
import type { LyricsVersionPage } from '@/api/generated/schema'
import { toTrackLyrics, type TrackLyrics } from './timing'

/** Versions per page. */
export const lyricsVersionPageSize = 12

/**
 * The lyrics that an explicit replacement (lyrics chosen from the search, uploaded or restored,
 * and for lyrics the server stored itself also a download) put aside, the newest first: lyrics
 * files and lyrics the server stored because the folder of the song cannot be written. The server
 * keeps them as verified copies in its data folder; the one that equals the lyrics of the song
 * now is marked as current.
 */
export async function listLyricsVersions(
    trackId: string,
    offset = 0,
    limit = lyricsVersionPageSize,
): Promise<LyricsVersionPage | undefined> {
    return (
        await apiClient.GET('/api/v1/tracks/{id}/lyrics/versions', {
            params: { path: { id: trackId }, query: { offset, limit } },
        })
    ).data
}

/**
 * Puts kept lyrics back, byte for byte, as the lyrics file of the song (or stored by the server if
 * its folder cannot be written), and returns the lyrics the song has afterwards. The server first
 * keeps the current lyrics the same way, so a restore can be undone by restoring that one.
 */
export async function restoreLyricsVersion(
    trackId: string,
    versionId: string,
): Promise<TrackLyrics | null> {
    const { data: lyrics } = await apiClient.POST(
        '/api/v1/tracks/{id}/lyrics/versions/{versionId}/restorations',
        { params: { path: { id: trackId, versionId } } },
    )
    return lyrics ? toTrackLyrics(trackId, lyrics) : null
}
