import { beforeEach, describe, expect, it, vi } from 'vitest'

const put = vi.hoisted(() => vi.fn())

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'PUT /api/v1/albums/{id}/cover': (options) => put('album', options),
            'PUT /api/v1/tracks/{id}/cover': (options) => put('track', options),
        }),
    }
})

const { setLibraryCover } = await import('../api')

describe('setLibraryCover', () => {
    beforeEach(() => {
        put.mockReset()
        put.mockResolvedValue({ storage: 'MediaFolder' })
    })

    it('sends the picture with its own content type', async () => {
        const picture = new Uint8Array([0x89, 0x50]).buffer

        const cover = await setLibraryCover('album', 'a1', picture, 'image/png')
        await setLibraryCover('track', 't1', picture, 'image/webp')

        expect(put.mock.calls.map(([owner, options]) => [owner, options.params.path.id])).toEqual([
            ['album', 'a1'],
            ['track', 't1'],
        ])
        const [, options] = put.mock.calls[0]!
        expect(options.headers).toEqual({ 'Content-Type': 'image/png' })
        expect(options.body).toBeInstanceOf(Blob)
        expect(options.body).toMatchObject({ type: 'image/png', size: 2 })
        expect(options.bodySerializer(options.body)).toBe(options.body)
        expect(cover).toEqual({ storage: 'MediaFolder' })
    })
})
