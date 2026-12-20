<script setup lang="ts">
import { useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type {
    LibraryCleanup,
    LibraryCleanupCategory,
    LibraryCleanupCategorySummary,
} from '@/api/generated/schema'
import { cleanupCategoryPresentation, cleanupRemovalPresentation } from '@/admin/libraryCleanup'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import LibraryCleanupFiles from '@/components/admin/LibraryCleanupFiles.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * The categories of the clean-up as the server counted them, each with the number and size of its
 * files and how they go, a checkbox and a button that expands it to its files. A category without
 * files cannot be selected. The slot files replaces the files of an expanded category.
 */
const props = defineProps<{
    overview: LibraryCleanup
    selected: readonly LibraryCleanupCategory[]
    expanded: readonly LibraryCleanupCategory[]
}>()

const emit = defineEmits<{
    select: [category: LibraryCleanupCategory, selected: boolean]
    toggle: [category: LibraryCleanupCategory]
}>()

defineSlots<{
    files?: (props: { category: LibraryCleanupCategory; id: string }) => unknown
}>()

const { t } = useI18n()
const format = useFormat()
const idPrefix = useId()

function isSelected(category: LibraryCleanupCategorySummary): boolean {
    return props.selected.includes(category.category)
}

function isExpanded(category: LibraryCleanupCategorySummary): boolean {
    return props.expanded.includes(category.category)
}

function filesId(category: LibraryCleanupCategorySummary): string {
    return `${idPrefix}-${cleanupCategoryPresentation(category.category).token}`
}

function label(category: LibraryCleanupCategorySummary): string {
    return t(cleanupCategoryPresentation(category.category).labelKey)
}

function amount(count: number, size: number): string {
    return t('libraryCleanup.amount', { count: format.number(count), size: format.fileSize(size) })
}

function removalsText(category: LibraryCleanupCategorySummary): string {
    return category.removals
        .map((removal) => t(cleanupRemovalPresentation(removal).labelKey))
        .join(', ')
}
</script>

<template>
    <p data-part="cleanup-text">{{ t('libraryCleanup.intro') }}</p>
    <p data-part="cleanup-total">
        {{
            t('libraryCleanup.found', {
                amount: amount(overview.fileCount, overview.totalSizeBytes),
                date: format.date(overview.checkedAt, { timeStyle: 'short' }),
            })
        }}
    </p>
    <ul data-part="cleanup-categories" :aria-label="t('libraryCleanup.categoriesLabel')">
        <li
            v-for="category in overview.categories"
            :key="category.category"
            data-part="cleanup-category"
            :data-item="cleanupCategoryPresentation(category.category).token"
            :data-state="isSelected(category) ? 'selected' : undefined"
            :data-empty="category.fileCount === 0 ? 'true' : undefined"
        >
            <div data-part="cleanup-category-header">
                <BaseCheckbox
                    :model-value="isSelected(category)"
                    :label="label(category)"
                    :hint="t(cleanupCategoryPresentation(category.category).hintKey)"
                    :disabled="category.fileCount === 0"
                    @update:model-value="emit('select', category.category, $event)"
                />
                <span data-part="cleanup-category-meta">
                    <span data-part="label" data-item="amount">{{
                        amount(category.fileCount, category.totalSizeBytes)
                    }}</span>
                    <span data-part="label" data-item="removals">{{ removalsText(category) }}</span>
                </span>
                <BaseButton
                    v-if="category.fileCount > 0"
                    data-item="toggle-files"
                    dropdown
                    :state="isExpanded(category) ? 'expanded' : undefined"
                    :aria-expanded="isExpanded(category) ? 'true' : 'false'"
                    :aria-controls="filesId(category)"
                    :label="
                        t(
                            isExpanded(category)
                                ? 'libraryCleanup.hideFiles'
                                : 'libraryCleanup.showFiles',
                            {
                                name: label(category),
                            },
                        )
                    "
                    @click="emit('toggle', category.category)"
                />
            </div>
            <template v-if="isExpanded(category) && category.fileCount > 0">
                <slot name="files" :category="category.category" :id="filesId(category)">
                    <LibraryCleanupFiles :id="filesId(category)" :category="category.category" />
                </slot>
            </template>
        </li>
    </ul>
</template>
