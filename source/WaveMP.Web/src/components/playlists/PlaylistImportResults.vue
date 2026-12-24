<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { ImportedPlaylist } from '@/api/generated/schema'
import BaseLink from '@/components/base/BaseLink.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * The playlists an import created or updated, each a link with the number of songs found and
 * wanted, and a badge for those it updated.
 */
defineProps<{
    items: readonly ImportedPlaylist[]
}>()

const { t } = useI18n()
const format = useFormat()
</script>

<template>
    <ul data-part="import-result-list" :aria-label="t('playlistImport.resultLabel')">
        <li
            v-for="item in items"
            :key="item.playlist?.id ?? ''"
            data-part="import-result"
            :data-state="item.updated ? 'updated' : 'created'"
        >
            <BaseLink
                v-if="item.playlist?.id"
                :to="{ name: 'playlist', params: { id: item.playlist.id } }"
            >
                {{ item.playlist.name }}
            </BaseLink>
            <span v-if="item.updated" data-part="badge" data-state="updated">
                <span data-part="label">{{ t('playlistImport.updated') }}</span>
            </span>
            <span data-part="label">
                {{
                    t('playlistImport.resultCounts', {
                        inLibrary: format.number(item.inLibraryCount ?? 0),
                        wanted: format.number(item.wantedCount ?? 0),
                    })
                }}
            </span>
        </li>
    </ul>
</template>
