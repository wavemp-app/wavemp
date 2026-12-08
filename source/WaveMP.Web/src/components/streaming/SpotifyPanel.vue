<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, shallowRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseSegmentedControl, {
    type SegmentOption,
} from '@/components/base/BaseSegmentedControl.vue'
import BaseSelect from '@/components/base/BaseSelect.vue'
import StreamingList from '@/components/streaming/StreamingList.vue'
import StreamingRemote from '@/components/streaming/StreamingRemote.vue'
import { useFormat } from '@/composables/useFormat'
import { useStreamingStore } from '@/stores/streaming'
import {
    listSpotifyAlbumTracks,
    listSpotifyPlaylists,
    listSpotifyPlaylistTracks,
    listSpotifySavedAlbums,
    listSpotifySavedTracks,
} from '@/streaming/api'
import {
    spotifyAlbumRow,
    spotifyCollections,
    spotifyPlaylistRow,
    spotifyTrackRow,
    streamingErrorKey,
    streamingPageSize,
    type SpotifyCollection,
    type StreamingRow,
    type StreamingRowTexts,
} from '@/streaming/presentation'

/**
 * Spotify on its page: the remote control of the account with the choice of the device, and the
 * playlists, liked songs and saved albums of the account, which play at Spotify.
 */
const { t } = useI18n()
const format = useFormat()
const streaming = useStreamingStore()

const service = computed(() => t('streaming.services.spotify'))
const state = computed(() => streaming.spotifyState)
const collection = ref<SpotifyCollection>('playlists')
/** The playlist or album whose songs the list shows; null for the collection itself. */
const opened = shallowRef<StreamingRow | null>(null)
const rows = shallowRef<StreamingRow[]>([])
const total = ref(0)
const loading = ref(false)
const listError = ref<string | null>(null)
let generation = 0

const texts: StreamingRowTexts = {
    songs: (count) =>
        t(count === 1 ? 'streaming.list.songsOne' : 'streaming.list.songsOther', {
            count: format.number(count),
        }),
    owner: (name) => t('streaming.list.owner', { name }),
}

const collectionOptions = computed<SegmentOption[]>(() =>
    spotifyCollections.map((value) => ({ value, label: t(`streaming.collections.${value}`) })),
)

const deviceOptions = computed(() =>
    streaming.spotifyDevices
        .filter((device) => device.id)
        .map((device) => ({
            value: device.id ?? '',
            label: device.name ?? '',
            disabled: device.isRestricted === true,
        })),
)
const device = computed({
    get: () => streaming.spotifyDevice ?? '',
    set: (value: string) => void streaming.chooseSpotifyDevice(value),
})
const current = computed(() => streaming.spotifyPlayer?.track?.uri ?? null)
const listLabel = computed(() =>
    opened.value ? opened.value.title : t(`streaming.collections.${collection.value}`),
)

async function loadPage(): Promise<void> {
    const offset = rows.value.length
    const page = { offset, limit: streamingPageSize }
    const run = generation
    loading.value = true
    listError.value = null
    try {
        let next: (StreamingRow | null)[] = []
        let count = 0
        if (opened.value) {
            const result =
                opened.value.kind === 'album'
                    ? await listSpotifyAlbumTracks(opened.value.id, page)
                    : await listSpotifyPlaylistTracks(opened.value.id, page)
            next = (result?.items ?? []).map(spotifyTrackRow)
            count = result?.total ?? 0
        } else if (collection.value === 'playlists') {
            const result = await listSpotifyPlaylists(page)
            next = (result?.items ?? []).map((item) => spotifyPlaylistRow(item, texts))
            count = result?.total ?? 0
        } else if (collection.value === 'albums') {
            const result = await listSpotifySavedAlbums(page)
            next = (result?.items ?? []).map((item) => spotifyAlbumRow(item, texts))
            count = result?.total ?? 0
        } else {
            const result = await listSpotifySavedTracks(page)
            next = (result?.items ?? []).map(spotifyTrackRow)
            count = result?.total ?? 0
        }

        if (run !== generation) {
            return
        }

        rows.value = [...rows.value, ...next.filter((row): row is StreamingRow => row !== null)]
        // A page with fewer rows than the service counts (e.g. removed songs) still moves on.
        total.value = next.length === 0 ? rows.value.length : Math.max(count, rows.value.length)
    } catch (error) {
        if (run === generation) {
            listError.value = streamingErrorKey(error)
        }
    } finally {
        if (run === generation) {
            loading.value = false
        }
    }
}

function reload(): void {
    generation++
    rows.value = []
    total.value = 0
    loading.value = false
    if (state.value === 'connected') {
        void loadPage()
    }
}

function open(row: StreamingRow): void {
    opened.value = row
    reload()
}

function back(): void {
    opened.value = null
    reload()
}

function play(row: StreamingRow, index: number): void {
    if (opened.value) {
        void streaming.playSpotify({ contextUri: opened.value.uri, offsetUri: row.uri })
    } else if (row.kind === 'track') {
        // The liked songs have no address of their own: they play from this song on.
        const uris = rows.value
            .slice(index)
            .filter((entry) => entry.playable)
            .slice(0, 100)
            .map((entry) => entry.uri)
        void streaming.playSpotify({ trackUris: uris })
    } else {
        void streaming.playSpotify({ contextUri: row.uri })
    }
}

watch(collection, () => {
    opened.value = null
    reload()
})
watch(state, () => reload())

let release: (() => void) | undefined
onMounted(() => {
    release = streaming.watchSpotify()
    reload()
})
onBeforeUnmount(() => release?.())
</script>

<template>
    <div data-part="streaming-panel" data-item="spotify" :data-state="state">
        <div v-if="state !== 'connected'" data-part="empty-state" :data-state="state">
            <p data-part="empty-state-title">
                {{
                    state === 'authorization-failed'
                        ? t('streaming.spotify.reconnectTitle')
                        : t('streaming.spotify.connectTitle')
                }}
            </p>
            <p data-part="empty-state-text">{{ t('streaming.spotify.connectText') }}</p>
            <p data-part="empty-state-text">
                <BaseLink
                    :to="{ name: 'settings', hash: '#streaming' }"
                    data-item="streaming-settings"
                    >{{ t('streaming.openSettings') }}</BaseLink
                >
            </p>
        </div>
        <template v-else>
            <BaseAlert
                v-if="streaming.spotifyError"
                tone="error"
                :message="t(streaming.spotifyError)"
            />
            <StreamingRemote
                :now="streaming.spotifyNow"
                :service="service"
                :disabled="streaming.spotifyBusy"
                @play="
                    streaming.commandSpotify({ type: 'Play', deviceId: streaming.spotifyDevice })
                "
                @pause="streaming.commandSpotify({ type: 'Pause' })"
                @previous="streaming.commandSpotify({ type: 'Previous' })"
                @next="streaming.commandSpotify({ type: 'Next' })"
                @seek="
                    streaming.commandSpotify({
                        type: 'Seek',
                        positionMilliseconds: Math.round($event * 1000),
                    })
                "
                @volume="
                    streaming.commandSpotify({
                        type: 'Volume',
                        volumePercent: Math.round($event * 100),
                    })
                "
            >
                <BaseSelect
                    v-if="deviceOptions.length > 0"
                    v-model="device"
                    data-field="streaming-device"
                    :label="t('streaming.spotify.device')"
                    :options="deviceOptions"
                    :disabled="streaming.spotifyBusy"
                />
                <p v-else data-part="form-note" data-field="no-device">
                    {{ t('streaming.spotify.noDevice') }}
                </p>
            </StreamingRemote>
            <section data-part="section" data-item="streaming-library" :aria-label="listLabel">
                <BaseSegmentedControl
                    v-model="collection"
                    item="streaming-collection"
                    :label="t('streaming.collections.label')"
                    :options="collectionOptions"
                />
                <div v-if="opened" data-part="streaming-detail">
                    <BaseButton
                        data-item="back"
                        variant="icon"
                        icon="back"
                        :label="t('streaming.list.back')"
                        @click="back"
                    />
                    <h2 data-part="section-title">{{ opened.title }}</h2>
                    <BaseButton
                        data-item="play-all"
                        variant="primary"
                        icon="play-now"
                        :label="t('streaming.list.playAll')"
                        @click="streaming.playSpotify({ contextUri: opened.uri })"
                    />
                </div>
                <BaseAlert v-if="listError" tone="error" :message="t(listError)" />
                <StreamingList
                    :rows="rows"
                    :label="listLabel"
                    :loading="loading"
                    :more="rows.length < total"
                    :current="current"
                    :disabled="streaming.spotifyBusy"
                    @play="play"
                    @open="open"
                    @load="loadPage"
                />
            </section>
        </template>
    </div>
</template>
