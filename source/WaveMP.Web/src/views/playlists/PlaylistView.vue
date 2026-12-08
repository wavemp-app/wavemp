<script setup lang="ts">
import { computed, onActivated, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import {
    PlaylistCoverKindObject,
    ProblemCodeObject,
    type Playlist,
    type PlaylistEntry,
} from '@/api/generated/models'
import { fetchAllPages } from '@/api/paging'
import { problemCodeOf, statusOf } from '@/api/problems'
import { createRequestQueue } from '@/api/requestQueue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import DetailHeader from '@/components/library/DetailHeader.vue'
import MetaItem from '@/components/library/MetaItem.vue'
import PlaylistCover from '@/components/playlists/PlaylistCover.vue'
import PlaylistCoverDialog from '@/components/playlists/PlaylistCoverDialog.vue'
import PlaylistDeleteDialog from '@/components/playlists/PlaylistDeleteDialog.vue'
import PlaylistEditDialog from '@/components/playlists/PlaylistEditDialog.vue'
import PlaylistTrackList, {
    type PlaylistTrackRow,
} from '@/components/playlists/PlaylistTrackList.vue'
import { useDetailTitle } from '@/composables/useDetailTitle'
import { useFormat } from '@/composables/useFormat'
import { durationSeconds } from '@/library/presentation'
import {
    deletePlaylistCover,
    getPlaylist,
    listPlaylistEntries,
    movePlaylistEntry,
    removePlaylistEntry,
    uploadPlaylistCover,
} from '@/playlists/api'
import {
    coverFailureKey,
    coverProblemKey,
    coverUploadProblem,
    moveItem,
} from '@/playlists/presentation'
import { usePlayerStore } from '@/stores/player'
import { usePlaylistsStore } from '@/stores/playlists'

/**
 * A playlist of the current profile: its cover, details and entries. Entries are moved by drag and
 * drop (or with the context menu) and removed; the playlist is played, renamed, gets its own cover
 * or is deleted. Changes are shown at once and sent to the API one after the other; the page is busy
 * until the last one is done. If one fails, the page loads the playlist again.
 */
const props = defineProps<{
    id: string
}>()

const { t } = useI18n()
const format = useFormat()
const router = useRouter()
const player = usePlayerStore()
const playlists = usePlaylistsStore()

const playlist = ref<Playlist | null>(null)
const entries = ref<PlaylistEntry[]>([])
const status = ref<'loading' | 'ready' | 'notFound' | 'error'>('loading')
const error = ref<string | null>(null)
/** Changes of the playlist, one after the other: changes sent at the same time race on the server. */
const changes = createRequestQueue()
/** Number of changes that are queued or running; the page is busy until the last one is done. */
const pending = ref(0)
const busy = computed(() => pending.value > 0)
/** Number of changes that failed; a change queued before a failure is left out. */
let failures = 0
const renaming = ref(false)
const deleting = ref(false)
const deleteError = ref<string | null>(null)
const choosingCover = ref(false)
const coverError = ref<string | null>(null)
let generation = 0

// Every entry keeps its place, also a wanted song without file; play and shuffle skip those.
const rows = computed<PlaylistTrackRow[]>(() =>
    entries.value
        .filter((entry) => entry.id && (entry.track || entry.wantedTrack))
        .map((entry) => ({
            id: entry.id!,
            track: entry.track ?? undefined,
            wanted: entry.wantedTrack ?? undefined,
        })),
)
const tracks = computed(() => rows.value.flatMap((row) => (row.track ? [row.track] : [])))
const hasAudio = computed(() => tracks.value.some((track) => track.hasAudio))
const duration = computed(() => durationSeconds(playlist.value?.durationMilliseconds))
const hasOwnCover = computed(() => playlist.value?.cover?.kind === PlaylistCoverKindObject.Custom)

function setPlaylist(value: Playlist | undefined): void {
    if (value) {
        playlist.value = value
        playlists.apply(value)
    }
}

async function load(): Promise<void> {
    const current = ++generation
    status.value = 'loading'
    error.value = null
    try {
        const [loaded, loadedEntries] = await Promise.all([
            getPlaylist(props.id),
            fetchAllPages((offset, limit) => listPlaylistEntries(props.id, offset, limit)),
        ])
        if (current !== generation) {
            return
        }

        entries.value = loadedEntries
        status.value = loaded ? 'ready' : 'notFound'
        setPlaylist(loaded)
    } catch (failure) {
        if (current === generation) {
            playlist.value = null
            status.value = statusOf(failure) === 404 ? 'notFound' : 'error'
            if (status.value === 'notFound') {
                playlists.forget(props.id)
            }
        }
    }
}

/** Loads the details again, e.g. the number of entries and the cover after a change. */
async function refresh(): Promise<void> {
    try {
        setPlaylist(await getPlaylist(props.id))
    } catch {
        // The entries are up to date; the details follow with the next change.
    }
}

/** Runs the task after the tasks queued before it; the page stays busy until the last is done. */
async function queue(task: () => Promise<void>): Promise<void> {
    pending.value++
    try {
        await changes.run(task)
    } finally {
        pending.value--
    }
}

/**
 * Runs a change after the changes before it; on failure the page shows why and loads the playlist
 * again. A change queued before a failure was made on the entries as they were shown then, so it is
 * left out: the page shows the playlist as it was loaded again.
 */
function change(action: () => Promise<unknown>, failureKey: string): Promise<void> {
    const failuresBefore = failures
    return queue(async () => {
        if (failures !== failuresBefore) {
            return
        }

        error.value = null
        try {
            await action()
            await refresh()
        } catch (failure) {
            failures++
            const message =
                problemCodeOf(failure) === ProblemCodeObject.PlaylistNot_found
                    ? t('playlists.errors.notFound')
                    : t(failureKey)
            // Loading again clears the error of the page, so the reason is shown afterwards.
            await load()
            error.value = message
        }
    })
}

function move(from: number, to: number): void {
    const entry = entries.value[from]
    if (!entry?.id || from === to || to < 0 || to >= entries.value.length) {
        return
    }

    entries.value = moveItem(entries.value, from, to).map((item, position) => ({
        ...item,
        position,
    }))
    const entryId = entry.id
    void change(() => movePlaylistEntry(props.id, entryId, to), 'playlists.errors.moveFailed')
}

/** Removes the entries at the indexes, one after the other. */
function remove(indexes: readonly number[]): void {
    const removed = new Set(indexes)
    const entryIds = entries.value
        .filter((entry, position) => removed.has(position) && entry.id)
        .map((entry) => entry.id!)
    if (entryIds.length === 0) {
        return
    }

    entries.value = entries.value.filter((_, position) => !removed.has(position))
    void change(async () => {
        for (const entryId of entryIds) {
            await removePlaylistEntry(props.id, entryId)
        }
    }, 'playlists.errors.removeFailed')
}

function play(shuffle: boolean): void {
    player.playTracks(tracks.value, shuffle ? -1 : 0, {
        shuffle,
        source: { kind: 'playlist', id: props.id },
    })
}

function chooseCover(): void {
    coverError.value = null
    choosingCover.value = true
}

/** Uploads the picture chosen in the dialog; the dialog stays open with the reason if it fails. */
async function uploadCover(file: File): Promise<void> {
    const problem = coverUploadProblem(file)
    if (problem) {
        coverError.value = t(coverProblemKey(problem))
        return
    }

    await queue(async () => {
        coverError.value = null
        try {
            setPlaylist(await uploadPlaylistCover(props.id, await file.arrayBuffer(), file.type))
            choosingCover.value = false
        } catch (failure) {
            coverError.value = t(coverFailureKey(problemCodeOf(failure)))
        }
    })
}

function removeCover(): void {
    void change(() => deletePlaylistCover(props.id), 'playlists.errors.coverFailed')
}

function renamed(value: Playlist): void {
    setPlaylist(value)
}

async function confirmDelete(): Promise<void> {
    await queue(async () => {
        deleteError.value = null
        try {
            await playlists.remove(props.id)
            deleting.value = false
            void router.push({ name: 'playlists' })
        } catch (failure) {
            if (statusOf(failure) === 404) {
                playlists.forget(props.id)
                deleting.value = false
                void router.push({ name: 'playlists' })
            } else {
                deleteError.value = t('playlists.errors.deleteFailed')
            }
        }
    })
}

watch(() => props.id, load, { immediate: true })
useDetailTitle(() => (status.value === 'ready' ? playlist.value?.name : null))

// Back and forward return to the page as it was left; a playlist deleted in the meantime is gone.
onActivated(() => {
    if (
        status.value === 'ready' &&
        playlists.status === 'ready' &&
        playlists.find(props.id) === undefined
    ) {
        void load()
    }
})
</script>

<template>
    <div
        data-part="view"
        data-view="playlist"
        :aria-busy="status === 'loading' || busy ? 'true' : undefined"
    >
        <div v-if="status === 'notFound'" data-part="empty-state">
            <p data-part="empty-state-text">{{ t('playlists.errors.notFound') }}</p>
            <BaseLink :to="{ name: 'playlists' }">{{ t('playlists.toPlaylists') }}</BaseLink>
        </div>
        <div v-else-if="status === 'error'" data-part="empty-state">
            <p data-part="empty-state-title">{{ t('playlists.errors.loadFailed') }}</p>
            <BaseButton :label="t('library.retry')" @click="load" />
        </div>
        <template v-else-if="playlist">
            <DetailHeader :title="playlist.name ?? ''" :back="{ name: 'playlists' }">
                <template #media>
                    <PlaylistCover :id="playlist.id" :cover="playlist.cover" />
                </template>
                <MetaItem field="tracks" :label="t('list.songs')">
                    {{ format.number(playlist.trackCount ?? 0) }}
                </MetaItem>
                <MetaItem
                    v-if="(playlist.wantedCount ?? 0) > 0"
                    field="wanted"
                    :label="t('playlists.wanted.count')"
                >
                    {{ format.number(playlist.wantedCount ?? 0) }}
                </MetaItem>
                <MetaItem v-if="duration !== null" field="duration" :label="t('list.duration')">
                    {{ format.duration(duration) }}
                </MetaItem>
                <template #actions>
                    <BaseButton
                        v-if="hasAudio"
                        data-item="play"
                        variant="primary"
                        icon="play-now"
                        :label="t('library.play')"
                        @click="play(false)"
                    />
                    <BaseButton
                        v-if="hasAudio"
                        data-item="shuffle"
                        icon="shuffle-play"
                        :label="t('library.shufflePlay')"
                        @click="play(true)"
                    />
                    <BaseButton
                        data-item="rename"
                        icon="edit"
                        :label="t('playlists.rename')"
                        :disabled="busy"
                        @click="renaming = true"
                    />
                    <BaseButton
                        data-item="cover"
                        icon="change-cover"
                        :label="t('playlists.changeCover')"
                        :disabled="busy"
                        @click="chooseCover"
                    />
                    <BaseButton
                        v-if="hasOwnCover"
                        data-item="remove-cover"
                        icon="delete"
                        :label="t('playlists.removeCover')"
                        :disabled="busy"
                        @click="removeCover"
                    />
                    <BaseButton
                        data-item="delete"
                        icon="delete"
                        :label="t('playlists.delete')"
                        :disabled="busy"
                        @click="deleting = true"
                    />
                </template>
            </DetailHeader>
            <BaseAlert v-if="error" tone="error" :message="error" />
            <div v-if="rows.length === 0" data-part="empty-state">
                <p data-part="empty-state-title">{{ t('playlists.noEntriesTitle') }}</p>
                <p data-part="empty-state-text">{{ t('playlists.noEntriesText') }}</p>
            </div>
            <PlaylistTrackList
                v-else
                :rows="rows"
                :label="playlist.name ?? ''"
                sortable
                :source="{ kind: 'playlist', id: props.id }"
                :state="busy ? 'busy' : undefined"
                @move="move"
                @remove="remove"
            />
            <PlaylistEditDialog v-model:open="renaming" :playlist="playlist" @saved="renamed" />
            <PlaylistCoverDialog
                v-model:open="choosingCover"
                :playlist-id="props.id"
                :busy="busy"
                :error="coverError"
                @choose="uploadCover"
            />
            <PlaylistDeleteDialog
                v-model:open="deleting"
                :playlist="playlist"
                :busy="busy"
                :error="deleteError"
                @confirm="confirmDelete"
            />
        </template>
    </div>
</template>
