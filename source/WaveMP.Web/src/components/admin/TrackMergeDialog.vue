<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrackMerge } from '@/api/generated/schema'
import type { TrackMergeFailure } from '@/admin/trackMergeApi'
import { mergeKindToken } from '@/admin/trackMerges'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import TrackMergeSummary from '@/components/admin/TrackMergeSummary.vue'
import { useTrackMergesStore } from '@/stores/trackMerges'

/**
 * Asks before songs are merged into one, with what the server says happens (TrackMergeSummary):
 * which song stays (it keeps its id, folder and name), what happens to every file (it stays, gets
 * the name of the song that stays, or goes into the trash), and the plays, ratings, playlist
 * entries and favorites that move to it. Where the songs have several audio files or videos, the
 * admin chooses the one to keep; WaveMP proposes the best one. Nothing is merged before the admin
 * confirms.
 */
const props = defineProps<{
    /** The songs to merge, at least two. */
    trackIds: readonly string[]
}>()

const emit = defineEmits<{
    /** The merge is done; trackId: the song that stays. */
    merged: [trackId: string]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const merges = useTrackMergesStore()

const preview = ref<TrackMerge | null>(null)
const status = ref<'loading' | 'ready' | 'error'>('loading')
const busy = ref(false)
const error = ref<string | null>(null)
const audioFileId = ref<string | null>(null)
const videoFileId = ref<string | null>(null)
let generation = 0

const errorKeys: Record<TrackMergeFailure, string> = {
    invalid: 'trackMerge.errors.invalid',
    notFound: 'trackMerge.errors.notFound',
    fileNotFound: 'trackMerge.errors.fileNotFound',
    sourcesDiffer: 'trackMerge.errors.sourcesDiffer',
    sourceUnavailable: 'trackMerge.errors.sourceUnavailable',
    nameTaken: 'trackMerge.errors.nameTaken',
    notMovable: 'trackMerge.errors.notMovable',
    error: 'trackMerge.errors.failed',
}

function request() {
    return {
        trackIds: props.trackIds,
        audioFileId: audioFileId.value,
        videoFileId: videoFileId.value,
    }
}

async function load(): Promise<void> {
    const current = ++generation
    busy.value = true
    error.value = null
    try {
        const outcome = await merges.previewMerge(request())
        if (current !== generation) {
            return
        }

        if (outcome.status === 'done') {
            preview.value = outcome.merge
            status.value = 'ready'
        } else {
            preview.value = null
            error.value = t(errorKeys[outcome.status])
            status.value = 'error'
        }
    } finally {
        if (current === generation) {
            busy.value = false
        }
    }
}

// Separate sources: a getter of an array would see a new array on every render of the parent
// (it passes a new array of ids) and ask the server again, even during the merge.
watch(
    [open, () => props.trackIds.join(',')],
    ([isOpen]) => {
        if (isOpen) {
            audioFileId.value = null
            videoFileId.value = null
            preview.value = null
            status.value = 'loading'
            void load()
        }
    },
    { immediate: true },
)

function chooseAudio(fileId: string): void {
    audioFileId.value = fileId
    void load()
}

function chooseVideo(fileId: string): void {
    videoFileId.value = fileId
    void load()
}

async function confirm(): Promise<void> {
    if (busy.value || status.value !== 'ready') {
        return
    }

    busy.value = true
    error.value = null
    try {
        const outcome = await merges.merge(request())
        if (outcome.status === 'done') {
            emit('merged', outcome.merge.trackId)
            open.value = false
        } else {
            error.value = t(errorKeys[outcome.status])
        }
    } finally {
        busy.value = false
    }
}
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="merge-tracks"
        :data-state="preview ? mergeKindToken(preview.kind) : 'loading'"
        :title="t('trackMerge.title')"
    >
        <BaseAlert v-if="error" tone="error" :message="error" />
        <TrackMergeSummary
            v-if="status !== 'error'"
            :merge="preview"
            :busy="busy"
            @choose-audio="chooseAudio"
            @choose-video="chooseVideo"
        />
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                data-item="confirm-merge-tracks"
                icon="merge-songs"
                :label="t('trackMerge.confirm')"
                :disabled="busy || status !== 'ready'"
                @click="confirm"
            />
        </template>
    </BaseDialog>
</template>
