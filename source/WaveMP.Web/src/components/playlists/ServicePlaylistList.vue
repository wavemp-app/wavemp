<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { ServicePlaylist } from '@/api/generated/schema'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import { useFormat } from '@/composables/useFormat'
import { isLikedSongs, servicePlaylistStateOf } from '@/playlists/serviceImports'

/**
 * The playlists of the account of a streaming service to pick for an import: per playlist a
 * checkbox with its name (the saved songs under their name in the language of the user), its
 * owner and number of songs, whether an earlier import created a playlist of it and whether the
 * service shares its songs at all. The server decides what can be imported.
 */
const props = defineProps<{
    playlists: readonly ServicePlaylist[]
    chosen: ReadonlySet<string>
    /** Name of the service, e.g. "Spotify". */
    serviceName: string
    /** Name of the saved songs in the language of the user, e.g. "Liked Songs". */
    likedName?: string
    disabled?: boolean
}>()

const emit = defineEmits<{
    toggle: [playlist: ServicePlaylist, include: boolean]
}>()

const { t } = useI18n()
const format = useFormat()

function nameOf(playlist: ServicePlaylist): string {
    return isLikedSongs(playlist)
        ? (props.likedName ?? t('playlistImport.likedSongs'))
        : playlist.name
}
</script>

<template>
    <ul
        data-part="service-playlist-list"
        :aria-label="t('playlistImport.servicePlaylistsOf', { service: serviceName })"
    >
        <li
            v-for="playlist in playlists"
            :key="playlist.id"
            data-part="service-playlist"
            :data-state="servicePlaylistStateOf(playlist, chosen)"
            :data-kind="isLikedSongs(playlist) ? 'liked-songs' : 'playlist'"
        >
            <BaseCheckbox
                data-field="service-playlist"
                :model-value="chosen.has(playlist.id)"
                :label="nameOf(playlist)"
                :disabled="disabled || !playlist.canImport"
                @update:model-value="emit('toggle', playlist, $event)"
            />
            <span v-if="playlist.owner" data-part="label" data-field="owner">
                {{ playlist.owner }}
            </span>
            <span
                v-if="playlist.songCount !== null && playlist.songCount !== undefined"
                data-part="label"
                data-field="song-count"
            >
                {{
                    t('playlistImport.serviceSongCount', {
                        count: format.number(playlist.songCount),
                    })
                }}
            </span>
            <span v-if="playlist.importedPlaylistId" data-part="badge" data-state="imported">
                <BaseIcon name="import-playlist" />
                <span data-part="label">{{
                    t('playlistImport.importedAs', { name: playlist.importedPlaylistName ?? '' })
                }}</span>
            </span>
            <span v-if="!playlist.canImport" data-part="label" data-field="unavailable">
                {{ t('playlistImport.notReadable', { service: serviceName }) }}
            </span>
        </li>
    </ul>
</template>
