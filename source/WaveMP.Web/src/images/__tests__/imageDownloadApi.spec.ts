import { beforeEach, describe, expect, it, vi } from 'vitest'

const post = vi.hoisted(() => vi.fn())

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'POST /api/v1/image-downloads': ({ body }) => post(body),
        }),
    }
})

const { downloadImage, ImageNotLoadedError } = await import('../imageDownloadApi')

describe('downloadImage', () => {
    beforeEach(() => {
        post.mockReset()
    })

    it('returns the picture the server loaded as a file of its format', async () => {
        post.mockResolvedValue(
            new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a, 1]).buffer,
        )

        const file = await downloadImage('https://example.org/covers/front.jpeg', 'mix')

        expect(post).toHaveBeenCalledWith({
            url: 'https://example.org/covers/front.jpeg',
            playlistId: 'mix',
        })
        expect(file.type).toBe('image/png')
        expect(file.name).toBe('front.png')
        expect(file.size).toBe(9)
    })

    it('names no playlist for admins', async () => {
        post.mockResolvedValue(new Uint8Array([0xff, 0xd8, 0xff, 0xe0]).buffer)

        await downloadImage('https://example.org/a.jpg')

        expect(post).toHaveBeenCalledWith({
            url: 'https://example.org/a.jpg',
            playlistId: undefined,
        })
    })

    it('refuses an answer that is no picture', async () => {
        post.mockResolvedValue(new TextEncoder().encode('<html>').buffer)

        await expect(downloadImage('https://example.org/a.jpg')).rejects.toBeInstanceOf(
            ImageNotLoadedError,
        )
        post.mockResolvedValue(undefined)
        await expect(downloadImage('https://example.org/a.jpg')).rejects.toBeInstanceOf(
            ImageNotLoadedError,
        )
    })
})
