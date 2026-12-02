<script setup lang="ts">
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { LibraryImageStorageObject, ProblemCodeObject } from '@/api/generated/models'
import { problemCodeOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import ImageSourceField from '@/components/images/ImageSourceField.vue'
import PictureVersionList from '@/components/images/PictureVersionList.vue'
import { setLibraryCover, type CoverRuleOwner } from '@/library/api'
import { coverUploadProblem } from '@/playlists/presentation'
import { ruleCoverKinds, useCoversStore } from '@/stores/covers'

/** How setting the chosen picture ended. */
export type CoverSourceResult = 'none' | 'media-folder' | 'data-folder' | 'failed'

/**
 * A new cover of an album or the own cover of a song, for admins in the editor of the album or
 * song (section cover-source). The picture comes from a file, a drop, a paste or an address (see
 * ImageSourceField) and shows in the part cover-source until it is set with the button save-cover
 * or the save button of the editor, which calls save. The server writes it anew as JPEG next to the
 * media files; where it cannot, it keeps it in its data folder and the section says so (form-note
 * storage with the state data-folder). A picture it replaces in the music folder is kept as a
 * verified copy in the data folder first; picture-versions lists these pictures and restores them.
 */
const props = withDefaults(
    defineProps<{
        owner: CoverRuleOwner
        id: string
        /** Forgets a chosen picture when it becomes false (e.g. when the dialog closes). */
        active?: boolean
    }>(),
    { active: true },
)

const emit = defineEmits<{
    saved: []
}>()

const { t } = useI18n()
const covers = useCoversStore()
const titleId = useId()
const source = ref<InstanceType<typeof ImageSourceField> | null>(null)

const chosen = ref<File | null>(null)
const previewSrc = ref<string | null>(null)
const busy = ref(false)
const error = ref<string | null>(null)
const result = ref<CoverSourceResult>('none')
// Loads the replaced pictures again after a new cover was set.
const versionsKey = ref(0)

const pending = computed(() => !!chosen.value)

function choose(file: File | null): void {
    if (previewSrc.value) {
        URL.revokeObjectURL(previewSrc.value)
    }

    chosen.value = file
    previewSrc.value = file ? URL.createObjectURL(file) : null
}

function reset(): void {
    choose(null)
    busy.value = false
    error.value = null
    result.value = 'none'
    source.value?.reset()
}

watch(
    () => [props.active, props.id] as const,
    () => reset(),
)

onBeforeUnmount(() => choose(null))

function onChoose(file: File): void {
    result.value = 'none'
    const problem = coverUploadProblem(file)
    if (problem) {
        error.value = t(problem === 'type' ? 'coverSource.errors.type' : 'coverSource.errors.size')
        return
    }

    error.value = null
    choose(file)
}

function failureKey(failure: unknown): string {
    switch (problemCodeOf(failure)) {
        case ProblemCodeObject.CoverUnsupported_format:
            return 'coverSource.errors.type'
        case ProblemCodeObject.CoverToo_large:
            return 'coverSource.errors.size'
        case ProblemCodeObject.CoverUnreadable:
            return 'coverSource.errors.unreadable'
        case ProblemCodeObject.PictureBackup_failed:
            return 'coverSource.errors.backupFailed'
        case ProblemCodeObject.AlbumNot_found:
        case ProblemCodeObject.TrackNot_found:
            return 'coverSource.errors.notFound'
        default:
            return 'coverSource.errors.failed'
    }
}

/** Sets the chosen picture as cover; 'none' when no picture was chosen. */
async function save(): Promise<CoverSourceResult> {
    const file = chosen.value
    if (!file || busy.value) {
        return file ? 'failed' : 'none'
    }

    busy.value = true
    error.value = null
    try {
        const cover = await setLibraryCover(
            props.owner,
            props.id,
            await file.arrayBuffer(),
            file.type,
        )
        choose(null)
        covers.invalidate([...ruleCoverKinds])
        result.value =
            cover?.storage === LibraryImageStorageObject.DataFolder ? 'data-folder' : 'media-folder'
        versionsKey.value++
        emit('saved')
    } catch (failure) {
        error.value = t(failureKey(failure))
        result.value = 'failed'
    } finally {
        busy.value = false
    }

    return result.value
}

/** A replaced picture was put back: the covers show it from now on. */
function onRestored(): void {
    result.value = 'none'
    error.value = null
    covers.invalidate([...ruleCoverKinds])
    emit('saved')
}

defineExpose({ pending, busy, save })
</script>

<template>
    <section
        data-part="section"
        data-item="cover-source"
        :aria-labelledby="titleId"
        :aria-busy="busy ? 'true' : undefined"
    >
        <h3 :id="titleId" data-part="section-title">{{ t('coverSource.title') }}</h3>
        <p data-part="form-note" data-item="cover-source-hint">{{ t('coverSource.hint') }}</p>
        <ImageSourceField ref="source" :disabled="busy" @choose="onChoose">
            <figure v-if="previewSrc" data-part="cover-source" data-state="chosen">
                <BaseCover :src="previewSrc" />
            </figure>
            <template #actions>
                <BaseButton
                    v-if="pending"
                    data-item="discard-cover"
                    icon="delete"
                    :label="t('coverSource.discard')"
                    :disabled="busy"
                    @click="choose(null)"
                />
                <BaseButton
                    v-if="pending"
                    data-item="save-cover"
                    icon="change-cover"
                    :label="t('coverSource.save')"
                    :disabled="busy"
                    @click="save"
                />
            </template>
        </ImageSourceField>
        <BaseAlert v-if="error" tone="error" :message="error" />
        <BaseAlert
            v-else-if="result === 'media-folder'"
            tone="success"
            :message="t('coverSource.saved')"
        />
        <p
            v-else-if="result === 'data-folder'"
            data-part="form-note"
            data-item="storage"
            data-state="data-folder"
            role="status"
        >
            {{ t('coverSource.savedInData') }}
        </p>
        <PictureVersionList
            :owner="owner"
            :id="id"
            :active="active"
            :reload-key="versionsKey"
            :disabled="busy"
            @restored="onRestored"
        />
    </section>
</template>
