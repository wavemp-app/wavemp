// Requests of the replaced lyrics files of a song (admins only). The only place of the web app
// that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/lyrics/versionApi')).

import { apiClient } from '@/api/client'
import type { LyricsVersionPage } from '@/api/generated/models'
import { toTrackLyrics, type TrackLyrics } from './timing'

/** Versions per page. */
export const lyricsVersionPageSize = 12

/**
 * The lyrics files that an explicit replacement (lyrics chosen from the search, uploaded or
 * restored) put aside, the newest first. The server keeps them as verified copies in its data
 * folder; the one that is the lyrics file of the song now again is marked as current.
 */
export function listLyricsVersions(
    trackId: string,
    offset = 0,
    limit = lyricsVersionPageSize,
): Promise<LyricsVersionPage | undefined> {
    return apiClient.api.v1.tracks
        .byId(trackId)
        .lyrics.versions.get({ queryParameters: { offset, limit } })
}

/**
 * Puts a kept lyrics file back into the music folder, byte for byte, and returns the lyrics the
 * song has afterwards. The server first keeps the lyrics file of now the same way, so a restore
 * can be undone by restoring that one.
 */
export async function restoreLyricsVersion(
    trackId: string,
    versionId: string,
): Promise<TrackLyrics | null> {
    const lyrics = await apiClient.api.v1.tracks
        .byId(trackId)
        .lyrics.versions.byVersionId(versionId)
        .restorations.post()
    return lyrics ? toTrackLyrics(trackId, lyrics) : null
}
