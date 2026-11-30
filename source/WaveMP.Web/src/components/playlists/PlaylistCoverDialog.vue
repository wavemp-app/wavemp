<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import ImageSourceField from '@/components/images/ImageSourceField.vue'

/**
 * Takes the own cover of a playlist (dialog playlist-cover) from a file, a drop, a paste or an
 * address (see ImageSourceField; the server loads an address for the owner of the playlist).
 * Emits choose with the picture; the page checks and uploads it and closes the dialog.
 */
withDefaults(
    defineProps<{
        playlistId: string
        busy?: boolean
        error?: string | null
    }>(),
    { busy: false, error: null },
)

const emit = defineEmits<{
    choose: [file: File]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const source = ref<InstanceType<typeof ImageSourceField> | null>(null)

watch(open, (isOpen) => {
    if (isOpen) {
        source.value?.reset()
    }
})
</script>

<template>
    <BaseDialog v-model:open="open" data-item="playlist-cover" :title="t('playlists.changeCover')">
        <ImageSourceField
            v-if="open"
            ref="source"
            :playlist-id="playlistId"
            :disabled="busy"
            @choose="emit('choose', $event)"
        />
        <BaseAlert v-if="error" tone="error" :message="error" />
        <template #footer>
            <BaseButton :label="t('actions.cancel')" :disabled="busy" @click="open = false" />
        </template>
    </BaseDialog>
</template>
