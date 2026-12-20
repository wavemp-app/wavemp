<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { ProtectedFile } from '@/api/generated/schema'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { useFormat } from '@/composables/useFormat'
import { fileKindKey, fileKindToken } from '@/library/presentation'

/**
 * The copy-protected files of the media folders in the review area: name, folder and media folder,
 * the hint that the file is protected and cannot be played, its tags, size and when the scan found
 * it, and the files of its song when it belongs to one (the song then plays another file).
 */
withDefaults(
    defineProps<{
        files: readonly ProtectedFile[]
        /** Accessible name of the list. */
        label: string
        /** Shown while the list loads again. */
        loading?: boolean
    }>(),
    { loading: false },
)

const { t } = useI18n()
const format = useFormat()

function tags(file: ProtectedFile): string {
    return [file.artist, file.title].filter((part) => !!part).join(' · ')
}
</script>

<template>
    <ul
        data-part="protected-file-list"
        :aria-label="label"
        :aria-busy="loading ? 'true' : undefined"
    >
        <li
            v-for="file in files"
            :key="file.id"
            data-part="protected-file"
            :data-kind="fileKindToken(file.kind)"
        >
            <div data-part="protected-file-info">
                <span data-part="protected-file-name">{{ file.fileName }}</span>
                <span data-part="protected-file-path">{{ file.directoryPath || '/' }}</span>
                <span data-part="protected-file-meta">
                    <span data-part="badge" data-state="protected">
                        <BaseIcon name="protected-file" />
                        <span data-part="label">{{ t('reviewInbox.protected.badge') }}</span>
                    </span>
                    <span data-part="label" data-item="kind">{{ t(fileKindKey(file.kind)) }}</span>
                    <span v-if="tags(file)" data-part="label" data-item="tags">{{
                        tags(file)
                    }}</span>
                    <span data-part="label" data-item="source">{{
                        t('reviewInbox.protected.source', { name: file.sourceName })
                    }}</span>
                    <span data-part="label" data-item="first-seen-at">{{
                        t('reviewInbox.added', { date: format.date(file.firstSeenAt) })
                    }}</span>
                    <span data-part="label" data-item="size">{{
                        format.fileSize(file.sizeBytes)
                    }}</span>
                </span>
            </div>
            <div v-if="file.trackId" data-part="protected-file-actions">
                <BaseLink
                    :to="{ name: 'admin-track-files', params: { id: file.trackId } }"
                    data-item="open-song-files"
                >
                    <BaseIcon name="show-files" />
                    <span data-part="label">{{
                        t('reviewInbox.protected.songFiles', { title: file.trackTitle ?? '' })
                    }}</span>
                </BaseLink>
            </div>
        </li>
    </ul>
</template>
