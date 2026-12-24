<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { ApiKey } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'

/** Asks before a personal API key is revoked; tools that use it stop working at once. */
defineProps<{
    apiKey: ApiKey | null
    busy: boolean
}>()

const emit = defineEmits<{
    confirm: []
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="revoke-api-key"
        :title="t('apiKeys.revokeDialog.title')"
    >
        <p>{{ t('apiKeys.revokeDialog.text', { name: apiKey?.name ?? '' }) }}</p>
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                data-item="confirm-revoke-api-key"
                :label="t('apiKeys.revokeDialog.confirm')"
                :disabled="busy"
                @click="emit('confirm')"
            />
        </template>
    </BaseDialog>
</template>
