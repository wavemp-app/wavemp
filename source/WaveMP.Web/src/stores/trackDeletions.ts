import { defineStore } from 'pinia'
import { ref, shallowRef } from 'vue'
import {
    deleteTrack,
    previewTrackDeletion,
    type TrackDeletionOutcome,
} from '@/admin/trackDeletionApi'
import { useReviewStore } from './review'

/**
 * The songs and files the admin deleted in this tab: the lists of songs leave the deleted songs
 * out until they load again, and pages that show the files of a song load them again when the
 * revision rises. The files themselves go into the trash on the server.
 */
export const useTrackDeletionsStore = defineStore('trackDeletions', () => {
    const review = useReviewStore()

    /** Songs deleted as a whole in this tab. */
    const deleted = shallowRef<ReadonlySet<string>>(new Set())
    /** Rises with every deletion, also of single files. */
    const revision = ref(0)

    function isDeleted(trackId: string | null | undefined): boolean {
        return !!trackId && deleted.value.has(trackId)
    }

    /** What deleting the song (without files) or the files of it removes. */
    function preview(trackId: string, fileIds?: readonly string[]): Promise<TrackDeletionOutcome> {
        return previewTrackDeletion(trackId, fileIds)
    }

    /**
     * Deletes the song (without files) or the files of it and remembers a song that left the
     * library; the review inbox loads its number of songs again.
     */
    async function remove(
        trackId: string,
        fileIds?: readonly string[],
    ): Promise<TrackDeletionOutcome> {
        const outcome = await deleteTrack(trackId, fileIds)
        const songGone =
            outcome.status === 'notFound' ||
            (outcome.status === 'done' && outcome.deletion.deletesSong)
        if (songGone) {
            deleted.value = new Set([...deleted.value, trackId])
            review.forget([trackId])
            void review.refreshCount()
        }

        if (songGone || outcome.status === 'done') {
            revision.value++
        }

        return outcome
    }

    return { deleted, revision, isDeleted, preview, remove }
})
