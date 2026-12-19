import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import type { TrackMerge, TrackReview, TrackSplit } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    previewTrackMerge: vi.fn(),
    mergeTracks: vi.fn(),
    previewTrackSplit: vi.fn(),
    splitTrack: vi.fn(),
}))

const reviewApi = vi.hoisted(() => ({
    listTrackReviews: vi.fn(),
    getTrackReviewSummary: vi.fn(),
    getTrackReview: vi.fn(),
    setTrackReview: vi.fn(),
    setTrackReviews: vi.fn(),
}))

vi.mock('@/admin/trackMergeApi', () => api)
vi.mock('@/review/api', () => reviewApi)

const { useTrackMergesStore } = await import('../trackMerges')
const { useTrackDeletionsStore } = await import('../trackDeletions')
const { useReviewStore } = await import('../review')

const merge = fixture<TrackMerge>({
    trackId: 'video',
    tracks: [
        { trackId: 'video', stays: true },
        { trackId: 'audio', stays: false },
    ],
})

function item(trackId: string): TrackReview {
    return fixture({ trackId, title: trackId, status: 'Unreviewed' })
}

describe('track merges store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of [...Object.values(api), ...Object.values(reviewApi)]) {
            mock.mockReset()
        }
        reviewApi.getTrackReviewSummary.mockResolvedValue({ unreviewedCount: 1 })
    })

    it('takes the songs merged into another one out of the lists', async () => {
        api.mergeTracks.mockResolvedValue({ status: 'done', merge })
        const review = useReviewStore()
        review.setQueue([item('audio'), item('video')], {}, 2)
        const store = useTrackMergesStore()

        await store.merge({ trackIds: ['audio', 'video'] })

        const deletions = useTrackDeletionsStore()
        expect(deletions.isDeleted('audio')).toBe(true)
        expect(deletions.isDeleted('video')).toBe(false)
        expect(review.queueIds).toEqual(['video'])
        expect(store.revision).toBe(1)
        expect(reviewApi.getTrackReviewSummary).toHaveBeenCalled()
    })

    it('changes nothing when a merge fails', async () => {
        api.mergeTracks.mockResolvedValue({ status: 'nameTaken' })
        const store = useTrackMergesStore()

        expect(await store.merge({ trackIds: ['audio', 'video'] })).toEqual({ status: 'nameTaken' })

        expect(useTrackDeletionsStore().deleted.size).toBe(0)
        expect(store.revision).toBe(0)
    })

    it('counts the new song of a split in the review inbox', async () => {
        api.splitTrack.mockResolvedValue({
            status: 'done',
            split: fixture<TrackSplit>({ newTrackId: 'new' }),
        })
        const store = useTrackMergesStore()

        await store.split('song', { fileIds: ['mkv'] })

        expect(api.splitTrack).toHaveBeenCalledWith('song', { fileIds: ['mkv'] })
        expect(store.revision).toBe(1)
        expect(reviewApi.getTrackReviewSummary).toHaveBeenCalled()
    })
})
