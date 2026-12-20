<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { LibraryCleanupFile } from '@/api/generated/schema'
import { cleanupRemovalPresentation } from '@/admin/libraryCleanup'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * The files of a category of the clean-up loaded so far: path, media folder, date of the last
 * change, size and how the file goes, with a button for the next page while there are more.
 */
defineProps<{
    files: readonly LibraryCleanupFile[]
    /** Number of the files of the category on the server. */
    total: number
    status: 'loading' | 'ready' | 'error'
}>()

const emit = defineEmits<{
    more: []
    retry: []
}>()

const { t } = useI18n()
const format = useFormat()

function dateTime(date: string): string {
    return format.date(date, { dateStyle: 'medium', timeStyle: 'short' })
}
</script>

<template>
    <div data-part="cleanup-files" :aria-busy="status === 'loading' ? 'true' : undefined">
        <ul v-if="files.length > 0" data-part="cleanup-file-list">
            <li
                v-for="file in files"
                :key="`${file.sourceId ?? ''}/${file.path}`"
                data-part="cleanup-file"
                :data-kind="cleanupRemovalPresentation(file.removal).token"
            >
                <span data-part="file-path">{{ file.path }}</span>
                <span data-part="file-meta">
                    <span
                        data-part="badge"
                        :data-state="cleanupRemovalPresentation(file.removal).token"
                    >
                        <span data-part="label">{{
                            t(cleanupRemovalPresentation(file.removal).labelKey)
                        }}</span>
                    </span>
                    <span v-if="file.sourceName" data-part="label" data-item="source">{{
                        t('libraryCleanup.source', { name: file.sourceName })
                    }}</span>
                    <span v-if="file.modifiedAt" data-part="label" data-item="modified-at">{{
                        dateTime(file.modifiedAt)
                    }}</span>
                    <span data-part="label" data-item="size">{{
                        format.fileSize(file.sizeBytes)
                    }}</span>
                </span>
            </li>
        </ul>
        <p v-if="status === 'loading'" data-part="cleanup-status" aria-live="polite">
            {{ t('libraryCleanup.filesLoading') }}
        </p>
        <template v-else-if="status === 'error'">
            <BaseAlert tone="error" :message="t('libraryCleanup.filesError')" />
            <BaseButton
                data-item="retry-files"
                :label="t('library.retry')"
                @click="emit('retry')"
            />
        </template>
        <p v-else-if="files.length === 0" data-part="cleanup-status">
            {{ t('libraryCleanup.noFiles') }}
        </p>
        <BaseButton
            v-if="status === 'ready' && files.length < total"
            data-item="more-files"
            :label="
                t('libraryCleanup.moreFiles', {
                    shown: format.number(files.length),
                    total: format.number(total),
                })
            "
            @click="emit('more')"
        />
    </div>
</template>
