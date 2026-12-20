<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
    type TrackMetadataBatchResult,
    type TrackReview,
    type TrackReviewSort,
} from '@/api/generated/schema'
import type { PageLike } from '@/api/paging'
import AdminNav from '@/components/admin/AdminNav.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import LoadMore from '@/components/library/LoadMore.vue'
import type { SelectionMode } from '@/components/base/selection'
import ReviewBatchEditor from '@/components/review/ReviewBatchEditor.vue'
import ReviewBulkBar from '@/components/review/ReviewBulkBar.vue'
import ReviewFilters from '@/components/review/ReviewFilters.vue'
import ReviewList from '@/components/review/ReviewList.vue'
import ProtectedFileList from '@/components/review/ProtectedFileList.vue'
import { usePagedList } from '@/composables/usePagedList'
import { searchDelay } from '@/composables/useSearchField'
import { normalizeQuery } from '@/library/search'
import { listProtectedFiles, listTrackReviews, type TrackReviewQuery } from '@/review/api'
import {
    chooseAllInOrder,
    chooseInOrder,
    emptyOrderedSelection,
    pruneOrdered,
    type OrderedSelection,
} from '@/review/batch'
import { openIds, reviewFilterQuery, type ReviewFilter } from '@/review/inbox'
import { useReviewStore } from '@/stores/review'

/**
 * Admin page: the review inbox with every song whose metadata nobody has checked yet, filtered by
 * missing tags, sorted and searched. A song opens in the metadata editor of the inbox, which goes
 * on to the next song after each review. Kept alive in the background, so back returns to the
 * same list at the same position; songs reviewed meanwhile stay in it, marked as reviewed, until
 * the list loads again. Songs are selected with their checkboxes, a click (Ctrl, Cmd or Shift for
 * more) or, on phones, in the selection mode; the selected songs are marked as reviewed at once or
 * edited together in the editor of several songs (ReviewBatchEditor), which follows the selection
 * in the order it was made. Songs written by it are marked as edited until the list loads again.
 * Copy-protected files, which no song plays, are listed above the inbox while there are any.
 */
const { t } = useI18n()
const titleId = useId()
const protectedTitleId = useId()
const review = useReviewStore()
const protectedFiles = usePagedList(listProtectedFiles)
void protectedFiles.reload()

const filter = ref<ReviewFilter>('all')
const sort = ref<TrackReviewSort>('FirstSeenAt')
const search = ref('')
const query = ref('')
const chosen = shallowRef<OrderedSelection>(emptyOrderedSelection)
const selecting = ref(false)
const editing = ref(false)
/** Songs the editor of several songs wrote since the list was loaded. */
const edited = shallowRef<ReadonlySet<string>>(new Set())
const marking = ref(false)
const error = ref<string | null>(null)
let timer: ReturnType<typeof setTimeout> | undefined

function currentQuery(): TrackReviewQuery {
    return {
        sort: sort.value,
        ...reviewFilterQuery(filter.value),
        ...(query.value ? { q: query.value } : {}),
    }
}

/**
 * Songs reviewed since the list was loaded have left the unreviewed songs of the server, but stay
 * in the list: the next page starts after the songs that are still unreviewed, and the total
 * counts the reviewed ones the list shows.
 */
async function fetchPage(
    offset: number,
    limit: number,
): Promise<PageLike<TrackReview> | undefined> {
    if (offset === 0) {
        return listTrackReviews({ ...currentQuery(), offset, limit })
    }

    const loaded = list.items.value
    const shown = loaded.length - openIds(loaded, review.reviewed).length
    const page = await listTrackReviews({ ...currentQuery(), offset: offset - shown, limit })
    const known = new Set(loaded.map((item) => item.trackId))
    return {
        items: (page?.items ?? []).filter((item) => !known.has(item.trackId)),
        total: (page?.total ?? 0) + shown,
    }
}

const list = usePagedList(fetchPage)

function reload(): Promise<void> {
    chosen.value = emptyOrderedSelection
    editing.value = false
    edited.value = new Set()
    error.value = null
    void review.refreshCount()
    return list.reload()
}

watch([filter, sort], () => void reload())
watch(search, (value) => {
    clearTimeout(timer)
    timer = setTimeout(() => {
        const next = normalizeQuery(value)
        if (next !== query.value) {
            query.value = next
            void reload()
        }
    }, searchDelay)
})

// The page of a song goes through the list this page shows.
watch(
    () => list.items.value,
    (items) => review.setQueue(items, currentQuery(), list.total.value),
)

void reload()
onBeforeUnmount(() => clearTimeout(timer))

const selectable = computed(() => openIds(list.items.value, review.reviewed))
/** The selection without songs that were reviewed meanwhile or left the list, in its order. */
const order = computed(() => pruneOrdered(chosen.value, selectable.value).ids)
const selection = computed<ReadonlySet<string>>(() => new Set(order.value))
const filtered = computed(() => filter.value !== 'all' || query.value !== '')

// The editor closes when the last selected song leaves the selection.
watch(order, (ids) => {
    if (ids.length === 0) {
        editing.value = false
    }
})

function select(trackId: string, on: boolean): void {
    if (on !== selection.value.has(trackId)) {
        chosen.value = chooseInOrder(chosen.value, selectable.value, trackId, 'toggle')
    }
}

function choose(trackId: string, mode: SelectionMode): void {
    chosen.value = chooseInOrder(chosen.value, selectable.value, trackId, mode)
}

function selectAll(on: boolean): void {
    chosen.value = on ? chooseAllInOrder(selectable.value) : emptyOrderedSelection
}

function toggleEditing(): void {
    editing.value = !editing.value && order.value.length > 0
}

/**
 * The songs written are marked as edited; "Save and next" marks the selected songs as reviewed,
 * which takes them out of the selection and closes the editor.
 */
async function onBatchSaved(result: TrackMetadataBatchResult | null, next: boolean): Promise<void> {
    const written = (result?.tracks ?? [])
        .filter(
            (track) =>
                track.outcome === 'Written' ||
                track.cover === 'MediaFolder' ||
                track.cover === 'DataFolder',
        )
        .map((track) => track.trackId ?? '')
    if (written.length > 0) {
        edited.value = new Set([...edited.value, ...written])
    }

    if (next) {
        await markSelected()
    }
}

async function markSelected(): Promise<void> {
    const ids = [...order.value]
    if (ids.length === 0 || marking.value) {
        return
    }

    marking.value = true
    error.value = null
    try {
        await review.markManyReviewed(ids)
        chosen.value = emptyOrderedSelection
        editing.value = false
    } catch {
        error.value = t('reviewInbox.errors.markFailed')
    } finally {
        marking.value = false
    }
}
</script>

<template>
    <div data-part="view" data-view="admin-review">
        <AdminNav />
        <section
            v-if="protectedFiles.items.value.length > 0 || protectedFiles.status.value === 'error'"
            data-part="section"
            data-item="protected-files"
            :aria-labelledby="protectedTitleId"
        >
            <h2 :id="protectedTitleId" data-part="section-title">
                {{ t('reviewInbox.protected.title') }}
            </h2>
            <BaseAlert
                v-if="protectedFiles.status.value === 'error'"
                tone="error"
                :message="t('reviewInbox.protected.loadError')"
            />
            <template v-else>
                <p data-part="form-note" data-item="protected-files">
                    {{ t('reviewInbox.protected.hint') }}
                </p>
                <ProtectedFileList
                    :files="protectedFiles.items.value"
                    :label="t('reviewInbox.protected.listLabel')"
                    :loading="protectedFiles.status.value === 'loading'"
                />
                <LoadMore
                    v-if="protectedFiles.hasMore.value"
                    :loading="protectedFiles.loadingMore.value"
                    @load="protectedFiles.loadMore()"
                />
            </template>
        </section>
        <section data-part="section" data-item="review" :aria-labelledby="titleId">
            <h2 :id="titleId" data-part="section-title">{{ t('reviewInbox.listTitle') }}</h2>
            <p data-part="form-note" data-item="wanted-songs">
                {{ t('reviewInbox.wantedHint') }}
                <BaseLink :to="{ name: 'admin-wanted' }" data-item="open-wanted">
                    <BaseIcon name="admin-wanted" />
                    <span data-part="label">{{ t('reviewInbox.openWanted') }}</span>
                </BaseLink>
            </p>
            <ReviewFilters v-model:search="search" v-model:filter="filter" v-model:sort="sort" />
            <BaseAlert v-if="error" tone="error" :message="error" />
            <div v-if="list.status.value === 'error'" data-part="empty-state">
                <p data-part="empty-state-title">{{ t('reviewInbox.loadError') }}</p>
                <BaseButton :label="t('library.retry')" @click="reload" />
            </div>
            <div
                v-else-if="list.status.value === 'ready' && list.items.value.length === 0"
                data-part="empty-state"
            >
                <p data-part="empty-state-title">
                    {{ filtered ? t('reviewInbox.noMatches') : t('reviewInbox.empty') }}
                </p>
            </div>
            <template v-else-if="list.items.value.length > 0">
                <ReviewBulkBar
                    :selected-count="selection.size"
                    :selectable-count="selectable.length"
                    :selecting="selecting"
                    :editing="editing"
                    :busy="marking"
                    @select-all="selectAll"
                    @selecting="selecting = $event"
                    @edit="toggleEditing"
                    @mark-reviewed="markSelected"
                />
                <div data-part="review-workspace" :data-state="editing ? 'editing' : 'browsing'">
                    <ReviewList
                        :items="list.items.value"
                        :reviewed="review.reviewed"
                        :selected="selection"
                        :selection-order="order"
                        :edited="edited"
                        :selecting="selecting"
                        :label="t('reviewInbox.listLabel')"
                        :busy="list.status.value === 'loading' || marking"
                        @select="select"
                        @choose="choose"
                        @edit-selection="editing = true"
                    />
                    <ReviewBatchEditor
                        v-if="editing && order.length > 0"
                        :track-ids="order"
                        @saved="onBatchSaved"
                        @close="editing = false"
                    />
                </div>
                <LoadMore
                    v-if="list.hasMore.value"
                    :loading="list.loadingMore.value"
                    @load="list.loadMore()"
                />
            </template>
        </section>
    </div>
</template>
