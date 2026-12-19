<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrackDeletion } from '@/api/generated/schema'
import { useFormat } from '@/composables/useFormat'
import { fileKindKey, fileKindToken } from '@/library/presentation'

/**
 * What the server says a deletion removes: every file with its size and the total, and, when the
 * song leaves the library, the plays, ratings, playlist entries and favorites of all profiles that
 * go with it. Without a deletion it says that the server is still asked.
 */
const props = defineProps<{
    /** The answer of the server; null while it is asked. */
    deletion: TrackDeletion | null
    /** Title of the song, for the texts. */
    title: string
}>()

const { t } = useI18n()
const format = useFormat()

/** The data of the profiles that goes with the song, the kinds without any left out. */
const lostData = computed(() => {
    const value = props.deletion
    if (!value?.deletesSong) {
        return []
    }

    return [
        { item: 'plays', key: 'plays', count: value.playCount },
        { item: 'ratings', key: 'ratings', count: value.ratingCount },
        { item: 'playlist-entries', key: 'playlistEntries', count: value.playlistEntryCount },
        { item: 'favorites', key: 'favorites', count: value.favoriteCount },
    ]
        .filter((entry) => entry.count > 0)
        .map((entry) => ({
            item: entry.item,
            text: t(`trackDeletion.data.${entry.key}`, { count: format.number(entry.count) }),
        }))
})
</script>

<template>
    <p v-if="!deletion" data-part="deletion-status" aria-live="polite">
        {{ t('trackDeletion.loading') }}
    </p>
    <template v-else>
        <p data-part="deletion-text">
            {{
                deletion.deletesSong
                    ? t('trackDeletion.songText', { title })
                    : t('trackDeletion.filesText', {
                          title,
                          count: format.number(deletion.remainingFileCount ?? 0),
                      })
            }}
        </p>
        <ul data-part="deletion-files" :aria-label="t('trackDeletion.filesLabel')">
            <li
                v-for="file in deletion.files ?? []"
                :key="file.id"
                data-part="deletion-file"
                :data-state="fileKindToken(file.kind)"
            >
                <span data-part="file-path">{{ file.relativePath }}</span>
                <span data-part="file-meta">
                    <span data-part="badge" :data-state="fileKindToken(file.kind)">
                        <span data-part="label">{{ t(fileKindKey(file.kind)) }}</span>
                    </span>
                    <span data-part="label" data-item="size">
                        {{ format.fileSize(file.sizeBytes ?? 0) }}
                    </span>
                </span>
            </li>
        </ul>
        <p data-part="deletion-total">
            {{
                t('trackDeletion.total', {
                    count: format.number(deletion.files?.length ?? 0),
                    size: format.fileSize(deletion.totalSizeBytes ?? 0),
                })
            }}
        </p>
        <template v-if="lostData.length > 0">
            <p data-part="deletion-text" data-item="data">{{ t('trackDeletion.dataText') }}</p>
            <ul data-part="deletion-data" :aria-label="t('trackDeletion.dataLabel')">
                <li
                    v-for="entry in lostData"
                    :key="entry.item"
                    data-part="deletion-data-item"
                    :data-item="entry.item"
                >
                    {{ entry.text }}
                </li>
            </ul>
        </template>
        <p data-part="deletion-hint">{{ t('trackDeletion.trashHint') }}</p>
    </template>
</template>
