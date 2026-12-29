<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * Bulk actions of the review inbox: a checkbox that selects all loaded songs that are not reviewed
 * yet (or none), the selection mode in which a tap on a song adds or removes it (for phones), the
 * number of selected songs, the button that opens the editor of several songs, the button that
 * writes the proposed genres of the selected songs (enabled while some of them have one) and the
 * button that marks them as reviewed.
 */
const props = defineProps<{
    /** Number of selected songs. */
    selectedCount: number
    /** Number of loaded songs that can be selected. */
    selectableCount: number
    /** Whether the selection mode is on. */
    selecting?: boolean
    /** Whether the editor of several songs is open. */
    editing?: boolean
    /** Number of selected songs with a proposed genre. */
    genreCount?: number
    busy?: boolean
}>()

const emit = defineEmits<{
    selectAll: [selected: boolean]
    selecting: [on: boolean]
    edit: []
    applyGenres: []
    markReviewed: []
}>()

const { t } = useI18n()
const format = useFormat()

const allSelected = computed({
    get: () => props.selectableCount > 0 && props.selectedCount >= props.selectableCount,
    set: (value: boolean) => emit('selectAll', value),
})
</script>

<template>
    <div
        data-part="review-bulk"
        role="group"
        :aria-label="t('reviewInbox.bulkLabel')"
        :data-state="selectedCount > 0 ? 'selected' : 'empty'"
    >
        <BaseCheckbox
            v-model="allSelected"
            :label="t('reviewInbox.selectAll')"
            :disabled="selectableCount === 0 || busy"
        />
        <BaseButton
            data-item="selection-mode"
            icon="review-select"
            :label="t('reviewInbox.selectionMode')"
            :pressed="!!selecting"
            :disabled="selectableCount === 0"
            @click="emit('selecting', !selecting)"
        />
        <span data-part="label" data-field="selected-count" aria-live="polite">
            {{ t('reviewInbox.selectedCount', { count: format.number(selectedCount) }) }}
        </span>
        <BaseButton
            data-item="edit-selected"
            icon="edit"
            :label="t('reviewInbox.editSelected')"
            :pressed="!!editing"
            :disabled="selectedCount === 0 || busy"
            @click="emit('edit')"
        />
        <BaseButton
            data-item="apply-selected-genres"
            icon="review-done"
            :label="
                t('reviewInbox.genres.applySelected', { count: format.number(genreCount ?? 0) })
            "
            :disabled="(genreCount ?? 0) === 0 || busy"
            @click="emit('applyGenres')"
        />
        <BaseButton
            data-item="mark-selected-reviewed"
            icon="review-done"
            :label="t('reviewInbox.markSelected')"
            :disabled="selectedCount === 0 || busy"
            @click="emit('markReviewed')"
        />
    </div>
</template>
