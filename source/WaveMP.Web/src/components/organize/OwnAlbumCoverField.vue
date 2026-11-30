<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import ImageUrlField from '@/components/images/ImageUrlField.vue'
import { useImageSource } from '@/composables/useImageSource'
import { acceptedImageTypes } from '@/images/imageSource'
import OwnAlbumCover from './OwnAlbumCover.vue'

/**
 * The cover of an own album in its editor: a drop zone (cover-drop) that shows the cover and takes
 * a picture by drag and drop (a file or a picture of another tab), by pasting while it has the
 * focus, by the button "Choose picture" or by an address in image-url, and the button "Remove
 * cover". The server loads an address once. The state of the zone is empty or filled, plus
 * dragging while something is dragged over it and loading while an address is loaded. The picture
 * is checked and uploaded by the editor (event choose).
 */
const props = withDefaults(
    defineProps<{
        id?: string | null
        hasCover?: boolean
        version?: string | null
        /** The picture chosen but not saved yet. */
        file?: Blob | null
        disabled?: boolean
    }>(),
    { id: null, hasCover: false, version: null, file: null, disabled: false },
)

const emit = defineEmits<{
    choose: [file: File]
    remove: []
}>()

const { t } = useI18n()
const input = ref<HTMLInputElement | null>(null)
const source = useImageSource({
    disabled: () => props.disabled,
    choose: (file) => emit('choose', file),
})
const { dragging, loading, failed } = source

const filled = computed(() => !!props.file || props.hasCover)
const state = computed(() =>
    [
        filled.value ? 'filled' : 'empty',
        ...(dragging.value ? ['dragging'] : []),
        ...(loading.value ? ['loading'] : []),
    ].join(' '),
)
const blocked = computed(() => props.disabled || loading.value)

function pick(): void {
    if (!blocked.value) {
        input.value?.click()
    }
}

function onChange(event: Event): void {
    const element = event.target as HTMLInputElement
    const file = element.files?.[0]
    element.value = ''
    if (file) {
        failed.value = false
        emit('choose', file)
    }
}
</script>

<template>
    <div
        data-part="cover-drop"
        :data-state="state"
        tabindex="0"
        :aria-label="t('ownAlbums.cover.dropHint')"
        :aria-disabled="disabled ? 'true' : undefined"
        :aria-busy="loading ? 'true' : undefined"
        @dragover="source.onDragOver"
        @dragleave="source.onDragLeave"
        @drop="source.onDrop"
        @paste="source.onPaste"
    >
        <OwnAlbumCover :id="id" :has-cover="hasCover" :version="version" :file="file" />
        <span data-part="label" data-field="drop-hint">{{ t('ownAlbums.cover.dropHint') }}</span>
        <input
            ref="input"
            type="file"
            data-field="cover-file"
            :accept="acceptedImageTypes.join(',')"
            hidden
            @change="onChange"
        />
        <div data-part="view-actions">
            <BaseButton
                data-item="choose-cover"
                icon="change-cover"
                :label="t('ownAlbums.cover.choose')"
                :disabled="blocked"
                @click="pick"
            />
            <BaseButton
                v-if="filled"
                data-item="remove-cover"
                icon="delete"
                :label="t('ownAlbums.cover.remove')"
                :disabled="blocked"
                @click="emit('remove')"
            />
        </div>
        <ImageUrlField :load="source.load" :disabled="blocked" />
        <BaseProgress v-if="loading" :label="t('images.source.loading')" />
        <BaseAlert v-if="failed" tone="error" :message="t('images.source.notLoaded')" />
    </div>
</template>
