import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import type { TrackDeletion, TrackReview } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    previewTrackDeletion: vi.fn(),
    deleteTrack: vi.fn(),
}))

const reviewApi = vi.hoisted(() => ({
    listTrackReviews: vi.fn(),
    getTrackReviewSummary: vi.fn(),
    getTrackReview: vi.fn(),
    setTrackReview: vi.fn(),
    setTrackReviews: vi.fn(),
}))

vi.mock('@/admin/trackDeletionApi', () => api)
vi.mock('@/review/api', () => reviewApi)

const { useTrackDeletionsStore } = await import('../trackDeletions')
const { useReviewStore } = await import('../review')

function deletion(deletesSong: boolean): TrackDeletion {
    return fixture({ trackId: 'song', deletesSong, files: [], totalSizeBytes: 0 })
}

function item(trackId: string): TrackReview {
    return fixture({ trackId, title: trackId, status: 'Unreviewed' })
}

describe('track deletions store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of [...Object.values(api), ...Object.values(reviewApi)]) {
            mock.mockReset()
        }
        reviewApi.getTrackReviewSummary.mockResolvedValue({ unreviewedCount: 1 })
    })

    it('remembers a deleted song and takes it out of the review inbox', async () => {
        api.deleteTrack.mockResolvedValue({ status: 'done', deletion: deletion(true) })
        const review = useReviewStore()
        review.setQueue([item('song'), item('other')], {}, 2)
        const store = useTrackDeletionsStore()

        expect(await store.remove('song')).toEqual({ status: 'done', deletion: deletion(true) })

        expect(api.deleteTrack).toHaveBeenCalledWith('song', undefined)
        expect(store.isDeleted('song')).toBe(true)
        expect(store.isDeleted('other')).toBe(false)
        expect(store.revision).toBe(1)
        expect(review.queueIds).toEqual(['other'])
        expect(reviewApi.getTrackReviewSummary).toHaveBeenCalled()
    })

    it('keeps a song that keeps files, but counts the change', async () => {
        api.deleteTrack.mockResolvedValue({ status: 'done', deletion: deletion(false) })
        const store = useTrackDeletionsStore()

        await store.remove('song', ['mp3'])

        expect(api.deleteTrack).toHaveBeenCalledWith('song', ['mp3'])
        expect(store.isDeleted('song')).toBe(false)
        expect(store.revision).toBe(1)
    })

    it('takes a song that is gone already as deleted and changes nothing after a failure', async () => {
        api.deleteTrack
            .mockResolvedValueOnce({ status: 'notDeletable' })
            .mockResolvedValueOnce({ status: 'notFound' })
        const store = useTrackDeletionsStore()

        await store.remove('song')
        expect(store.isDeleted('song')).toBe(false)
        expect(store.revision).toBe(0)

        await store.remove('song')
        expect(store.isDeleted('song')).toBe(true)
        expect(store.revision).toBe(1)
    })
})
