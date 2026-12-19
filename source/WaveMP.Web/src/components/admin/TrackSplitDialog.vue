<script setup lang="ts">
import { computed, onBeforeUnmount, ref, shallowRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrackSplit } from '@/api/generated/schema'
import type { TrackSplitFailure } from '@/admin/trackMergeApi'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import TrackSplitFiles from '@/components/admin/TrackSplitFiles.vue'
import { useFormat } from '@/composables/useFormat'
import { useTrackMergesStore } from '@/stores/trackMerges'

/**
 * Splits files off a song into a new song: all files of the song (audio, video, picture, lyrics)
 * with a checkbox each, the base name the chosen files get (WaveMP proposes one, e.g. with
 * " (Video)") and, as the server says, the new name of each chosen file. The files are renamed,
 * never copied; plays, ratings, favorites, playlist entries and lyrics stay with the song, and the
 * two songs are remembered as "not the same song". Nothing is split before the admin confirms.
 */
const props = withDefaults(
    defineProps<{
        trackId: string
        /** Title of the song, for the texts. */
        title?: string | null
    }>(),
    { title: null },
)

const emit = defineEmits<{
    /** The split is done; newTrackId: the new song. */
    split: [newTrackId: string]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const format = useFormat()
const merges = useTrackMergesStore()

const preview = ref<TrackSplit | null>(null)
const status = ref<'loading' | 'ready' | 'invalid' | 'error'>('loading')
const busy = ref(false)
const error = ref<string | null>(null)
const nameError = ref<string | null>(null)
const chosen = shallowRef<ReadonlySet<string>>(new Set())
const baseName = ref('')
let generation = 0
let timer: ReturnType<typeof setTimeout> | undefined

const errorKeys: Record<TrackSplitFailure, string> = {
    invalidName: 'trackSplit.errors.invalidName',
    notFound: 'trackSplit.errors.notFound',
    fileNotFound: 'trackSplit.errors.fileNotFound',
    needsMedia: 'trackSplit.errors.needsMedia',
    sourceUnavailable: 'trackSplit.errors.sourceUnavailable',
    nameTaken: 'trackSplit.errors.nameTaken',
    notMovable: 'trackSplit.errors.notMovable',
    error: 'trackSplit.errors.failed',
}

function request() {
    return { fileIds: [...chosen.value], baseName: baseName.value.trim() || null }
}

function showFailure(failure: TrackSplitFailure): void {
    if (failure === 'invalidName' || failure === 'nameTaken') {
        nameError.value = t(errorKeys[failure])
    } else {
        error.value = t(errorKeys[failure])
    }
}

async function load(): Promise<void> {
    const current = ++generation
    busy.value = true
    error.value = null
    nameError.value = null
    try {
        const outcome = await merges.previewSplit(props.trackId, request())
        if (current !== generation) {
            return
        }

        if (outcome.status === 'done') {
            preview.value = outcome.split
            status.value = 'ready'
        } else {
            showFailure(outcome.status)
            // The files stay to choose from; only a song or file that is gone ends the dialog.
            status.value =
                preview.value && outcome.status !== 'notFound' && outcome.status !== 'error'
                    ? 'invalid'
                    : 'error'
        }
    } finally {
        if (current === generation) {
            busy.value = false
        }
    }
}

watch(
    [open, () => props.trackId],
    ([isOpen]) => {
        if (isOpen) {
            chosen.value = new Set()
            baseName.value = ''
            preview.value = null
            status.value = 'loading'
            void load()
        }
    },
    { immediate: true },
)

watch(baseName, () => {
    clearTimeout(timer)
    timer = setTimeout(() => void load(), 300)
})

onBeforeUnmount(() => clearTimeout(timer))

const name = computed(() => props.title || t('trackSplit.unknownTitle'))
const movingCount = computed(() => chosen.value.size)

function toggle(fileId: string, checked: boolean): void {
    const next = new Set(chosen.value)
    if (checked) {
        next.add(fileId)
    } else {
        next.delete(fileId)
    }

    chosen.value = next
    void load()
}

async function confirm(): Promise<void> {
    if (busy.value || status.value !== 'ready' || movingCount.value === 0) {
        return
    }

    clearTimeout(timer)
    busy.value = true
    error.value = null
    try {
        const outcome = await merges.split(props.trackId, request())
        if (outcome.status === 'done' && outcome.split.newTrackId) {
            emit('split', outcome.split.newTrackId)
            open.value = false
        } else if (outcome.status !== 'done') {
            showFailure(outcome.status)
        }
    } finally {
        busy.value = false
    }
}
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="split-track"
        :data-state="status"
        :title="t('trackSplit.title')"
    >
        <BaseAlert v-if="error" tone="error" :message="error" />
        <p v-if="status === 'loading'" data-part="split-status" aria-live="polite">
            {{ t('trackSplit.loading') }}
        </p>
        <template v-else-if="preview">
            <p data-part="split-text">{{ t('trackSplit.text', { title: name }) }}</p>
            <TrackSplitFiles
                :files="preview.files"
                :chosen="chosen"
                :disabled="status === 'error'"
                @toggle="toggle"
            />
            <BaseTextField
                v-model="baseName"
                data-field="base-name"
                :label="t('trackSplit.baseName')"
                :placeholder="preview.proposedBaseName"
                :hint="t('trackSplit.baseNameHint', { name: preview.proposedBaseName })"
                :error="nameError ?? undefined"
                :maxlength="255"
                autocomplete="off"
            />
            <p data-part="split-hint">{{ t('trackSplit.hint') }}</p>
        </template>
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                data-item="confirm-split-track"
                icon="split-song"
                :label="t('trackSplit.confirm', { count: format.number(movingCount) })"
                :disabled="busy || status !== 'ready' || movingCount === 0"
                @click="confirm"
            />
        </template>
    </BaseDialog>
</template>
