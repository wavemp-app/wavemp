// Requests of the import of playlists from files. The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/playlists/importApi')).

import { apiClient } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type {
    ImportPlaylists,
    PlaylistImport,
    PlaylistImportPreset,
    PlaylistImportPreview,
    PlaylistMapping,
    PlaylistMappingRequest,
    PlaylistUpload,
} from '@/api/generated/schema'

/**
 * Uploads a playlist file once; the server reads it and, for a table, proposes a mapping. The
 * upload is kept for a while for the mapping and the preview.
 */
export async function uploadPlaylistFile(
    content: ArrayBuffer,
    fileName: string,
): Promise<PlaylistUpload | undefined> {
    // The server reads the file itself, so the body is a stream of bytes.
    return (
        await apiClient.POST('/api/v1/me/playlist-uploads', {
            params: { query: { fileName } },
            ...fileBody(content, 'application/octet-stream'),
        })
    ).data
}

/** The table of an upload read with a mapping: its columns and the first songs (live preview). */
export async function previewPlaylistMapping(
    id: string,
    body: PlaylistMappingRequest,
): Promise<PlaylistMapping | undefined> {
    return (
        await apiClient.POST('/api/v1/me/playlist-uploads/{id}/mapping-previews', {
            params: { path: { id } },
            body,
        })
    ).data
}

/** The playlists of an upload with what an import does with each song; stores nothing. */
export async function previewPlaylistUploadImport(
    id: string,
    body: PlaylistMappingRequest,
): Promise<PlaylistImportPreview | undefined> {
    return (
        await apiClient.POST('/api/v1/me/playlist-uploads/{id}/import-previews', {
            params: { path: { id } },
            body,
        })
    ).data
}

/** Forgets an upload, e.g. when the dialog closes. */
export async function deletePlaylistUpload(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/playlist-uploads/{id}', { params: { path: { id } } })
}

/** Saves the mapping of an upload as a personal preset. */
export async function savePlaylistImportPreset(
    id: string,
    name: string,
    mapping: PlaylistMappingRequest,
): Promise<PlaylistImportPreset | undefined> {
    return (
        await apiClient.POST('/api/v1/me/playlist-uploads/{id}/presets', {
            params: { path: { id } },
            body: { name, mapping },
        })
    ).data
}

/** The presets of the profile: the shipped ones, then its personal ones (at most 100 of all). */
export async function listPlaylistImportPresets(): Promise<PlaylistImportPreset[]> {
    return (
        (
            await apiClient.GET('/api/v1/me/playlist-import-presets', {
                params: { query: { limit: 100 } },
            })
        ).data?.items ?? []
    )
}

/** Deletes a personal preset. */
export async function deletePlaylistImportPreset(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/playlist-import-presets/{id}', {
        params: { path: { id } },
    })
}

/** Creates playlists of the current profile; songs without file become wanted songs. */
export async function importPlaylists(body: ImportPlaylists): Promise<PlaylistImport | undefined> {
    return (await apiClient.POST('/api/v1/me/playlist-imports', { body })).data
}
