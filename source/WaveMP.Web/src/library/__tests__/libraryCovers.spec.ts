import { beforeEach, describe, expect, it, vi } from 'vitest'

const put = vi.hoisted(() => vi.fn())
const byId = vi.hoisted(() => vi.fn(() => ({ cover: { put } })))

vi.mock('@/api/client', () => ({
    apiClient: { api: { v1: { albums: { byId }, tracks: { byId } } } },
}))

const { setLibraryCover } = await import('../api')

describe('setLibraryCover', () => {
    beforeEach(() => {
        put.mockReset()
        byId.mockClear()
        put.mockResolvedValue({ storage: 'MediaFolder' })
    })

    it('sends the picture with its own content type', async () => {
        const picture = new Uint8Array([0x89, 0x50]).buffer

        const cover = await setLibraryCover('album', 'a1', picture, 'image/png')

        expect(byId).toHaveBeenCalledWith('a1')
        // The generated client ignores the content type without a request configuration after it.
        expect(put).toHaveBeenCalledWith(picture, 'image/png', {})
        expect(cover).toEqual({ storage: 'MediaFolder' })
    })
})
