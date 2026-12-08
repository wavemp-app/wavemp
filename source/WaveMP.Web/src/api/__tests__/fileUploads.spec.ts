import { readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'

// Every file the web app uploads, sent through the real generated client to a fake fetch: the
// request has to carry the content type of the file (the client sends application/octet-stream
// when a request configuration does not follow the content type, see fileUpload.ts).

const baseUrl = 'https://wavemp.test'

vi.mock('@/api/client', async () => {
    const actual = await vi.importActual<typeof import('../client')>('../client')
    return { apiClient: actual.createApiClient(baseUrl) }
})

const { setLibraryCover } = await import('@/library/api')
const { uploadOwnAlbumCover } = await import('@/admin/ownAlbumApi')
const { uploadPlaylistCover } = await import('@/playlists/api')
const { previewPlaylistImport } = await import('@/playlists/importApi')
const { convertRecapVideo } = await import('@/recaps/api')
const { uploadArtistPicture } = await import('@/library/artistPictureApi')
const { uploadAvatar } = await import('@/profiles/avatarApi')
const { useThemesStore } = await import('@/stores/themes')

interface SentRequest {
    readonly method: string
    readonly path: string
    readonly contentType: string | null
    readonly body: Uint8Array
}

const id = '6f9c4d1e-0000-4000-8000-000000000001'
const png = new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1, 2, 3])

let sent: SentRequest[] = []

function bytesOf(body: unknown): Uint8Array {
    if (body instanceof ArrayBuffer) {
        return new Uint8Array(body)
    }
    if (ArrayBuffer.isView(body)) {
        return new Uint8Array(body.buffer, body.byteOffset, body.byteLength)
    }
    return typeof body === 'string' ? new TextEncoder().encode(body) : new Uint8Array(0)
}

/** Answers like the API: JSON for most requests, an MP4 video for a recap video. */
function answer(method: string, requestPath: string): Response {
    if (requestPath === '/api/v1/me/recap-videos') {
        return new Response(new Uint8Array([0, 0, 0, 24]), {
            status: 200,
            headers: { 'Content-Type': 'video/mp4' },
        })
    }

    const json =
        method === 'GET' && requestPath === '/api/v1/themes'
            ? { items: [], offset: 0, limit: 100, total: 0 }
            : { id }
    return new Response(JSON.stringify(json), {
        status: 200,
        headers: { 'Content-Type': 'application/json; charset=utf-8' },
    })
}

async function fakeFetch(input: RequestInfo | URL, init?: RequestInit): Promise<Response> {
    const url = new URL(String(input instanceof Request ? input.url : input))
    const method = (init?.method ?? 'GET').toUpperCase()
    sent.push({
        method,
        path: url.pathname,
        contentType: new Headers(init?.headers).get('content-type'),
        body: bytesOf(init?.body),
    })
    return answer(method, url.pathname)
}

/** The one request of the upload (the themes store also loads the list again afterwards). */
function upload(): SentRequest {
    const uploads = sent.filter((request) => request.method !== 'GET')
    expect(uploads).toHaveLength(1)
    return uploads[0]!
}

/** The content type of the file part of a multipart body. */
function partType(request: SentRequest): string | undefined {
    const headers = new TextDecoder()
        .decode(request.body)
        .split(/\r\n\r\n/)
        .find((part) => /name="file"/.test(part))
    return /^Content-Type: ([^\r\n]+)/im.exec(headers ?? '')?.[1]?.trim()
}

interface UploadCase {
    readonly method: 'POST' | 'PUT'
    readonly path: string
    /** Content type of the request; for multipart/form-data that of the file part. */
    readonly type: string
    readonly multipart?: boolean
    readonly send: () => Promise<unknown>
}

/** Each operation of the API with a file as body, by its operationId, and how the app sends it. */
const uploads: Record<string, UploadCase> = {
    SetAlbumCover: {
        method: 'PUT',
        path: `/api/v1/albums/${id}/cover`,
        type: 'image/png',
        send: () => setLibraryCover('album', id, png.slice().buffer, 'image/png'),
    },
    SetTrackCover: {
        method: 'PUT',
        path: `/api/v1/tracks/${id}/cover`,
        type: 'image/webp',
        send: () => setLibraryCover('track', id, png.slice().buffer, 'image/webp'),
    },
    SetOwnAlbumCover: {
        method: 'PUT',
        path: `/api/v1/own-albums/${id}/cover`,
        type: 'image/jpeg',
        send: () => uploadOwnAlbumCover(id, png.slice().buffer, 'image/jpeg'),
    },
    SetMyPlaylistCover: {
        method: 'PUT',
        path: `/api/v1/me/playlists/${id}/cover`,
        type: 'image/png',
        send: () => uploadPlaylistCover(id, png.slice().buffer, 'image/png'),
    },
    // The server reads the file itself (M3U, CSV or XML), so the body is a stream of bytes.
    PreviewMyPlaylistImport: {
        method: 'POST',
        path: '/api/v1/me/playlist-import-previews',
        type: 'application/octet-stream',
        send: () => previewPlaylistImport(png.slice().buffer, 'mix.m3u'),
    },
    ConvertMyRecapVideo: {
        method: 'POST',
        path: '/api/v1/me/recap-videos',
        type: 'video/webm',
        send: () => convertRecapVideo(new Blob([png], { type: 'video/webm;codecs=vp9,opus' })),
    },
    InstallTheme: {
        method: 'POST',
        path: '/api/v1/themes',
        type: 'application/zip',
        send: () => useThemesStore().install(png.slice().buffer),
    },
    ReplaceTheme: {
        method: 'PUT',
        path: `/api/v1/themes/${id}`,
        type: 'application/zip',
        send: () => useThemesStore().replace(id, png.slice().buffer),
    },
    UploadArtistPicture: {
        method: 'PUT',
        path: `/api/v1/artists/${id}/uploaded-picture`,
        type: 'image/png',
        multipart: true,
        send: () => uploadArtistPicture(id, new Blob([png], { type: 'image/png' }), 'artist.png'),
    },
    SetMyAvatar: {
        method: 'PUT',
        path: '/api/v1/me/avatar',
        type: 'image/webp',
        multipart: true,
        send: () =>
            uploadAvatar({ kind: 'me' }, new Blob([png], { type: 'image/webp' }), 'me.webp'),
    },
    SetUserAvatar: {
        method: 'PUT',
        path: `/api/v1/users/${id}/avatar`,
        type: 'image/jpeg',
        multipart: true,
        send: () =>
            uploadAvatar({ kind: 'user', id }, new Blob([png], { type: 'image/jpeg' }), 'u.jpg'),
    },
}

/** The operationIds of the OpenAPI document whose request body is not JSON. */
function fileOperations(): string[] {
    // Not new URL(..., import.meta.url): Vite rewrites that pattern into an asset URL.
    const file = path.resolve(
        path.dirname(fileURLToPath(import.meta.url)),
        '../../../../WaveMP.Service/openapi.json',
    )
    const document = JSON.parse(readFileSync(file, 'utf8')) as {
        paths: Record<
            string,
            Record<string, { operationId?: string; requestBody?: { content?: object } }>
        >
    }
    return Object.values(document.paths)
        .flatMap((operations) => Object.values(operations))
        .filter((operation) =>
            Object.keys(operation.requestBody?.content ?? {}).some(
                (type) => !type.includes('json'),
            ),
        )
        .map((operation) => operation.operationId ?? '')
        .sort()
}

describe('file uploads', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        sent = []
        vi.stubGlobal('fetch', vi.fn(fakeFetch))
    })

    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('covers every operation of the API that takes a file', () => {
        expect(Object.keys(uploads).sort()).toEqual(fileOperations())
    })

    it.each(Object.entries(uploads))('%s sends the content type of the file', async (_, entry) => {
        await entry.send()

        const request = upload()
        expect(request.method).toBe(entry.method)
        expect(request.path).toBe(entry.path)
        if (entry.multipart) {
            expect(request.contentType).toMatch(/^multipart\/form-data; boundary=/)
            expect(partType(request)).toBe(entry.type)
        } else {
            expect(request.contentType).toBe(entry.type)
            expect(request.body).toEqual(png)
        }
    })
})
