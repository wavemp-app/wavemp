<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { ImportedPlaylist, Playlist } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import TileList, { type Tile } from '@/components/library/TileList.vue'
import PlaylistEditDialog from '@/components/playlists/PlaylistEditDialog.vue'
import PlaylistImportDialog from '@/components/playlists/PlaylistImportDialog.vue'
import ServicePlaylistImportDialog from '@/components/playlists/ServicePlaylistImportDialog.vue'
import { useLibraryTiles } from '@/composables/useLibraryTiles'
import { usePlaylistsStore } from '@/stores/playlists'
import { useSmartPlaylistsStore } from '@/stores/smartPlaylists'
import { useStreamingStore } from '@/stores/streaming'
import { useMediaServersStore } from '@/stores/mediaServers'
import { useYouTubeStore } from '@/stores/youTube'
import { importServicesOf, serviceNameKey, type ImportService } from '@/playlists/serviceImports'

/**
 * The playlists and smart playlists of the current profile as tiles, together sorted by name and
 * led by the automatic list "Recently played". Creates new playlists (the route /playlists/new
 * opens the dialog at once, sidebar), leads to the editor of a new smart playlist and imports
 * playlists from files, and from the streaming services the profile set up (Spotify once its
 * account is connected, Apple Music once the server has a MusicKit key, YouTube Music once the
 * Google account of the profile is connected).
 */
const props = withDefaults(
    defineProps<{
        create?: boolean
    }>(),
    { create: false },
)

const { t } = useI18n()
const libraryTiles = useLibraryTiles()
const router = useRouter()
const playlists = usePlaylistsStore()
const smartPlaylists = useSmartPlaylistsStore()
const streaming = useStreamingStore()
const youTube = useYouTubeStore()
const mediaServers = useMediaServersStore()

const creating = ref(false)
const importing = ref(false)
/** The service whose playlists are imported; the dialog stays mounted while it closes. */
const importService = ref<ImportService | null>(null)
const importingFromService = ref(false)
const importServices = computed(() =>
    importServicesOf(streaming.services, youTube.connection, mediaServers.servers),
)
/** Set once a new playlist opens, so closing the dialog does not lead back to the overview. */
let opening = false

const tiles = computed<Tile[]>(() => [
    {
        id: 'recently-played',
        kind: 'recently-played',
        title: t('playlists.recentlyPlayed'),
        subtitle: t('playlists.automatic'),
        to: { name: 'playlists-recently-played' },
    },
    ...[
        ...playlists.playlists.map((playlist) => libraryTiles.playlist(playlist)),
        ...smartPlaylists.smartPlaylists.map((item) => libraryTiles.smartPlaylist(item)),
    ].sort((a, b) => a.title.localeCompare(b.title, undefined, { sensitivity: 'base' })),
])

const empty = computed(
    () =>
        playlists.status === 'ready' &&
        playlists.playlists.length === 0 &&
        smartPlaylists.smartPlaylists.length === 0,
)
const failed = computed(() => playlists.status === 'error' || smartPlaylists.status === 'error')

function load(): void {
    void playlists.load()
    void smartPlaylists.load()
    void streaming.load()
    void youTube.load()
    void mediaServers.load()
}

function importFrom(service: ImportService): void {
    importService.value = service
    importingFromService.value = true
}

function created(playlist: Playlist): void {
    if (playlist.id) {
        opening = true
        const target = { name: 'playlist', params: { id: playlist.id } }
        void (props.create ? router.replace(target) : router.push(target))
    }
}

/** The new and updated playlists join the overview and the sidebar. */
function imported(items: readonly ImportedPlaylist[]): void {
    for (const item of items) {
        playlists.apply(item.playlist ?? undefined)
    }
}

watch(
    () => props.create,
    (value) => {
        if (value) {
            creating.value = true
        }
    },
    { immediate: true },
)

// /playlists/new stands for the open dialog; closing it leads back to the overview.
watch(creating, (value) => {
    if (!value && props.create && !opening) {
        void router.replace({ name: 'playlists' })
    }
})

onMounted(load)
</script>

<template>
    <div
        data-part="view"
        data-view="playlists"
        :aria-busy="
            playlists.status === 'loading' || smartPlaylists.status === 'loading'
                ? 'true'
                : undefined
        "
    >
        <div data-part="view-actions">
            <BaseButton
                data-item="create-playlist"
                variant="primary"
                icon="add"
                :label="t('playlists.create')"
                @click="creating = true"
            />
            <BaseButton
                data-item="create-smart-playlist"
                icon="create-smart-playlist"
                :label="t('smartPlaylists.new')"
                @click="router.push({ name: 'smart-playlists-new' })"
            />
            <BaseButton
                data-item="import-playlists"
                icon="import-playlist"
                :label="t('playlistImport.open')"
                @click="importing = true"
            />
            <BaseButton
                v-for="service in importServices"
                :key="service"
                :data-item="`import-${service}-playlists`"
                icon="import-playlist"
                :label="t('playlistImport.fromService', { service: t(serviceNameKey(service)) })"
                @click="importFrom(service)"
            />
        </div>
        <div v-if="failed" data-part="empty-state">
            <p data-part="empty-state-title">{{ t('playlists.errors.loadFailed') }}</p>
            <BaseButton :label="t('library.retry')" @click="load" />
        </div>
        <TileList :tiles="tiles" :label="t('nav.playlists')" />
        <div v-if="empty" data-part="empty-state">
            <p data-part="empty-state-title">{{ t('playlists.emptyTitle') }}</p>
            <p data-part="empty-state-text">{{ t('playlists.emptyText') }}</p>
        </div>
        <PlaylistEditDialog v-model:open="creating" @saved="created" />
        <PlaylistImportDialog v-model:open="importing" @imported="imported" />
        <ServicePlaylistImportDialog
            v-if="importService"
            v-model:open="importingFromService"
            :service="importService"
            @imported="imported"
        />
    </div>
</template>
