<script setup lang="ts">
import { computed, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import { useImageSource } from '@/composables/useImageSource'
import { acceptedImageTypes } from '@/images/imageSource'
import ImageUrlField from './ImageUrlField.vue'

/**
 * Where a new picture comes from (image-source): a file chosen with the button choose-file, a
 * file or a picture of another tab dropped onto the field, picture data or an address pasted
 * while the field has the focus, or an address typed into image-url and loaded. The server loads
 * an address once; the web app never links the picture of another site. Emits choose with the
 * picture as a file; the caller checks, crops and saves it like a chosen file. The default slot
 * shows the current or chosen picture, the slot actions further buttons after choose-file.
 * States: idle, dragging while something is dragged over the field, loading while an address is
 * loaded.
 */
const props = withDefaults(
    defineProps<{
        disabled?: boolean
        /** The playlist whose cover is chosen; profiles that are no admins need it for addresses. */
        playlistId?: string | null
        /** Text of the button that opens the file picker. */
        chooseLabel?: string
    }>(),
    { disabled: false, playlistId: null, chooseLabel: undefined },
)

const emit = defineEmits<{
    choose: [file: File]
}>()

const { t } = useI18n()
const hintId = useId()
const fileInput = ref<HTMLInputElement | null>(null)
const urlField = ref<InstanceType<typeof ImageUrlField> | null>(null)

const source = useImageSource({
    disabled: () => props.disabled,
    playlistId: () => props.playlistId,
    choose: (file) => emit('choose', file),
})
const { dragging, loading, failed } = source

const state = computed(() => (loading.value ? 'loading' : dragging.value ? 'dragging' : 'idle'))
const blocked = computed(() => props.disabled || loading.value)
const accept = acceptedImageTypes.join(',')

function chooseFile(): void {
    if (!blocked.value) {
        fileInput.value?.click()
    }
}

function onFileChosen(event: Event): void {
    const input = event.target as HTMLInputElement
    const file = input.files?.[0]
    input.value = ''
    if (file) {
        failed.value = false
        emit('choose', file)
    }
}

/** Forgets the typed address and a failure, e.g. when the dialog opens again. */
function reset(): void {
    urlField.value?.reset()
    source.reset()
}

defineExpose({ reset })
</script>

<template>
    <div
        data-part="image-source"
        :data-state="state"
        role="group"
        tabindex="0"
        :aria-labelledby="hintId"
        :aria-disabled="disabled ? 'true' : undefined"
        :aria-busy="loading ? 'true' : undefined"
        @dragover="source.onDragOver"
        @dragleave="source.onDragLeave"
        @drop="source.onDrop"
        @paste="source.onPaste"
    >
        <slot />
        <BaseIcon name="image-drop" />
        <span :id="hintId" data-part="label" data-field="drop-hint">
            {{ t('images.source.dropHint') }}
        </span>
        <div data-part="view-actions">
            <BaseButton
                data-item="choose-file"
                icon="upload"
                :label="chooseLabel ?? t('images.source.choose')"
                :disabled="blocked"
                @click="chooseFile"
            />
            <slot name="actions" />
        </div>
        <ImageUrlField ref="urlField" :load="source.load" :disabled="blocked" />
        <BaseProgress v-if="loading" :label="t('images.source.loading')" />
        <BaseAlert v-if="failed" tone="error" :message="t('images.source.notLoaded')" />
        <input
            ref="fileInput"
            type="file"
            data-field="image-file"
            :accept="accept"
            hidden
            @change="onFileChosen"
        />
    </div>
</template>
