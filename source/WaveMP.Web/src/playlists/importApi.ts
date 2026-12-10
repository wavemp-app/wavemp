// Requests of the import of playlists from files. The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/playlists/importApi')).

import { apiClient } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type { ImportPlaylists, PlaylistImport, PlaylistImportPreview } from '@/api/generated/schema'

/** Reads a playlist file and tells for every song whether the library has it; stores nothing. */
export async function previewPlaylistImport(
    content: ArrayBuffer,
    fileName: string,
): Promise<PlaylistImportPreview | undefined> {
    // The server reads the file itself (M3U, CSV or XML), so the body is a stream of bytes.
    return (
        await apiClient.POST('/api/v1/me/playlist-import-previews', {
            params: { query: { fileName } },
            ...fileBody(content, 'application/octet-stream'),
        })
    ).data
}

/** Creates playlists of the current profile; songs without file become wanted songs. */
export async function importPlaylists(body: ImportPlaylists): Promise<PlaylistImport | undefined> {
    return (await apiClient.POST('/api/v1/me/playlist-imports', { body })).data
}
