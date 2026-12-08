// Requests of the import of playlists from files. The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/playlists/importApi')).

import { apiClient } from '@/api/client'
import type { ImportPlaylists, PlaylistImport, PlaylistImportPreview } from '@/api/generated/models'

/** Reads a playlist file and tells for every song whether the library has it; stores nothing. */
export function previewPlaylistImport(
    content: ArrayBuffer,
    fileName: string,
): Promise<PlaylistImportPreview | undefined> {
    return apiClient.api.v1.me.playlistImportPreviews.post(content, {
        queryParameters: { fileName },
    })
}

/** Creates playlists of the current profile; songs without file become wanted songs. */
export function importPlaylists(body: ImportPlaylists): Promise<PlaylistImport | undefined> {
    return apiClient.api.v1.me.playlistImports.post(body)
}
