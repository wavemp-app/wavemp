// Requests that load pictures from addresses. The only place of the web app that calls the
// endpoint of the image downloads, so components and tests can replace it as a whole
// (vi.mock('@/images/imageDownloadApi')).

import { apiClient } from '@/api/client'
import { imageFileNameOf, imageTypeOf } from './imageSource'

/** Thrown when the server answered, but not with a picture WaveMP accepts. */
export class ImageNotLoadedError extends Error {
    constructor() {
        super('The picture could not be loaded.')
        this.name = 'ImageNotLoadedError'
    }
}

/**
 * Lets the server load the picture of an address once and returns it as a file, to be set like a
 * chosen file. Admins load pictures for everything; the owner of a playlist names it for its cover.
 * Every failure of the address is the same problem (image.not_loaded).
 */
export async function downloadImage(url: string, playlistId?: string | null): Promise<File> {
    const { data } = await apiClient.POST('/api/v1/image-downloads', {
        body: { url, playlistId: playlistId ?? undefined },
        parseAs: 'arrayBuffer',
    })
    const bytes = new Uint8Array(data ?? new ArrayBuffer(0))
    const type = imageTypeOf(bytes)
    if (!type) {
        throw new ImageNotLoadedError()
    }

    return new File([bytes], imageFileNameOf(url, type), { type })
}
