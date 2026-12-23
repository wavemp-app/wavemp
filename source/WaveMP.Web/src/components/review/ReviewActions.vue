<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'

/**
 * Actions on a song of the review inbox: "Save and mark as reviewed" (the highlighted button)
 * submits the metadata editor (the form formId), "Save" saves the same way but stays on the song
 * without marking it, "Mark as reviewed" marks it without changes and "Skip" leaves it
 * unreviewed. Where the admin may delete songs, "Delete song" asks to delete it (the page shows
 * the dialog).
 */
defineProps<{
    /** id of the form of the metadata editor. */
    formId: string
    /** Whether the editor can save, i.e. the file is writable and nothing is saved right now. */
    canSave: boolean
    busy?: boolean
    /** Offers to delete the song. */
    canDelete?: boolean
}>()

const emit = defineEmits<{
    save: []
    markReviewed: []
    skip: []
    delete: []
}>()

const { t } = useI18n()
</script>

<template>
    <div data-part="review-actions" role="group" :aria-label="t('reviewInbox.actionsLabel')">
        <BaseButton
            type="submit"
            variant="primary"
            data-item="save-and-review"
            icon="review-done"
            :form="formId"
            :label="t('reviewInbox.saveAndReview')"
            :disabled="!canSave || busy"
        />
        <BaseButton
            data-item="save"
            icon="review-save"
            :label="t('reviewInbox.save')"
            :disabled="!canSave || busy"
            @click="emit('save')"
        />
        <BaseButton
            data-item="mark-reviewed"
            icon="review-done"
            :label="t('reviewInbox.markReviewed')"
            :disabled="busy"
            @click="emit('markReviewed')"
        />
        <BaseButton
            data-item="skip"
            icon="review-skip"
            :label="t('reviewInbox.skip')"
            :disabled="busy"
            @click="emit('skip')"
        />
        <BaseButton
            v-if="canDelete"
            data-item="delete-song"
            icon="delete"
            :label="t('reviewInbox.deleteSong')"
            :disabled="busy"
            @click="emit('delete')"
        />
    </div>
</template>
