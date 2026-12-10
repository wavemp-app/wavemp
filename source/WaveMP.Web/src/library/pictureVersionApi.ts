// Requests of the replaced pictures of covers and artist pictures (admins only). The only place of
// the web app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/library/pictureVersionApi')).

import { apiClient } from '@/api/client'
import type { PictureVersionPage } from '@/api/generated/schema'

/** Whose picture: the cover of an album, the own cover of a song or the picture of an artist. */
export type PictureVersionOwner = 'album' | 'track' | 'artist'

/** Versions per page. */
export const pictureVersionPageSize = 12

const versionPaths = {
    album: '/api/v1/albums/{id}/cover/versions',
    track: '/api/v1/tracks/{id}/cover/versions',
    artist: '/api/v1/artists/{id}/picture/versions',
} as const

const restorationPaths = {
    album: '/api/v1/albums/{id}/cover/versions/{versionId}/restorations',
    track: '/api/v1/tracks/{id}/cover/versions/{versionId}/restorations',
    artist: '/api/v1/artists/{id}/picture/versions/{versionId}/restorations',
} as const

/**
 * The pictures that an explicit replacement put aside, the newest first. The server keeps them as
 * verified copies in its data folder; the one that is shown now again is marked as current.
 */
export async function listPictureVersions(
    owner: PictureVersionOwner,
    id: string,
    offset = 0,
    limit = pictureVersionPageSize,
): Promise<PictureVersionPage | undefined> {
    return (
        await apiClient.GET(versionPaths[owner], {
            params: { path: { id }, query: { offset, limit } },
        })
    ).data
}

/** A kept picture byte for byte, as it was in the music folder. */
export async function fetchPictureVersion(versionId: string): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/picture-versions/{id}/picture', {
            params: { path: { id: versionId } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/**
 * Puts a kept picture back into the music folder. The server first keeps the picture shown now
 * the same way, so a restore can be undone by restoring that one.
 */
export async function restorePictureVersion(
    owner: PictureVersionOwner,
    id: string,
    versionId: string,
): Promise<void> {
    await apiClient.POST(restorationPaths[owner], { params: { path: { id, versionId } } })
}
