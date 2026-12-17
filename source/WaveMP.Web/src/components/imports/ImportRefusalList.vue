<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import { importRefusalKey } from '@/imports/presentation'
import type { RefusedImport } from '@/stores/imports'

/** Files the server did not take for the import, each with why and the button that closes it. */
defineProps<{
    refused: readonly RefusedImport[]
}>()

const emit = defineEmits<{
    dismiss: [key: number]
}>()

const { t } = useI18n()
</script>

<template>
    <ul data-part="media-import-refusals" :aria-label="t('imports.refusals')">
        <li v-for="entry in refused" :key="entry.key" data-part="media-import-refusal">
            <BaseAlert
                tone="error"
                :message="
                    t('imports.refused', {
                        name: entry.fileName,
                        reason: t(importRefusalKey(entry.reason)),
                    })
                "
            />
            <BaseButton
                variant="icon"
                icon="close"
                data-item="dismiss"
                :label="t('imports.dismiss', { name: entry.fileName })"
                @click="emit('dismiss', entry.key)"
            />
        </li>
    </ul>
</template>
