<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { AutoOrganizeQueueEntry } from '@/api/generated/schema'
import { queueEntryPath, queueTriggerKey, queueWaitKey, queueToken } from '@/admin/organize'
import { runDateTimeFormat } from '@/admin/presentation'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * The songs waiting for automatic organizing, the next due first: each auto-organize-entry with
 * why it waits in data-state and the change that queued it in data-trigger.
 */
defineProps<{
    entries: AutoOrganizeQueueEntry[]
    /** Whether the list is being loaded (aria-busy). */
    loading?: boolean
}>()

const { t } = useI18n()
const format = useFormat()

function title(entry: AutoOrganizeQueueEntry): string {
    return entry.title || entry.baseName || ''
}
</script>

<template>
    <ul
        data-part="auto-organize-queue"
        :aria-label="t('organize.queue.label')"
        :aria-busy="loading ? 'true' : undefined"
    >
        <li
            v-for="entry in entries"
            :key="entry.trackId ?? ''"
            data-part="auto-organize-entry"
            :data-state="queueToken(entry.wait)"
            :data-trigger="queueToken(entry.trigger)"
        >
            <BaseIcon name="organize-automatic" />
            <div data-part="auto-organize-entry-info">
                <span data-part="auto-organize-entry-title">
                    <BaseLink :to="{ name: 'library-track', params: { id: entry.trackId ?? '' } }">
                        {{ title(entry) }}
                    </BaseLink>
                    <span v-if="entry.artist?.name" data-part="label" data-field="artist">
                        {{ entry.artist.name }}
                    </span>
                </span>
                <span data-part="auto-organize-entry-meta">
                    <span data-part="badge" :data-state="`wait ${queueToken(entry.wait)}`">
                        <span data-part="label">{{ t(queueWaitKey(entry.wait)) }}</span>
                    </span>
                    <span data-part="label" data-field="trigger">
                        {{ t(queueTriggerKey(entry.trigger)) }}
                    </span>
                    <span v-if="entry.changedAt" data-part="label" data-field="changed-at">
                        {{ format.date(entry.changedAt, runDateTimeFormat) }}
                    </span>
                </span>
                <span data-part="auto-organize-entry-location">
                    <span data-part="label" data-field="source">{{ entry.sourceName }}</span>
                    <span data-part="label" data-field="path">{{ queueEntryPath(entry) }}</span>
                </span>
            </div>
        </li>
    </ul>
</template>
