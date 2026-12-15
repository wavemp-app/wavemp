<script setup lang="ts">
import {
    computed,
    onBeforeUnmount,
    onMounted,
    reactive,
    ref,
    shallowRef,
    useId,
    useTemplateRef,
    watch,
} from 'vue'
import { useI18n } from 'vue-i18n'
import {
    type TrackMetadataBatchPreview,
    type TrackMetadataBatchResult,
    type TrackMetadataBatchTrack,
    type UpdateTrackMetadataBatch,
} from '@/api/generated/schema'
import { problemCodeOf, statusOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import ImageSourceField from '@/components/images/ImageSourceField.vue'
import ArtistTokenField from '@/components/library/ArtistTokenField.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import { useFormat } from '@/composables/useFormat'
import { useSongMenu } from '@/composables/useSongMenu'
import { metadataLimits } from '@/library/metadata'
import { coverUploadProblem } from '@/playlists/presentation'
import { previewTrackMetadataBatch, updateTrackMetadataBatch } from '@/review/api'
import {
    batchChangeDataFields,
    batchChangeLabels,
    batchChanges,
    batchDataFields,
    batchFormOf,
    batchNumberFields,
    differentFields,
    emptyBatchForm,
    invalidBatchFields,
    pictureToBase64,
    type BatchField,
    type BatchForm,
} from '@/review/batch'
import { useCoversStore } from '@/stores/covers'

/**
 * The editor of several songs of the review inbox (section review-batch): the fields of the
 * editor of one song except the title, each with the value all selected songs share or, where they
 * differ, empty with the placeholder "Different values" (data-values="different"). Only the fields
 * the admin changes (data-changed) are written, into every song that does not have the value yet;
 * the track number is replaced by numbering the songs in the order of the selection, and a cover
 * can be set for all. The server tells the shared values, the songs in their order with their
 * numbers and, before saving, what changes in how many songs (review-batch-summary). "Save" writes
 * and keeps the selection, "Save and next" writes and lets the page mark the songs as reviewed.
 * Every song of the order has the context menu of a song.
 */
const props = defineProps<{
    /** The selected songs in the order of the selection. */
    trackIds: readonly string[]
    /** For the component overview: the answer of the server shown without asking it, with changes. */
    sample?: TrackMetadataBatchPreview
}>()

const emit = defineEmits<{
    /** The changes were written (result null: there was nothing to write); next for "Save and next". */
    saved: [result: TrackMetadataBatchResult | null, next: boolean]
    close: []
}>()

const { t } = useI18n()
const format = useFormat()
const covers = useCoversStore()
const titleId = useId()
const formId = useId()
const tracksId = useId()

/** Waits so long after a change before the server is asked what it changes. */
const previewDelay = 250

const state = ref<'loading' | 'ready' | 'error'>('loading')
const preview = shallowRef<TrackMetadataBatchPreview | null>(null)
const form = reactive<BatchForm>(emptyBatchForm())
const touched = shallowRef<ReadonlySet<BatchField>>(new Set())
const numbered = ref(false)
const cover = shallowRef<File | null>(null)
const coverSrc = ref<string | null>(null)
const coverError = ref<string | null>(null)
const fieldErrors = ref<Partial<Record<BatchField, string>>>({})
const saving = ref(false)
const error = ref<string | null>(null)
const result = shallowRef<TrackMetadataBatchResult | null>(null)
let generation = 0
let timer: ReturnType<typeof setTimeout> | undefined

const different = computed(() =>
    preview.value ? differentFields(preview.value.values) : new Set<BatchField>(),
)
const hasChanges = computed(() => touched.value.size > 0 || numbered.value || !!cover.value)
const skipped = computed(
    () => (preview.value?.noAudioCount ?? 0) + (preview.value?.notWritableCount ?? 0),
)
const editable = computed(() => (preview.value?.editableCount ?? 0) > 0)
const busy = computed(() => saving.value || state.value === 'loading')
const changes = computed(() =>
    hasChanges.value || props.sample ? (preview.value?.changes ?? []) : [],
)

const labels = computed<Record<BatchField, string>>(() => ({
    artists: t('trackMetadata.fields.artists'),
    album: t('trackMetadata.fields.album'),
    albumArtists: t('trackMetadata.fields.albumArtists'),
    year: t('trackMetadata.fields.year'),
    discNumber: t('trackMetadata.fields.discNumber'),
    genre: t('trackMetadata.fields.genre'),
    mood: t('trackMetadata.fields.mood'),
}))

function placeholder(field: BatchField): string | undefined {
    return different.value.has(field) && !touched.value.has(field)
        ? t('reviewBatch.differentValues')
        : undefined
}

function valuesState(field: BatchField): string | undefined {
    return different.value.has(field) ? 'different' : undefined
}

function changedState(field: BatchField): string | undefined {
    return touched.value.has(field) ? 'true' : undefined
}

/** The fields the admin left alone show the values of the songs. */
function applyValues(next: TrackMetadataBatchPreview): void {
    const values = batchFormOf(next.values)
    for (const field of Object.keys(batchDataFields) as BatchField[]) {
        if (!touched.value.has(field)) {
            Object.assign(form, { [field]: values[field] })
        }
    }
}

function request(): UpdateTrackMetadataBatch {
    return {
        trackIds: [...props.trackIds],
        changes: batchChanges(form, touched.value),
        numberInSelectionOrder: numbered.value,
    }
}

async function load(): Promise<void> {
    clearTimeout(timer)
    const current = ++generation
    if (props.sample) {
        preview.value = props.sample
        applyValues(props.sample)
        state.value = 'ready'
        return
    }

    if (props.trackIds.length === 0) {
        return
    }

    if (!preview.value) {
        state.value = 'loading'
    }
    try {
        const next = await previewTrackMetadataBatch({ ...request(), setCover: !!cover.value })
        if (current !== generation) {
            return
        }
        if (!next) {
            throw new Error('No preview')
        }

        preview.value = next
        applyValues(next)
        state.value = 'ready'
    } catch {
        if (current === generation) {
            state.value = 'error'
        }
    }
}

function scheduleLoad(): void {
    clearTimeout(timer)
    timer = setTimeout(() => void load(), previewDelay)
}

watch(
    () => props.trackIds.join(' '),
    () => {
        result.value = null
        void load()
    },
    { immediate: true },
)

// On phones the editor opens below the list: it comes into view; beside the list it already is.
const root = useTemplateRef<HTMLElement>('root')
onMounted(() => root.value?.scrollIntoView?.({ block: 'nearest' }))

onBeforeUnmount(() => {
    clearTimeout(timer)
    generation++
    chooseCover(null)
})

function edit<Field extends BatchField>(field: Field, value: BatchForm[Field]): void {
    Object.assign(form, { [field]: value })
    touched.value = new Set([...touched.value, field])
    fieldErrors.value = { ...fieldErrors.value, [field]: undefined }
    result.value = null
    scheduleLoad()
}

function setNumbered(value: boolean): void {
    numbered.value = value
    result.value = null
    scheduleLoad()
}

function chooseCover(file: File | null): void {
    if (coverSrc.value) {
        URL.revokeObjectURL(coverSrc.value)
    }

    cover.value = file
    coverSrc.value = file ? URL.createObjectURL(file) : null
}

function onChooseCover(file: File): void {
    const problem = coverUploadProblem(file)
    if (problem) {
        coverError.value = t(
            problem === 'type' ? 'coverSource.errors.type' : 'coverSource.errors.size',
        )
        return
    }

    coverError.value = null
    result.value = null
    chooseCover(file)
    scheduleLoad()
}

function discardCover(): void {
    chooseCover(null)
    scheduleLoad()
}

/** Forgets every change; the fields show the values of the songs again. */
function discard(): void {
    touched.value = new Set()
    numbered.value = false
    fieldErrors.value = {}
    error.value = null
    chooseCover(null)
    if (preview.value) {
        applyValues(preview.value)
    }
    void load()
}

function failureMessage(failure: unknown): string {
    switch (problemCodeOf(failure)) {
        case 'cover.too_large':
            return t('coverSource.errors.size')
        case 'cover.unsupported_format':
            return t('coverSource.errors.type')
        case 'cover.unreadable':
            return t('coverSource.errors.unreadable')
        default:
            return statusOf(failure) === 400
                ? t('reviewBatch.errors.invalid')
                : t('reviewBatch.errors.saveFailed')
    }
}

/** Writes the changes; next for "Save and next". Without changes only "Save and next" goes on. */
async function save(next: boolean): Promise<void> {
    if (saving.value || props.trackIds.length === 0) {
        return
    }

    error.value = null
    const invalid = invalidBatchFields(form, touched.value)
    fieldErrors.value = Object.fromEntries(
        invalid.map((field) => [
            field,
            t('trackMetadata.errors.number', { max: metadataLimits.maxNumber }),
        ]),
    )
    if (invalid.length > 0) {
        return
    }

    if (!hasChanges.value) {
        if (next) {
            emit('saved', null, true)
        }
        return
    }

    saving.value = true
    try {
        const picture = cover.value ? await pictureToBase64(cover.value) : undefined
        const written = await updateTrackMetadataBatch({
            ...request(),
            ...(picture ? { cover: picture } : {}),
        })
        covers.invalidate()
        touched.value = new Set()
        numbered.value = false
        chooseCover(null)
        result.value = written ?? null
        emit('saved', written ?? null, next)
        if (!next) {
            await load()
        }
    } catch (failure) {
        error.value = failureMessage(failure)
    } finally {
        saving.value = false
    }
}

const { open: openMenu, trigger } = useSongMenu((track: TrackMetadataBatchTrack) =>
    track.trackId ? { trackId: track.trackId, place: { place: 'review' } } : undefined,
)

function trackState(track: TrackMetadataBatchTrack): string {
    return [
        track.status === 'Editable' ? 'editable' : 'not-editable',
        track.changedFields.length > 0 ? 'changed' : 'unchanged',
    ].join(' ')
}

function trackStatusKey(track: TrackMetadataBatchTrack): string | null {
    if (track.status === 'NoAudio') {
        return 'reviewBatch.noAudio'
    }
    return track.status === 'NotWritable' ? 'reviewBatch.notWritable' : null
}

/**
 * Fills fields as if the admin had typed the values, e.g. from a lookup of the online services for
 * the whole selection; the fields count as changed.
 */
function fill(values: Partial<BatchForm>): void {
    for (const [field, value] of Object.entries(values) as [BatchField, BatchForm[BatchField]][]) {
        edit(field, value)
    }
}

defineExpose({ save, discard, fill, hasChanges, saving })
</script>

<template>
    <section
        ref="root"
        data-part="section"
        data-item="review-batch"
        :aria-labelledby="titleId"
        :aria-busy="busy ? 'true' : undefined"
    >
        <h2 :id="titleId" data-part="section-title">{{ t('reviewBatch.title') }}</h2>
        <p data-part="form-note" data-item="batch-count">
            {{ t('reviewBatch.count', { count: format.number(trackIds.length) }) }}
        </p>
        <BaseProgress v-if="state === 'loading'" :label="t('reviewBatch.loading')" />
        <template v-else-if="state === 'error' && !preview">
            <BaseAlert tone="error" :message="t('reviewBatch.errors.loadFailed')" />
            <BaseButton :label="t('library.retry')" @click="load" />
        </template>
        <template v-else-if="preview">
            <BaseAlert v-if="error" tone="error" :message="error" />
            <BaseAlert
                v-if="result"
                tone="success"
                :message="
                    t('reviewBatch.saved', {
                        written: format.number(result.writtenCount),
                        unchanged: format.number(result.unchangedCount),
                        skipped: format.number(result.skippedCount),
                    })
                "
            />
            <BaseAlert
                v-if="skipped > 0"
                tone="info"
                :message="t('reviewBatch.skippedHint', { count: format.number(skipped) })"
            />
            <!-- Room for tools that fill the fields for the whole selection (see fill). -->
            <slot name="tools" />
            <form :id="formId" data-part="form" novalidate @submit.prevent="save(false)">
                <p data-part="form-note" data-item="batch-hint">{{ t('reviewBatch.hint') }}</p>
                <ArtistTokenField
                    :model-value="form.artists"
                    :data-field="batchDataFields.artists"
                    :data-values="valuesState('artists')"
                    :data-changed="changedState('artists')"
                    :label="labels.artists"
                    :hint="t('trackMetadata.artistsHint')"
                    :placeholder="placeholder('artists')"
                    :maxlength="metadataLimits.text"
                    :max="metadataLimits.artists"
                    :disabled="saving || !editable"
                    roles
                    @update:model-value="edit('artists', $event)"
                />
                <BaseTextField
                    :model-value="form.album"
                    :data-field="batchDataFields.album"
                    :data-values="valuesState('album')"
                    :data-changed="changedState('album')"
                    :label="labels.album"
                    :placeholder="placeholder('album')"
                    :maxlength="metadataLimits.text"
                    :disabled="saving || !editable"
                    autocomplete="off"
                    @update:model-value="edit('album', $event)"
                />
                <ArtistTokenField
                    :model-value="form.albumArtists"
                    :data-field="batchDataFields.albumArtists"
                    :data-values="valuesState('albumArtists')"
                    :data-changed="changedState('albumArtists')"
                    :label="labels.albumArtists"
                    :hint="t('trackMetadata.albumArtistsHint')"
                    :placeholder="placeholder('albumArtists')"
                    :maxlength="metadataLimits.text"
                    :max="metadataLimits.artists"
                    :disabled="saving || !editable"
                    @update:model-value="edit('albumArtists', $event)"
                />
                <div data-part="field-row">
                    <BaseTextField
                        v-for="field in batchNumberFields"
                        :key="field"
                        :model-value="form[field]"
                        :data-field="batchDataFields[field]"
                        :data-values="valuesState(field)"
                        :data-changed="changedState(field)"
                        :label="labels[field]"
                        :placeholder="placeholder(field)"
                        :error="fieldErrors[field]"
                        :maxlength="metadataLimits.numberDigits"
                        :disabled="saving || !editable"
                        inputmode="numeric"
                        autocomplete="off"
                        @update:model-value="edit(field, $event)"
                    />
                </div>
                <BaseCheckbox
                    :model-value="numbered"
                    data-field="number"
                    :data-changed="numbered ? 'true' : undefined"
                    :label="t('reviewBatch.numberInOrder')"
                    :hint="t('reviewBatch.numberInOrderHint')"
                    :disabled="saving || !editable"
                    @update:model-value="setNumbered"
                />
                <BaseTextField
                    :model-value="form.genre"
                    :data-field="batchDataFields.genre"
                    :data-values="valuesState('genre')"
                    :data-changed="changedState('genre')"
                    :label="labels.genre"
                    :placeholder="placeholder('genre')"
                    :maxlength="metadataLimits.genre"
                    :disabled="saving || !editable"
                    autocomplete="off"
                    @update:model-value="edit('genre', $event)"
                />
                <BaseTextField
                    :model-value="form.mood"
                    :data-field="batchDataFields.mood"
                    :data-values="valuesState('mood')"
                    :data-changed="changedState('mood')"
                    :label="labels.mood"
                    :placeholder="placeholder('mood')"
                    :maxlength="metadataLimits.mood"
                    :disabled="saving || !editable"
                    autocomplete="off"
                    @update:model-value="edit('mood', $event)"
                />
                <p v-if="editable" data-part="form-note">{{ t('reviewBatch.emptyRemoves') }}</p>
            </form>
            <section
                data-part="section"
                data-item="batch-cover"
                :aria-label="t('reviewBatch.coverTitle')"
            >
                <h3 data-part="section-title">{{ t('reviewBatch.coverTitle') }}</h3>
                <p data-part="form-note">{{ t('reviewBatch.coverHint') }}</p>
                <ImageSourceField :disabled="saving" @choose="onChooseCover">
                    <figure v-if="coverSrc" data-part="cover-source" data-state="chosen">
                        <BaseCover :src="coverSrc" />
                    </figure>
                    <template #actions>
                        <BaseButton
                            v-if="cover"
                            data-item="discard-cover"
                            icon="delete"
                            :label="t('coverSource.discard')"
                            :disabled="saving"
                            @click="discardCover"
                        />
                    </template>
                </ImageSourceField>
                <BaseAlert v-if="coverError" tone="error" :message="coverError" />
            </section>
            <h3 :id="tracksId" data-part="section-title" data-item="batch-tracks">
                {{ t('reviewBatch.tracksTitle') }}
            </h3>
            <ol data-part="review-batch-tracks" :aria-labelledby="tracksId">
                <li
                    v-for="track in preview.tracks"
                    :key="track.trackId"
                    data-part="review-batch-track"
                    :data-state="trackState(track)"
                    @contextmenu="trigger.onContextmenu($event, track)"
                    @keydown="trigger.onKeydown($event, track)"
                    @pointerdown="trigger.onPointerdown($event, track)"
                    @pointermove="trigger.onPointermove"
                    @pointerup="trigger.cancel"
                    @pointercancel="trigger.cancel"
                    @pointerleave="trigger.cancel"
                    @click.capture="trigger.onClickCapture"
                >
                    <span
                        v-if="track.trackNumber !== null && track.trackNumber !== undefined"
                        data-part="label"
                        data-field="number"
                    >
                        {{ format.number(track.trackNumber) }}
                    </span>
                    <span data-part="label" data-field="title">{{ track.title }}</span>
                    <span
                        v-if="trackStatusKey(track)"
                        data-part="badge"
                        :data-state="track.status === 'NoAudio' ? 'no-audio' : 'not-writable'"
                    >
                        <span data-part="label">{{ t(trackStatusKey(track)!) }}</span>
                    </span>
                    <ItemMenuButton @open="(x: number, y: number) => openMenu(track, x, y)" />
                </li>
            </ol>
            <div
                data-part="review-batch-summary"
                role="status"
                :data-state="changes.length > 0 ? 'changes' : 'empty'"
            >
                <p v-if="changes.length === 0" data-part="form-note" data-field="none">
                    {{ t('reviewBatch.noChanges') }}
                </p>
                <template v-else>
                    <p data-part="form-note" data-field="total">
                        {{
                            t('reviewBatch.changedSongs', {
                                count: format.number(preview.changedTrackCount),
                                total: format.number(preview.trackCount),
                            })
                        }}
                    </p>
                    <ul data-part="review-batch-changes">
                        <li
                            v-for="change in changes"
                            :key="change.field"
                            data-part="review-batch-change"
                            :data-field="batchChangeDataFields[change.field]"
                        >
                            {{
                                t(batchChangeLabels[change.field], {
                                    count: format.number(change.trackCount),
                                })
                            }}
                        </li>
                    </ul>
                </template>
            </div>
            <div
                data-part="review-batch-actions"
                role="group"
                :aria-label="t('reviewBatch.actionsLabel')"
            >
                <BaseButton
                    data-item="close-batch"
                    icon="close"
                    :label="t('reviewBatch.close')"
                    :disabled="saving"
                    @click="emit('close')"
                />
                <BaseButton
                    data-item="discard-batch"
                    icon="reset"
                    :label="t('reviewBatch.discard')"
                    :disabled="saving || !hasChanges"
                    @click="discard"
                />
                <BaseButton
                    type="submit"
                    data-item="save-batch"
                    icon="review-save"
                    :form="formId"
                    :label="t('reviewBatch.save')"
                    :disabled="busy"
                />
                <BaseButton
                    variant="primary"
                    data-item="save-batch-and-next"
                    icon="review-done"
                    :label="t('reviewBatch.saveAndNext')"
                    :disabled="busy"
                    @click="save(true)"
                />
            </div>
        </template>
    </section>
</template>
