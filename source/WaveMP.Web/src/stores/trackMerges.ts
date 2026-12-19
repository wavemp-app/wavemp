import { defineStore } from 'pinia'
import { ref } from 'vue'
import {
    mergeTracks,
    previewTrackMerge,
    previewTrackSplit,
    splitTrack,
    type TrackMergeOutcome,
    type TrackMergeRequest,
    type TrackSplitOutcome,
    type TrackSplitRequest,
} from '@/admin/trackMergeApi'
import { useReviewStore } from './review'
import { useTrackDeletionsStore } from './trackDeletions'

/**
 * Merges and splits of songs in this tab: songs merged into another one leave the lists of songs
 * (like deleted songs), and pages that show the files or duplicates of a song load them again when
 * the revision rises.
 */
export const useTrackMergesStore = defineStore('trackMerges', () => {
    const deletions = useTrackDeletionsStore()
    const review = useReviewStore()

    /** Rises with every merge and split. */
    const revision = ref(0)

    function previewMerge(request: TrackMergeRequest): Promise<TrackMergeOutcome> {
        return previewTrackMerge(request)
    }

    /** Merges the songs; the songs that go leave the lists of songs. */
    async function merge(request: TrackMergeRequest): Promise<TrackMergeOutcome> {
        const outcome = await mergeTracks(request)
        if (outcome.status === 'done') {
            deletions.leave(
                outcome.merge.tracks.filter((track) => !track.stays).map((track) => track.trackId),
            )
            revision.value++
        }

        return outcome
    }

    function previewSplit(trackId: string, request: TrackSplitRequest): Promise<TrackSplitOutcome> {
        return previewTrackSplit(trackId, request)
    }

    /** Splits files off into a new song; the review inbox counts the new song. */
    async function split(trackId: string, request: TrackSplitRequest): Promise<TrackSplitOutcome> {
        const outcome = await splitTrack(trackId, request)
        if (outcome.status === 'done') {
            void review.refreshCount()
            revision.value++
        }

        return outcome
    }

    return { revision, previewMerge, merge, previewSplit, split }
})
