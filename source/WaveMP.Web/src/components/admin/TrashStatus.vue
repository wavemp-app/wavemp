<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrashSummary } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * State of the trash of the media folders: the number and total size of the files in it, how many
 * days they are kept, and the button that empties it (state "empty" without files, else
 * "filled").
 */
const props = withDefaults(
    defineProps<{
        /** Number and size of the files as the server counts them. */
        summary: TrashSummary | null
        /** Whether the trash is being emptied. */
        emptying?: boolean
    }>(),
    { emptying: false },
)

const emit = defineEmits<{
    empty: []
}>()

const { t } = useI18n()
const format = useFormat()

const count = computed(() => props.summary?.count ?? 0)
const statistics = computed(() => [
    { id: 'files', labelKey: 'adminTrash.stats.files', text: format.number(count.value) },
    {
        id: 'size',
        labelKey: 'adminTrash.stats.size',
        text: format.fileSize(props.summary?.totalSizeBytes ?? 0),
    },
    {
        id: 'retention',
        labelKey: 'adminTrash.stats.retention',
        text: format.number(props.summary?.retentionDays ?? 0),
    },
])
</script>

<template>
    <div data-part="trash-status" :data-state="count > 0 ? 'filled' : 'empty'">
        <dl data-part="stat-list" :aria-label="t('adminTrash.stats.label')">
            <div
                v-for="item in statistics"
                :key="item.id"
                data-part="stat-item"
                :data-item="item.id"
            >
                <dt data-part="label">{{ t(item.labelKey) }}</dt>
                <dd data-part="stat-value">{{ item.text }}</dd>
            </div>
        </dl>
        <span data-part="label">{{ t('adminTrash.hint') }}</span>
        <BaseButton
            data-item="empty-trash"
            icon="delete"
            :label="t('adminTrash.emptyNow')"
            :disabled="emptying || count === 0"
            @click="emit('empty')"
        />
    </div>
</template>
