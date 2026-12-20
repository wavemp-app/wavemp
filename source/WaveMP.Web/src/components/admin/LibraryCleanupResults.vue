<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { LibraryCleanupResult } from '@/api/generated/schema'
import { cleanupCategoryPresentation } from '@/admin/libraryCleanup'
import { useFormat } from '@/composables/useFormat'

/** What a removal of the clean-up did: in total and per category, with the files that stayed. */
defineProps<{
    result: LibraryCleanupResult
}>()

const { t } = useI18n()
const format = useFormat()

function amount(count: number, size: number): string {
    return t('libraryCleanup.amount', { count: format.number(count), size: format.fileSize(size) })
}
</script>

<template>
    <p data-part="cleanup-text">
        {{
            t('libraryCleanup.resultText', {
                amount: amount(result.removedCount, result.removedSizeBytes),
            })
        }}
    </p>
    <ul data-part="cleanup-results" :aria-label="t('libraryCleanup.resultsLabel')">
        <li
            v-for="entry in result.categories"
            :key="entry.category"
            data-part="cleanup-result"
            :data-item="cleanupCategoryPresentation(entry.category).token"
            :data-state="entry.failedCount > 0 ? 'partial' : 'done'"
        >
            <span data-part="label" data-item="category">{{
                t(cleanupCategoryPresentation(entry.category).labelKey)
            }}</span>
            <span data-part="label" data-item="amount">{{
                amount(entry.removedCount, entry.removedSizeBytes)
            }}</span>
            <span v-if="entry.failedCount > 0" data-part="label" data-item="failed">{{
                t('libraryCleanup.failed', { count: format.number(entry.failedCount) })
            }}</span>
        </li>
    </ul>
</template>
