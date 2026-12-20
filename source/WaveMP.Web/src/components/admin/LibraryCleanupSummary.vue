<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { LibraryCleanupCategorySummary } from '@/api/generated/schema'
import { cleanupCategoryPresentation, cleanupRemovalPresentation } from '@/admin/libraryCleanup'
import { useFormat } from '@/composables/useFormat'

/**
 * The selected categories of the clean-up before anything is removed, each with the number and
 * size of its files as the server counted them and how they go.
 */
defineProps<{
    categories: readonly LibraryCleanupCategorySummary[]
}>()

const { t } = useI18n()
const format = useFormat()

function removalsText(category: LibraryCleanupCategorySummary): string {
    return category.removals
        .map((removal) => t(cleanupRemovalPresentation(removal).labelKey))
        .join(', ')
}
</script>

<template>
    <p data-part="cleanup-text">{{ t('libraryCleanup.confirmText') }}</p>
    <ul data-part="cleanup-summary" :aria-label="t('libraryCleanup.selectedLabel')">
        <li
            v-for="category in categories"
            :key="category.category"
            data-part="cleanup-summary-item"
            :data-item="cleanupCategoryPresentation(category.category).token"
        >
            <span data-part="label" data-item="category">{{
                t(cleanupCategoryPresentation(category.category).labelKey)
            }}</span>
            <span data-part="label" data-item="amount">{{
                t('libraryCleanup.amount', {
                    count: format.number(category.fileCount),
                    size: format.fileSize(category.totalSizeBytes),
                })
            }}</span>
            <span data-part="label" data-item="removals">{{ removalsText(category) }}</span>
        </li>
    </ul>
    <p data-part="cleanup-hint">{{ t('libraryCleanup.trashHint') }}</p>
</template>
