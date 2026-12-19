<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrackDistinction, TrackDuplicate } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'
import {
    listTrackDistinctions,
    listTrackDuplicates,
    markTracksDistinct,
    unmarkTracksDistinct,
} from '@/admin/trackMergeApi'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import TrackDuplicateList from '@/components/admin/TrackDuplicateList.vue'
import TrackMergeDialog from '@/components/admin/TrackMergeDialog.vue'
import { useTrackMergesStore } from '@/stores/trackMerges'

/**
 * The possible duplicates of a song in the review area, as the server finds them (same artist and
 * title, about the same length, not marked as another song): each with "Merge", which asks first
 * (TrackMergeDialog), and "Not the same song", which dismisses the suggestion for good. Below, the
 * songs marked as "not the same song" (by a split or a dismissed suggestion), each with "Undo".
 */
const props = defineProps<{
    trackId: string
}>()

const emit = defineEmits<{
    /** Songs were merged; trackId: the song that stays. */
    merged: [trackId: string]
}>()

const { t } = useI18n()
const merges = useTrackMergesStore()
const duplicatesTitleId = useId()
const distinctionsTitleId = useId()

const duplicates = ref<TrackDuplicate[]>([])
const distinctions = ref<TrackDistinction[]>([])
const status = ref<'loading' | 'ready' | 'error'>('loading')
const busyId = ref<string | null>(null)
const error = ref<string | null>(null)
const mergingWith = ref<string | null>(null)
const merging = ref(false)
let generation = 0

async function load(): Promise<void> {
    const current = ++generation
    error.value = null
    try {
        const [loadedDuplicates, loadedDistinctions] = await Promise.all([
            fetchAllPages((offset, limit) => listTrackDuplicates(props.trackId, { offset, limit })),
            fetchAllPages((offset, limit) =>
                listTrackDistinctions(props.trackId, { offset, limit }),
            ),
        ])
        if (current === generation) {
            duplicates.value = loadedDuplicates
            distinctions.value = loadedDistinctions
            status.value = 'ready'
        }
    } catch {
        if (current === generation) {
            status.value = 'error'
        }
    }
}

watch(
    () => [props.trackId, merges.revision] as const,
    () => {
        status.value = 'loading'
        void load()
    },
    { immediate: true },
)

function askMerge(otherId: string): void {
    mergingWith.value = otherId
    merging.value = true
}

async function change(otherId: string, action: () => Promise<void>): Promise<void> {
    if (busyId.value) {
        return
    }

    busyId.value = otherId
    error.value = null
    try {
        await action()
        await load()
    } catch {
        error.value = t('trackMerge.errors.distinctionFailed')
    } finally {
        busyId.value = null
    }
}

function markDistinct(otherId: string): Promise<void> {
    return change(otherId, () => markTracksDistinct(props.trackId, otherId))
}

function unmarkDistinct(otherId: string): Promise<void> {
    return change(otherId, () => unmarkTracksDistinct(props.trackId, otherId))
}
</script>

<template>
    <section
        data-part="section"
        data-item="duplicates"
        :aria-labelledby="duplicatesTitleId"
        :aria-busy="status === 'loading' ? 'true' : undefined"
    >
        <h2 :id="duplicatesTitleId" data-part="section-title">
            {{ t('trackMerge.duplicatesTitle') }}
        </h2>
        <BaseAlert v-if="error" tone="error" :message="error" />
        <div v-if="status === 'error'" data-part="empty-state">
            <p data-part="empty-state-title">{{ t('trackMerge.loadError') }}</p>
            <BaseButton :label="t('library.retry')" @click="load" />
        </div>
        <p
            v-else-if="status === 'ready' && duplicates.length === 0"
            data-part="form-note"
            data-item="no-duplicates"
        >
            {{ t('trackMerge.noDuplicates') }}
        </p>
        <TrackDuplicateList
            v-else-if="duplicates.length > 0"
            :duplicates="duplicates"
            :label="t('trackMerge.duplicatesTitle')"
            :busy-id="busyId"
            @merge="askMerge"
            @mark-distinct="markDistinct"
        />
    </section>
    <section
        v-if="distinctions.length > 0"
        data-part="section"
        data-item="distinctions"
        :aria-labelledby="distinctionsTitleId"
    >
        <h2 :id="distinctionsTitleId" data-part="section-title">
            {{ t('trackMerge.distinctionsTitle') }}
        </h2>
        <TrackDuplicateList
            :distinctions="distinctions"
            :label="t('trackMerge.distinctionsTitle')"
            :busy-id="busyId"
            @unmark-distinct="unmarkDistinct"
        />
    </section>
    <TrackMergeDialog
        v-if="merging && mergingWith"
        v-model:open="merging"
        :track-ids="[trackId, mergingWith]"
        @merged="(id) => emit('merged', id)"
    />
</template>
