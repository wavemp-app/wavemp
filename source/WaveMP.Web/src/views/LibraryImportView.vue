<script setup lang="ts">
import { computed, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { LibraryImport, LibraryImportPlaylist } from '@/api/generated/schema'
import { problemCodeOf, statusOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import PlaylistImportSource from '@/components/playlists/PlaylistImportSource.vue'
import { useFormat } from '@/composables/useFormat'
import { importLibrary, previewLibraryImport, type LibraryImportParts } from '@/libraryImports/api'
import {
    availableParts,
    choosesAnything,
    failureKey,
    initialParts,
    libraryFileTypes,
    maxLibraryFileBytes,
    newPlaylistCount,
    playlistStatusPresentation,
    unlistedSongCount,
} from '@/libraryImports/presentation'

/**
 * Import of the library file of another player (settings-library-import): the Library.xml that
 * the Apple music app or iTunes export. The server reads the file, finds its songs in the library
 * and counts what it would take over: playlists, ratings, play counts and, for admins, the dates
 * added. The profile chooses the parts and starts the import; the server reads the file again and
 * reports what it took over. Files are never changed; nothing is stored before "Import".
 */
const { t } = useI18n()
const format = useFormat()
const songsTitleId = useId()
const partsTitleId = useId()
const playlistsTitleId = useId()
const unmatchedTitleId = useId()

/** choose (no file yet), reading, preview, importing, done (the import is stored). */
type ImportState = 'choose' | 'reading' | 'preview' | 'importing' | 'done'

const state = ref<ImportState>('choose')
const fileName = ref('')
const content = ref<ArrayBuffer | null>(null)
const summary = ref<LibraryImport | null>(null)
const parts = ref<LibraryImportParts>({
    playlists: false,
    ratings: false,
    plays: false,
    datesAdded: false,
})
const failure = ref<string | null>(null)
let generation = 0

const busy = computed(() => state.value === 'reading' || state.value === 'importing')
const showsSummary = computed(() => summary.value !== null && state.value !== 'choose')
const available = computed(() =>
    summary.value
        ? availableParts(summary.value)
        : { playlists: false, ratings: false, plays: false, datesAdded: false },
)
const unlisted = computed(() => (summary.value ? unlistedSongCount(summary.value) : 0))

function reset(): void {
    generation++
    state.value = 'choose'
    fileName.value = ''
    content.value = null
    summary.value = null
    failure.value = null
}

/** Sends the file to the server, which reads it and compares its songs with the library. */
async function read(file: File): Promise<void> {
    failure.value = null
    if (file.size > maxLibraryFileBytes) {
        failure.value = t('libraryImport.errors.tooLarge')
        return
    }

    const current = ++generation
    state.value = 'reading'
    try {
        const bytes = await file.arrayBuffer()
        const result = await previewLibraryImport(bytes)
        if (current !== generation) {
            return
        }

        if (!result) {
            failure.value = t('libraryImport.errors.previewFailed')
            state.value = 'choose'
            return
        }

        content.value = bytes
        fileName.value = file.name
        summary.value = result
        parts.value = initialParts(result)
        state.value = 'preview'
    } catch (error) {
        if (current === generation) {
            failure.value =
                statusOf(error) === 413
                    ? t('libraryImport.errors.tooLarge')
                    : t(failureKey(problemCodeOf(error), false))
            state.value = 'choose'
        }
    }
}

async function confirm(): Promise<void> {
    if (state.value !== 'preview' || !content.value || !choosesAnything(parts.value)) {
        return
    }

    const current = ++generation
    state.value = 'importing'
    failure.value = null
    try {
        const result = await importLibrary(content.value, { ...parts.value })
        if (current !== generation) {
            return
        }

        if (!result) {
            failure.value = t('libraryImport.errors.importFailed')
            state.value = 'preview'
            return
        }

        summary.value = result
        state.value = 'done'
    } catch (error) {
        if (current === generation) {
            failure.value = t(failureKey(problemCodeOf(error), true))
            state.value = 'preview'
        }
    }
}

function playlistCounts(playlist: LibraryImportPlaylist): string {
    return t('libraryImport.playlistCounts', {
        songs: format.number(playlist.songCount),
        inLibrary: format.number(playlist.inLibraryCount),
        wanted: format.number(playlist.wantedCount),
    })
}

function songArtists(artists: readonly string[]): string {
    return artists.filter((artist) => artist.trim() !== '').join(', ')
}
</script>

<template>
    <div
        data-part="view"
        data-view="settings-library-import"
        :data-state="state"
        :aria-busy="busy ? 'true' : undefined"
    >
        <template v-if="state === 'choose' || state === 'reading'">
            <p data-part="form-note">{{ t('libraryImport.intro') }}</p>
            <p data-part="form-note" data-item="export-hint">{{ t('libraryImport.exportHint') }}</p>
            <PlaylistImportSource
                :reading="state === 'reading'"
                :accept="libraryFileTypes"
                :hint="t('libraryImport.dropHint')"
                item="library-file"
                @choose="read"
            />
            <BaseAlert v-if="failure" tone="error" :message="failure" />
        </template>
        <template v-else-if="showsSummary && summary">
            <BaseAlert
                v-if="state === 'done'"
                tone="success"
                :message="t('libraryImport.done')"
                data-item="library-import-done"
            />
            <BaseAlert v-if="failure" tone="error" :message="failure" />
            <p data-part="form-note" data-item="library-file">
                {{ t('libraryImport.fileName', { name: fileName }) }}
            </p>
            <section data-part="section" data-item="library-songs" :aria-labelledby="songsTitleId">
                <h2 :id="songsTitleId" data-part="section-title">
                    {{ t('libraryImport.songsTitle') }}
                </h2>
                <dl data-part="stat-list">
                    <div data-part="stat-item" data-item="songs">
                        <dt data-part="label">{{ t('libraryImport.counts.songs') }}</dt>
                        <dd data-part="stat-value">{{ format.number(summary.songCount) }}</dd>
                    </div>
                    <div data-part="stat-item" data-item="matched">
                        <dt data-part="label">{{ t('libraryImport.counts.matched') }}</dt>
                        <dd data-part="stat-value">{{ format.number(summary.matchedCount) }}</dd>
                    </div>
                    <div data-part="stat-item" data-item="unmatched">
                        <dt data-part="label">{{ t('libraryImport.counts.unmatched') }}</dt>
                        <dd data-part="stat-value">{{ format.number(summary.unmatchedCount) }}</dd>
                    </div>
                </dl>
            </section>
            <section
                data-part="section"
                data-item="library-import-parts"
                :aria-labelledby="partsTitleId"
            >
                <h2 :id="partsTitleId" data-part="section-title">
                    {{
                        state === 'done'
                            ? t('libraryImport.takenOverTitle')
                            : t('libraryImport.partsTitle')
                    }}
                </h2>
                <div v-if="state !== 'done'" data-part="library-import-parts">
                    <BaseCheckbox
                        v-model="parts.playlists"
                        data-field="import-playlists"
                        :label="
                            t('libraryImport.parts.playlists', {
                                count: format.number(newPlaylistCount(summary)),
                            })
                        "
                        :hint="t('libraryImport.parts.playlistsHint')"
                        :disabled="busy || !available.playlists"
                    />
                    <BaseCheckbox
                        v-model="parts.ratings"
                        data-field="import-ratings"
                        :label="
                            t('libraryImport.parts.ratings', {
                                count: format.number(summary.newRatingCount),
                            })
                        "
                        :hint="
                            t('libraryImport.parts.ratingsHint', {
                                count: format.number(summary.ratingCount),
                            })
                        "
                        :disabled="busy || !available.ratings"
                    />
                    <BaseCheckbox
                        v-model="parts.plays"
                        data-field="import-plays"
                        :label="
                            t('libraryImport.parts.plays', {
                                plays: format.number(summary.playCount),
                                songs: format.number(summary.playedSongCount),
                            })
                        "
                        :hint="t('libraryImport.parts.playsHint')"
                        :disabled="busy || !available.plays"
                    />
                    <BaseCheckbox
                        v-model="parts.datesAdded"
                        data-field="import-dates-added"
                        :label="
                            t('libraryImport.parts.datesAdded', {
                                count: format.number(summary.earlierDateAddedCount),
                            })
                        "
                        :hint="
                            summary.mayChangeDatesAdded
                                ? t('libraryImport.parts.datesAddedHint')
                                : t('libraryImport.parts.datesAddedAdminOnly')
                        "
                        :disabled="busy || !available.datesAdded"
                    />
                </div>
                <dl v-else data-part="stat-list">
                    <div data-part="stat-item" data-item="ratings">
                        <dt data-part="label">{{ t('libraryImport.results.ratings') }}</dt>
                        <dd data-part="stat-value">{{ format.number(summary.newRatingCount) }}</dd>
                    </div>
                    <div data-part="stat-item" data-item="plays">
                        <dt data-part="label">{{ t('libraryImport.results.plays') }}</dt>
                        <dd data-part="stat-value">{{ format.number(summary.playCount) }}</dd>
                    </div>
                    <div data-part="stat-item" data-item="dates-added">
                        <dt data-part="label">{{ t('libraryImport.results.datesAdded') }}</dt>
                        <dd data-part="stat-value">
                            {{ format.number(summary.earlierDateAddedCount) }}
                        </dd>
                    </div>
                </dl>
            </section>
            <section
                v-if="summary.playlists.length > 0"
                data-part="section"
                data-item="library-playlists"
                :aria-labelledby="playlistsTitleId"
            >
                <h2 :id="playlistsTitleId" data-part="section-title">
                    {{
                        t('libraryImport.playlistsTitle', {
                            count: format.number(summary.playlists.length),
                        })
                    }}
                </h2>
                <p data-part="form-note" data-item="wanted-hint">
                    {{ t('libraryImport.wantedHint') }}
                </p>
                <ul data-part="library-import-playlists" :aria-labelledby="playlistsTitleId">
                    <li
                        v-for="(playlist, index) in summary.playlists"
                        :key="index"
                        data-part="library-import-playlist"
                        :data-state="playlistStatusPresentation(playlist.status).token"
                    >
                        <BaseLink
                            v-if="playlist.playlistId"
                            data-field="playlist-name"
                            :to="{ name: 'playlist', params: { id: playlist.playlistId } }"
                        >
                            {{ playlist.name }}
                        </BaseLink>
                        <span v-else data-part="label" data-field="playlist-name">
                            {{ playlist.name }}
                        </span>
                        <span data-part="label" data-field="playlist-counts">
                            {{ playlistCounts(playlist) }}
                        </span>
                        <span
                            data-part="badge"
                            :data-state="playlistStatusPresentation(playlist.status).token"
                        >
                            <span data-part="label">{{
                                t(playlistStatusPresentation(playlist.status).labelKey)
                            }}</span>
                        </span>
                    </li>
                </ul>
            </section>
            <section
                v-if="summary.unmatchedCount > 0"
                data-part="section"
                data-item="library-unmatched"
                :aria-labelledby="unmatchedTitleId"
            >
                <h2 :id="unmatchedTitleId" data-part="section-title">
                    {{
                        t('libraryImport.unmatchedTitle', {
                            count: format.number(summary.unmatchedCount),
                        })
                    }}
                </h2>
                <p data-part="form-note">{{ t('libraryImport.unmatchedHint') }}</p>
                <ul data-part="library-import-songs" :aria-labelledby="unmatchedTitleId">
                    <li
                        v-for="(song, index) in summary.unmatchedSongs"
                        :key="index"
                        data-part="library-import-song"
                    >
                        <span data-part="label" data-field="title">{{ song.title }}</span>
                        <span
                            v-if="songArtists(song.artists).length > 0"
                            data-part="label"
                            data-field="artist"
                            >{{ songArtists(song.artists) }}</span
                        >
                        <span v-if="song.album" data-part="label" data-field="album">{{
                            song.album
                        }}</span>
                    </li>
                </ul>
                <p v-if="unlisted > 0" data-part="form-note" data-item="unlisted-songs">
                    {{ t('libraryImport.unlisted', { count: format.number(unlisted) }) }}
                </p>
            </section>
            <div data-part="view-actions">
                <template v-if="state === 'done'">
                    <BaseButton
                        data-item="other-library-file"
                        :label="t('libraryImport.otherFile')"
                        @click="reset"
                    />
                </template>
                <template v-else>
                    <BaseButton
                        data-item="other-library-file"
                        :label="t('libraryImport.otherFile')"
                        :disabled="busy"
                        @click="reset"
                    />
                    <BaseButton
                        data-item="import-library"
                        variant="primary"
                        :label="
                            state === 'importing'
                                ? t('libraryImport.importing')
                                : t('libraryImport.import')
                        "
                        :disabled="busy || !choosesAnything(parts)"
                        @click="confirm"
                    />
                </template>
            </div>
        </template>
    </div>
</template>
