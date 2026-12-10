// Requests of the aliases of artists, the other names the search finds an artist by. The only
// place of the web app that calls these endpoints, so components and tests can replace it as a
// whole (vi.mock('@/library/artistAliasApi')).

import { apiClient } from '@/api/client'
import type { ArtistAlias, ArtistAliasPage } from '@/api/generated/schema'

/** Aliases per page; one page holds the aliases of an artist. */
export const artistAliasPageSize = 100

/** The longest alias the server takes. */
export const artistAliasMaxLength = 512

/** The aliases of an artist, sorted by name. */
export async function listArtistAliases(id: string): Promise<ArtistAliasPage | undefined> {
    return (
        await apiClient.GET('/api/v1/artists/{id}/aliases', {
            params: { path: { id }, query: { offset: 0, limit: artistAliasPageSize } },
        })
    ).data
}

/** Adds an alias of the admin; the server cleans the name like names from tags. */
export async function addArtistAlias(id: string, name: string): Promise<ArtistAlias | undefined> {
    return (
        await apiClient.POST('/api/v1/artists/{id}/aliases', {
            params: { path: { id } },
            body: { name },
        })
    ).data
}

/** Removes an alias; one taken from MusicBrainz is not taken again by later lookups. */
export async function removeArtistAlias(id: string, aliasId: string): Promise<void> {
    await apiClient.DELETE('/api/v1/artists/{id}/aliases/{aliasId}', {
        params: { path: { id, aliasId } },
    })
}

/**
 * Takes the sort name and the aliases of the MusicBrainz artist of the artist, replacing those
 * taken before. Answers with all aliases of the artist. The server already repeats a request that
 * MusicBrainz refuses as busy and then answers itself (artist.picture_lookup_unavailable); the
 * client sends it once (see src/api/retries.ts).
 */
export async function importArtistAliases(id: string): Promise<ArtistAliasPage | undefined> {
    return (
        await apiClient.POST('/api/v1/artists/{id}/aliases/musicbrainz-imports', {
            params: { path: { id } },
        })
    ).data
}
