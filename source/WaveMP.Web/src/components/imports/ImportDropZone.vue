<script setup lang="ts">
import { computed, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'

/**
 * Where files for the import come from: a framed zone that takes dropped files and the button that
 * opens the file selection. Any number of files; the server decides which ones it takes.
 * States: idle, dragging while files are dragged over the zone, busy while uploads run.
 */
const props = withDefaults(
    defineProps<{
        /** Uploads run; more files are added to them. */
        busy?: boolean
    }>(),
    { busy: false },
)

const emit = defineEmits<{
    choose: [files: File[]]
}>()

const { t } = useI18n()
const hintId = useId()
const fileInput = ref<HTMLInputElement | null>(null)
const dragging = ref(false)

const state = computed(() => (dragging.value ? 'dragging' : props.busy ? 'busy' : 'idle'))

function hasFiles(event: DragEvent): boolean {
    return event.dataTransfer?.types.includes('Files') ?? false
}

function onDragOver(event: DragEvent): void {
    if (hasFiles(event)) {
        event.preventDefault()
        dragging.value = true
    }
}

function onDragLeave(): void {
    dragging.value = false
}

function onDrop(event: DragEvent): void {
    dragging.value = false
    const files = [...(event.dataTransfer?.files ?? [])]
    if (files.length > 0) {
        event.preventDefault()
        emit('choose', files)
    }
}

function chooseFiles(): void {
    fileInput.value?.click()
}

function onFilesChosen(event: Event): void {
    const input = event.target as HTMLInputElement
    const files = [...(input.files ?? [])]
    input.value = ''
    if (files.length > 0) {
        emit('choose', files)
    }
}
</script>

<template>
    <div
        data-part="media-import-drop"
        :data-state="state"
        role="group"
        :aria-labelledby="hintId"
        :aria-busy="busy ? 'true' : undefined"
        @dragover="onDragOver"
        @dragleave="onDragLeave"
        @drop="onDrop"
    >
        <BaseIcon name="import-files" />
        <span :id="hintId" data-part="label" data-field="drop-hint">
            {{ t('imports.dropHint') }}
        </span>
        <div data-part="view-actions">
            <BaseButton
                data-item="choose-files"
                icon="upload"
                :label="t('imports.chooseFiles')"
                @click="chooseFiles"
            />
        </div>
        <input
            ref="fileInput"
            type="file"
            data-field="import-files"
            multiple
            hidden
            @change="onFilesChosen"
        />
    </div>
</template>
