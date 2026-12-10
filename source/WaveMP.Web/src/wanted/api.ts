// Requests of the wanted songs (admins only): songs of playlists the library has no file of. The
// only place of the web app that calls these endpoints, so components and tests can replace it as
// a whole (vi.mock('@/wanted/api')).

import { apiClient, type QueryOf } from '@/api/client'
import type { WantedTrack, WantedTrackPage } from '@/api/generated/schema'

export type WantedTrackQuery = QueryOf<'ListWantedTracks'>

const wantedTrack = (id: string) => ({ params: { path: { id } } })

/** A page of the wanted songs. */
export async function listWantedTracks(
    query: WantedTrackQuery,
): Promise<WantedTrackPage | undefined> {
    return (await apiClient.GET('/api/v1/wanted-tracks', { params: { query } })).data
}

/** A wanted song as the server describes it now. */
export async function getWantedTrack(id: string): Promise<WantedTrack | undefined> {
    return (await apiClient.GET('/api/v1/wanted-tracks/{id}', wantedTrack(id))).data
}

/** Marks a wanted song as "will not be added", or wanted again. */
export async function setWantedTrackDeclined(
    id: string,
    declined: boolean,
): Promise<WantedTrack | undefined> {
    return (
        await apiClient.PATCH('/api/v1/wanted-tracks/{id}', {
            ...wantedTrack(id),
            body: { declined },
        })
    ).data
}

/** Confirms a song of the library as the wanted song: its playlist entries get the song. */
export async function attachWantedTrack(id: string, trackId: string): Promise<void> {
    await apiClient.PUT('/api/v1/wanted-tracks/{id}/track', {
        ...wantedTrack(id),
        body: { trackId },
    })
}

/** The song of the library is not the wanted song; it is not suggested again. */
export async function dismissWantedTrackMatch(id: string, trackId: string): Promise<void> {
    await apiClient.DELETE('/api/v1/wanted-tracks/{id}/possible-matches/{trackId}', {
        params: { path: { id, trackId } },
    })
}
