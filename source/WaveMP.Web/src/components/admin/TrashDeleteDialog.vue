<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { TrashedFile } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import { useFormat } from '@/composables/useFormat'

/** Asks before a file of the trash is deleted for good, with its path and size. */
defineProps<{
    file: TrashedFile | null
    busy?: boolean
}>()

const emit = defineEmits<{
    confirm: []
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const format = useFormat()
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="delete-trashed-file"
        :title="t('adminTrash.deleteDialog.title')"
    >
        <p>
            {{
                t('adminTrash.deleteDialog.text', {
                    path: file?.originalPath ?? '',
                    size: format.fileSize(file?.sizeBytes ?? 0),
                })
            }}
        </p>
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                data-item="confirm-delete-file"
                :label="t('adminTrash.deleteDialog.confirm')"
                :disabled="busy"
                @click="emit('confirm')"
            />
        </template>
    </BaseDialog>
</template>
