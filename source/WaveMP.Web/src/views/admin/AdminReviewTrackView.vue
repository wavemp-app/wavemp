<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { type MediaFile, type Track, type TrackReviewState } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'
import { statusOf } from '@/api/problems'
import AdminNav from '@/components/admin/AdminNav.vue'
import TrackDeleteDialog from '@/components/admin/TrackDeleteDialog.vue'
import TrackDuplicatesPanel from '@/components/admin/TrackDuplicatesPanel.vue'
import TrackSplitDialog from '@/components/admin/TrackSplitDialog.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import CoverSourceFields from '@/components/library/CoverSourceFields.vue'
import DetailHeader from '@/components/library/DetailHeader.vue'
import LibraryCover from '@/components/library/LibraryCover.vue'
import MetaItem from '@/components/library/MetaItem.vue'
import TrackFileList from '@/components/library/TrackFileList.vue'
import TrackMetadataForm from '@/components/library/TrackMetadataForm.vue'
import ReviewActions from '@/components/review/ReviewActions.vue'
import ReviewNav from '@/components/review/ReviewNav.vue'
import ReviewTagHints from '@/components/review/ReviewTagHints.vue'
import { useDetailTitle } from '@/composables/useDetailTitle'
import { useFormat } from '@/composables/useFormat'
import { getTrack, listTrackFiles } from '@/library/api'
import { getTrackReview } from '@/review/api'
import { nextOpenId, reviewPosition } from '@/review/inbox'
import { useReviewStore } from '@/stores/review'
import { useSessionStore } from '@/stores/session'

/**
 * Admin page of one song of the review inbox: its metadata in the metadata editor and the
 * actions of the review. "Save and mark as reviewed" writes the changed tags (nothing if nothing
 * changed) and marks the song as reviewed, "Mark as reviewed" marks it without changes, "Skip"
 * leaves it unreviewed. After each action the next unreviewed song of the list opens in its place
 * (the history keeps one entry, so back returns to the list at its position). Previous and next
 * go through the list without changing anything. Where the admin may delete songs, the files of
 * the song follow the editor with a delete button each (e.g. for a bad audio file), and "Delete
 * song" deletes the whole song; both ask first. A deleted song gives way to the next one.
 * Where the admin may merge songs, the page lists the possible duplicates of the song to merge or
 * dismiss them and the songs marked as "not the same song" (TrackDuplicatesPanel), and "Split"
 * splits files off into a new song (TrackSplitDialog). A song merged into another one gives way
 * to that song. The picture of the song follows the editor with its picture search
 * (CoverSourceFields): a picture chosen there (a file, a paste, an address, a release found online
 * or the embedded cover to keep) is written as Song.jpg by "Save and mark as reviewed" before the
 * song is marked, or at once by its own button.
 */
const props = defineProps<{
    id: string
}>()

const { t } = useI18n()
const router = useRouter()
const format = useFormat()
const review = useReviewStore()
const session = useSessionStore()
const formId = useId()
const metadataTitleId = useId()
const filesTitleId = useId()

const track = ref<Track | null>(null)
const reviewState = ref<TrackReviewState | null>(null)
const status = ref<'loading' | 'ready' | 'notFound' | 'error'>('loading')
const busy = ref(false)
const finished = ref(false)
const error = ref<string | null>(null)
const editor = ref<InstanceType<typeof TrackMetadataForm> | null>(null)
const coverSource = ref<InstanceType<typeof CoverSourceFields> | null>(null)
const files = ref<MediaFile[]>([])
const canDelete = computed(() => session.can('DeleteSongs'))
const canMerge = computed(() => session.can('MergeSongs'))
/** Files the open delete dialog asks about; none deletes the whole song. */
const deletingFileIds = ref<readonly string[]>([])
const deleting = ref(false)
const splitting = ref(false)
let generation = 0

function loadFiles(): Promise<MediaFile[]> {
    return canDelete.value || canMerge.value
        ? fetchAllPages((offset, limit) => listTrackFiles(props.id, { offset, limit }))
        : Promise.resolve([])
}

async function load(): Promise<void> {
    const current = ++generation
    status.value = 'loading'
    finished.value = false
    error.value = null
    try {
        const [loadedTrack, loadedState, loadedFiles] = await Promise.all([
            getTrack(props.id),
            getTrackReview(props.id),
            loadFiles(),
            review.ensureQueue(props.id).catch(() => undefined),
        ])
        if (current !== generation) {
            return
        }

        track.value = loadedTrack ?? null
        files.value = loadedFiles
        reviewState.value = loadedState ?? null
        status.value = loadedTrack && loadedState ? 'ready' : 'notFound'
    } catch (failure) {
        if (current === generation) {
            status.value = statusOf(failure) === 404 ? 'notFound' : 'error'
        }
    }
}

watch(() => props.id, load, { immediate: true })

useDetailTitle(() => (status.value === 'ready' ? track.value?.title : null))

const position = computed(() => reviewPosition(review.queueIds, props.id))
const queueItem = computed(() => review.queue.find((item) => item.trackId === props.id))
const isReviewed = computed(
    () => reviewState.value?.status === 'Reviewed' || review.reviewed.has(props.id),
)
const reviewText = computed(() => {
    const state = reviewState.value
    if (!isReviewed.value) {
        return t('reviewInbox.unreviewed')
    }

    const date = state?.reviewedAt ? format.date(state.reviewedAt) : null
    if (state?.reviewedBy?.name && date) {
        return t('reviewInbox.reviewedBy', { name: state.reviewedBy.name, date })
    }
    return t('reviewInbox.reviewed')
})
const canSave = computed(
    () => !!editor.value?.editable && !editor.value.saving && !coverSource.value?.busy,
)

function open(id: string): void {
    void router.replace({ name: 'admin-review-track', params: { id } })
}

/** The next unreviewed song after this one, loading the next page of the list if needed. */
async function nextOpen(): Promise<string | null> {
    const next = nextOpenId(review.queueIds, props.id, review.reviewed)
    if (next || !review.queueHasMore) {
        return next
    }

    await review.loadMoreQueue()
    return nextOpenId(review.queueIds, props.id, review.reviewed)
}

async function advance(): Promise<void> {
    let next: string | null = null
    try {
        next = await nextOpen()
    } catch {
        error.value = t('reviewInbox.errors.loadNext')
        return
    }

    if (next) {
        open(next)
    } else {
        finished.value = true
    }
}

async function markAndAdvance(): Promise<void> {
    if (busy.value) {
        return
    }

    busy.value = true
    error.value = null
    try {
        await review.markReviewed(props.id)
        await advance()
    } catch {
        error.value = t('reviewInbox.errors.markFailed')
    } finally {
        busy.value = false
    }
}

async function skip(): Promise<void> {
    if (busy.value) {
        return
    }

    busy.value = true
    error.value = null
    try {
        await advance()
    } finally {
        busy.value = false
    }
}

async function goNext(): Promise<void> {
    if (!position.value.next && review.queueHasMore) {
        try {
            await review.loadMoreQueue()
        } catch {
            error.value = t('reviewInbox.errors.loadNext')
            return
        }
    }

    if (position.value.next) {
        open(position.value.next)
    }
}

function askDelete(fileIds: readonly string[]): void {
    deletingFileIds.value = fileIds
    deleting.value = true
}

/** A deleted song gives way to the next unreviewed one; otherwise its files load again. */
async function deleted(songGone: boolean): Promise<void> {
    if (songGone) {
        await advance()
        return
    }

    const current = generation
    try {
        const loadedFiles = await loadFiles()
        if (current === generation) {
            files.value = loadedFiles
        }
    } catch {
        error.value = t('reviewInbox.errors.loadFiles')
    }
}

/** A song merged into another one gives way to that song; otherwise the page loads again. */
function merged(trackId: string): void {
    if (trackId !== props.id) {
        open(trackId)
    } else {
        void load()
    }
}

/** Writes a chosen picture after the tags, then marks the song; a failed picture keeps the page. */
async function saveAndAdvance(): Promise<void> {
    if (busy.value) {
        return
    }

    if ((await coverSource.value?.save()) === 'failed') {
        return
    }

    await markAndAdvance()
}

/** A new picture: the header shows it (the song may have had none before). */
async function coverSaved(): Promise<void> {
    const current = generation
    try {
        const loaded = await getTrack(props.id)
        if (current === generation && loaded) {
            track.value = loaded
        }
    } catch {
        // The header keeps the cover it had; the section shows the new picture.
    }
}

function goPrevious(): void {
    if (position.value.previous) {
        open(position.value.previous)
    }
}
</script>

<template>
    <div
        data-part="view"
        data-view="admin-review-track"
        :aria-busy="status === 'loading' || busy ? 'true' : undefined"
    >
        <AdminNav />
        <div v-if="status === 'notFound'" data-part="empty-state">
            <p data-part="empty-state-text">{{ t('library.trackNotFound') }}</p>
            <BaseLink :to="{ name: 'admin-review' }">{{ t('reviewInbox.toInbox') }}</BaseLink>
        </div>
        <div v-else-if="status === 'error'" data-part="empty-state">
            <p data-part="empty-state-title">{{ t('reviewInbox.loadTrackError') }}</p>
            <BaseButton :label="t('library.retry')" @click="load" />
        </div>
        <div v-else-if="finished" data-part="empty-state" data-state="finished">
            <p data-part="empty-state-title">{{ t('reviewInbox.finished') }}</p>
            <p data-part="empty-state-text">{{ t('reviewInbox.finishedText') }}</p>
            <BaseLink :to="{ name: 'admin-review' }">{{ t('reviewInbox.toInbox') }}</BaseLink>
        </div>
        <template v-else-if="status === 'ready' && track">
            <DetailHeader :title="track.title ?? ''" :back="{ name: 'admin-review' }">
                <template #media>
                    <LibraryCover kind="track" :id="track.id" :available="!!track.hasCover" />
                </template>
                <MetaItem v-if="track.artist?.name" field="artist" :label="t('list.artist')">
                    {{ track.artist.name }}
                </MetaItem>
                <MetaItem v-if="track.album?.title" field="album" :label="t('list.album')">
                    {{ track.album.title }}
                </MetaItem>
                <MetaItem field="review-status" :label="t('reviewInbox.status')">
                    {{ reviewText }}
                </MetaItem>
                <MetaItem field="track" :label="t('adminFiles.song')">
                    <BaseLink :to="{ name: 'library-track', params: { id: track.id ?? id } }">
                        {{ t('adminFiles.openSong') }}
                    </BaseLink>
                </MetaItem>
                <ReviewTagHints :tags="queueItem?.missingTags" />
            </DetailHeader>
            <BaseAlert v-if="error" tone="error" :message="error" />
            <section data-part="section" data-item="metadata" :aria-labelledby="metadataTitleId">
                <h2 :id="metadataTitleId" data-part="section-title">
                    {{ t('reviewInbox.metadataTitle') }}
                </h2>
                <TrackMetadataForm
                    ref="editor"
                    :track-id="id"
                    :form-id="formId"
                    @saved="saveAndAdvance"
                    @unchanged="saveAndAdvance"
                />
            </section>
            <CoverSourceFields
                ref="coverSource"
                owner="track"
                :id="track.id ?? id"
                @saved="coverSaved"
            />
            <section
                v-if="canDelete || canMerge"
                data-part="section"
                data-item="files"
                :aria-labelledby="filesTitleId"
            >
                <h2 :id="filesTitleId" data-part="section-title">
                    {{ t('reviewInbox.filesTitle') }}
                </h2>
                <TrackFileList
                    :files="files"
                    :label="t('reviewInbox.filesTitle')"
                    :deletable="canDelete"
                    :busy="busy"
                    @delete="(file) => file.id && askDelete([file.id])"
                />
                <BaseButton
                    v-if="canMerge"
                    data-item="split-track"
                    icon="split-song"
                    :label="t('trackSplit.open')"
                    :disabled="busy"
                    @click="splitting = true"
                />
            </section>
            <TrackDuplicatesPanel v-if="canMerge" :track-id="track.id ?? id" @merged="merged" />
            <ReviewActions
                :form-id="formId"
                :can-save="canSave"
                :busy="busy"
                :can-delete="canDelete"
                @mark-reviewed="markAndAdvance"
                @skip="skip"
                @delete="askDelete([])"
            />
            <TrackDeleteDialog
                v-if="deleting"
                v-model:open="deleting"
                :track-id="track.id ?? id"
                :title="track.title"
                :file-ids="deletingFileIds"
                @deleted="deleted"
            />
            <TrackSplitDialog
                v-if="splitting"
                v-model:open="splitting"
                :track-id="track.id ?? id"
                :title="track.title"
                @split="load"
            />
            <ReviewNav
                :index="position.index"
                :count="review.queue.length"
                :has-previous="!!position.previous"
                :has-next="!!position.next || review.queueHasMore"
                :busy="busy"
                @previous="goPrevious"
                @next="goNext"
            />
        </template>
    </div>
</template>
