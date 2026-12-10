// Requests of the wanted songs (admins only): songs of playlists the library has no file of. The
// only place of the web app that calls these endpoints, so components and tests can replace it as
// a whole (vi.mock('@/wanted/api')).

import { apiClient } from '@/api/client'
import type { WantedTracksRequestBuilderGetQueryParameters } from '@/api/generated/api/v1/wantedTracks'
import type { WantedTrack, WantedTrackPage } from '@/api/generated/models'

export type WantedTrackQuery = WantedTracksRequestBuilderGetQueryParameters

/** A page of the wanted songs. */
export function listWantedTracks(query: WantedTrackQuery): Promise<WantedTrackPage | undefined> {
    return apiClient.api.v1.wantedTracks.get({ queryParameters: query })
}

/** A wanted song as the server describes it now. */
export function getWantedTrack(id: string): Promise<WantedTrack | undefined> {
    return apiClient.api.v1.wantedTracks.byId(id).get()
}

/** Marks a wanted song as "will not be added", or wanted again. */
export function setWantedTrackDeclined(
    id: string,
    declined: boolean,
): Promise<WantedTrack | undefined> {
    return apiClient.api.v1.wantedTracks.byId(id).patch({ declined })
}

/** Confirms a song of the library as the wanted song: its playlist entries get the song. */
export async function attachWantedTrack(id: string, trackId: string): Promise<void> {
    await apiClient.api.v1.wantedTracks.byId(id).track.put({ trackId })
}

/** The song of the library is not the wanted song; it is not suggested again. */
export async function dismissWantedTrackMatch(id: string, trackId: string): Promise<void> {
    await apiClient.api.v1.wantedTracks.byId(id).possibleMatches.byTrackId(trackId).delete()
}
