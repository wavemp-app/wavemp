<script setup lang="ts">
import { ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import { playlistFileTypes } from '@/playlists/imports'

/**
 * Where the playlist file comes from: a framed zone that takes a dropped file, with the button for
 * the file dialog. While the server reads the file, the zone is busy and shows a progress bar.
 */
const props = withDefaults(
    defineProps<{
        reading?: boolean
    }>(),
    { reading: false },
)

const emit = defineEmits<{
    choose: [file: File]
}>()

const { t } = useI18n()
const hintId = useId()
const dragging = ref(false)
const fileInput = ref<HTMLInputElement | null>(null)

function pickFile(): void {
    if (fileInput.value && !props.reading) {
        fileInput.value.value = ''
        fileInput.value.click()
    }
}

function onFileChosen(event: Event): void {
    const file = (event.target as HTMLInputElement).files?.[0]
    if (file) {
        emit('choose', file)
    }
}

function onDragOver(event: DragEvent): void {
    if (!props.reading && event.dataTransfer?.types.includes('Files')) {
        event.preventDefault()
        dragging.value = true
    }
}

function onDrop(event: DragEvent): void {
    dragging.value = false
    const file = event.dataTransfer?.files[0]
    if (file && !props.reading) {
        event.preventDefault()
        emit('choose', file)
    }
}
</script>

<template>
    <div
        data-part="import-source"
        :data-state="dragging ? 'dragging' : reading ? 'reading' : 'idle'"
        role="group"
        :aria-labelledby="hintId"
        :aria-busy="reading ? 'true' : undefined"
        @dragover="onDragOver"
        @dragleave="dragging = false"
        @drop="onDrop"
    >
        <BaseIcon name="import-playlist" />
        <span :id="hintId" data-part="label" data-field="drop-hint">
            {{ t('playlistImport.dropHint') }}
        </span>
        <div data-part="view-actions">
            <BaseButton
                data-item="choose-playlist-file"
                icon="upload"
                :label="t('playlistImport.chooseFile')"
                :disabled="reading"
                @click="pickFile"
            />
        </div>
        <BaseProgress v-if="reading" :label="t('playlistImport.reading')" />
        <input
            ref="fileInput"
            type="file"
            data-field="playlist-file"
            :accept="playlistFileTypes"
            hidden
            @change="onFileChosen"
        />
    </div>
</template>
