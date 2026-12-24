// Requests of the import of a library file of another player (Library.xml of the Apple music app
// or of iTunes). The only place of the web app that calls these endpoints, so components and tests
// can replace it as a whole (vi.mock('@/libraryImports/api')).

import { apiClient } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import type { LibraryImport } from '@/api/generated/schema'

/** What an import takes over and what the server leaves out; each part can be switched off. */
export interface LibraryImportParts {
    readonly playlists: boolean
    readonly ratings: boolean
    readonly plays: boolean
    readonly datesAdded: boolean
}

/** Reads the file and tells what an import would take over; stores nothing. */
export async function previewLibraryImport(
    content: ArrayBuffer,
): Promise<LibraryImport | undefined> {
    // The server reads the XML itself, so the body is a stream of bytes.
    return (
        await apiClient.POST('/api/v1/me/library-import-previews', {
            ...fileBody(content, 'application/octet-stream'),
        })
    ).data
}

/** Imports the file for the current profile with the chosen parts; the server reads it again. */
export async function importLibrary(
    content: ArrayBuffer,
    parts: LibraryImportParts,
): Promise<LibraryImport | undefined> {
    return (
        await apiClient.POST('/api/v1/me/library-imports', {
            params: { query: { ...parts } },
            ...fileBody(content, 'application/octet-stream'),
        })
    ).data
}
