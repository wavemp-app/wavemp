<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { TrackSplitFile } from '@/api/generated/schema'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import { useFormat } from '@/composables/useFormat'
import { fileKindKey, fileKindToken } from '@/library/presentation'

/**
 * Every file of a song with a checkbox: the checked files become the new song of a split, each
 * with the path the server says it gets.
 */
const props = withDefaults(
    defineProps<{
        files: readonly TrackSplitFile[]
        /** Ids of the checked files. */
        chosen: ReadonlySet<string>
        disabled?: boolean
    }>(),
    { disabled: false },
)

const emit = defineEmits<{
    toggle: [fileId: string, checked: boolean]
}>()

const { t } = useI18n()
const format = useFormat()

function isChosen(fileId: string): boolean {
    return props.chosen.has(fileId)
}
</script>

<template>
    <ul data-part="split-files" :aria-label="t('trackSplit.filesLabel')">
        <li
            v-for="file in files"
            :key="file.id"
            data-part="split-file"
            :data-state="isChosen(file.id) ? 'moves' : 'stays'"
            :data-kind="fileKindToken(file.kind)"
        >
            <BaseCheckbox
                :model-value="isChosen(file.id)"
                :label="file.relativePath"
                :disabled="disabled"
                @update:model-value="(checked) => emit('toggle', file.id, checked)"
            />
            <span v-if="isChosen(file.id) && file.movesToNewTrack" data-part="split-file-target">
                {{ t('trackSplit.newPath', { path: file.newRelativePath }) }}
            </span>
            <span data-part="file-meta">
                <span data-part="badge" :data-state="fileKindToken(file.kind)">
                    <span data-part="label">{{ t(fileKindKey(file.kind)) }}</span>
                </span>
                <span data-part="label" data-item="size">
                    {{ format.fileSize(file.sizeBytes) }}
                </span>
            </span>
        </li>
    </ul>
</template>
