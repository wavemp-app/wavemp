<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { TrashedFile } from '@/api/generated/schema'
import { trashReasonPresentation } from '@/admin/presentation'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * The files in the trash: name, folder and media folder, why it went into the trash, when, when it
 * is deleted for good and its size, each with the buttons that restore it and delete it for good.
 */
withDefaults(
    defineProps<{
        files: readonly TrashedFile[]
        /** Id of the file that is being restored or deleted. */
        busy?: string | null
        /** Shown while the list loads again. */
        loading?: boolean
    }>(),
    { busy: null, loading: false },
)

const emit = defineEmits<{
    restore: [file: TrashedFile]
    delete: [file: TrashedFile]
}>()

const { t } = useI18n()
const format = useFormat()

function dateTime(date: string | null | undefined): string {
    return date ? format.date(date, { dateStyle: 'medium', timeStyle: 'short' }) : ''
}
</script>

<template>
    <ul
        data-part="trash-list"
        :aria-label="t('adminTrash.list')"
        :aria-busy="loading ? 'true' : undefined"
    >
        <li
            v-for="file in files"
            :key="file.id"
            data-part="trash-item"
            :data-kind="trashReasonPresentation(file.reason).token"
            :data-state="busy === file.id ? 'busy' : undefined"
        >
            <div data-part="trash-info">
                <span data-part="trash-name">{{ file.fileName }}</span>
                <span data-part="trash-path">{{ file.directoryPath || '/' }}</span>
                <span data-part="trash-meta">
                    <span
                        data-part="badge"
                        :data-state="trashReasonPresentation(file.reason).token"
                    >
                        <span data-part="label">{{
                            t(trashReasonPresentation(file.reason).labelKey)
                        }}</span>
                    </span>
                    <span v-if="file.sourceName" data-part="label" data-item="source">{{
                        t('adminTrash.source', { name: file.sourceName })
                    }}</span>
                    <span data-part="label" data-item="trashed-at">{{
                        t('adminTrash.trashedAt', { date: dateTime(file.trashedAt) })
                    }}</span>
                    <span data-part="label" data-item="expires-at">{{
                        t('adminTrash.expiresAt', { date: dateTime(file.expiresAt) })
                    }}</span>
                    <span data-part="label" data-item="size">{{
                        format.fileSize(file.sizeBytes)
                    }}</span>
                </span>
            </div>
            <div data-part="trash-actions">
                <BaseButton
                    variant="icon"
                    icon="restore-file"
                    data-item="restore-file"
                    :label="t('adminTrash.restore', { name: file.fileName })"
                    :disabled="busy !== null"
                    @click="emit('restore', file)"
                />
                <BaseButton
                    variant="icon"
                    icon="delete"
                    data-item="delete-file"
                    :label="t('adminTrash.delete', { name: file.fileName })"
                    :disabled="busy !== null"
                    @click="emit('delete', file)"
                />
            </div>
        </li>
    </ul>
</template>
