<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BackButton from './BackButton.vue'
import CoverSourceFields from './CoverSourceFields.vue'

/**
 * Editor of an album for admins in a dialog: its one picture with the picture search (see
 * CoverSourceFields). Saving sets the chosen picture and closes the dialog, also if nothing was
 * chosen, but stays open when the picture had to be kept in the data folder or could not be set,
 * which it then shows.
 */
const props = defineProps<{
    albumId: string
}>()

const emit = defineEmits<{
    saved: []
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const coverSource = ref<InstanceType<typeof CoverSourceFields> | null>(null)
const finishing = ref(false)

const canSave = computed(() => !finishing.value && !coverSource.value?.busy)

async function submit(): Promise<void> {
    if (finishing.value) {
        return
    }

    finishing.value = true
    try {
        const coverSet = (await coverSource.value?.save()) ?? 'none'
        if (coverSet === 'none' || coverSet === 'media-folder') {
            open.value = false
        }
    } finally {
        finishing.value = false
    }
}
</script>

<template>
    <BaseDialog v-model:open="open" :title="t('albumMetadata.title')">
        <template #header-start>
            <BackButton variant="icon" :history="false" @close="open = false" />
        </template>
        <CoverSourceFields
            ref="coverSource"
            owner="album"
            :id="props.albumId"
            :active="open"
            @saved="emit('saved')"
        />
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                :label="t('albumMetadata.save')"
                :disabled="!canSave"
                @click="submit"
            />
        </template>
    </BaseDialog>
</template>
