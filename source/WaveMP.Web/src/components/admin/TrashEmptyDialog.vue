<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { TrashSummary } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import { useFormat } from '@/composables/useFormat'

/** Asks before the trash is emptied, with the number and total size of the files in it. */
defineProps<{
    summary: TrashSummary | null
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
        data-item="empty-trash"
        :title="t('adminTrash.emptyDialog.title')"
    >
        <p>
            {{
                t('adminTrash.emptyDialog.text', {
                    count: format.number(summary?.count ?? 0),
                    size: format.fileSize(summary?.totalSizeBytes ?? 0),
                })
            }}
        </p>
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                data-item="confirm-empty-trash"
                :label="t('adminTrash.emptyDialog.confirm')"
                :disabled="busy"
                @click="emit('confirm')"
            />
        </template>
    </BaseDialog>
</template>
