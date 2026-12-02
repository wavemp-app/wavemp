// Requests of the replaced pictures of covers and artist pictures (admins only). The only place of
// the web app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/library/pictureVersionApi')).

import { apiClient } from '@/api/client'
import type { PictureVersionPage } from '@/api/generated/models'

/** Whose picture: the cover of an album, the own cover of a song or the picture of an artist. */
export type PictureVersionOwner = 'album' | 'track' | 'artist'

/** Versions per page. */
export const pictureVersionPageSize = 12

function versionsOf(owner: PictureVersionOwner, id: string) {
    switch (owner) {
        case 'album':
            return apiClient.api.v1.albums.byId(id).cover.versions
        case 'track':
            return apiClient.api.v1.tracks.byId(id).cover.versions
        default:
            return apiClient.api.v1.artists.byId(id).picture.versions
    }
}

/**
 * The pictures that an explicit replacement put aside, the newest first. The server keeps them as
 * verified copies in its data folder; the one that is shown now again is marked as current.
 */
export function listPictureVersions(
    owner: PictureVersionOwner,
    id: string,
    offset = 0,
    limit = pictureVersionPageSize,
): Promise<PictureVersionPage | undefined> {
    return versionsOf(owner, id).get({ queryParameters: { offset, limit } })
}

/** A kept picture byte for byte, as it was in the music folder. */
export function fetchPictureVersion(versionId: string): Promise<ArrayBuffer | undefined> {
    return apiClient.api.v1.pictureVersions.byId(versionId).picture.get()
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
    await versionsOf(owner, id).byVersionId(versionId).restorations.post()
}
