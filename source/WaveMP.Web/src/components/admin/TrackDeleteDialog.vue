<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrackDeletion } from '@/api/generated/schema'
import type { TrackDeletionFailure } from '@/admin/trackDeletionApi'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import TrackDeletionSummary from '@/components/admin/TrackDeletionSummary.vue'
import { useTrackDeletionsStore } from '@/stores/trackDeletions'

/**
 * Asks before a song or single files of it are deleted, with what the server says goes: every
 * file with its size and the total, and, when the song leaves the library (deleted as a whole, or
 * the files would leave it without an audio and a video file), the plays, ratings, playlist
 * entries and favorites of all profiles that go with it. The files go into the trash.
 */
const props = withDefaults(
    defineProps<{
        trackId: string
        /** Title of the song, for the texts. */
        title?: string | null
        /** Files of the song to delete; none deletes the whole song. */
        fileIds?: readonly string[]
    }>(),
    { title: null, fileIds: () => [] },
)

const emit = defineEmits<{
    /** The deletion is done; songGone: the song left the library (or was gone already). */
    deleted: [songGone: boolean]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const deletions = useTrackDeletionsStore()

const preview = ref<TrackDeletion | null>(null)
const status = ref<'loading' | 'ready' | 'error'>('loading')
const busy = ref(false)
const error = ref<string | null>(null)
let generation = 0

const errorKeys: Record<TrackDeletionFailure, string> = {
    notFound: 'trackDeletion.errors.notFound',
    fileNotFound: 'trackDeletion.errors.fileNotFound',
    sourceUnavailable: 'trackDeletion.errors.sourceUnavailable',
    notDeletable: 'trackDeletion.errors.notDeletable',
    error: 'trackDeletion.errors.failed',
}

async function load(): Promise<void> {
    const current = ++generation
    status.value = 'loading'
    error.value = null
    preview.value = null
    const outcome = await deletions.preview(props.trackId, props.fileIds)
    if (current !== generation) {
        return
    }

    if (outcome.status === 'done') {
        preview.value = outcome.deletion
        status.value = 'ready'
    } else {
        error.value = t(errorKeys[outcome.status])
        status.value = 'error'
    }
}

watch(
    () => [open.value, props.trackId, props.fileIds.join(',')] as const,
    ([isOpen]) => {
        if (isOpen) {
            void load()
        }
    },
    { immediate: true },
)

const name = computed(() => props.title || t('trackDeletion.unknownTitle'))
const deletesSong = computed(() => preview.value?.deletesSong ?? props.fileIds.length === 0)
const dialogTitle = computed(() =>
    t(props.fileIds.length > 0 ? 'trackDeletion.titleFiles' : 'trackDeletion.titleSong'),
)

async function confirm(): Promise<void> {
    if (busy.value || status.value !== 'ready') {
        return
    }

    busy.value = true
    error.value = null
    try {
        const outcome = await deletions.remove(props.trackId, props.fileIds)
        if (outcome.status === 'done') {
            emit('deleted', outcome.deletion.deletesSong)
            open.value = false
        } else if (outcome.status === 'notFound') {
            emit('deleted', true)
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
        data-item="delete-track"
        :data-state="deletesSong ? 'deletes-song' : 'keeps-song'"
        :title="dialogTitle"
    >
        <BaseAlert v-if="error" tone="error" :message="error" />
        <TrackDeletionSummary
            v-if="status !== 'error'"
            :deletion="status === 'ready' ? preview : null"
            :title="name"
        />
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                data-item="confirm-delete-track"
                icon="delete"
                :label="t(deletesSong ? 'trackDeletion.confirmSong' : 'trackDeletion.confirmFiles')"
                :disabled="busy || status !== 'ready'"
                @click="confirm"
            />
        </template>
    </BaseDialog>
</template>
