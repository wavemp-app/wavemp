<script setup lang="ts">
import { computed, reactive } from 'vue'
import { useI18n } from 'vue-i18n'
import type { PreviewedPlaylist, PreviewedSong } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import { useFormat } from '@/composables/useFormat'
import { durationSeconds } from '@/library/presentation'
import {
    artistsText,
    importCountsOf,
    nameProblemOf,
    previewSongLimit,
    songStateOf,
    updatesPlaylist,
    type ImportChoice,
    type ImportCounts,
} from '@/playlists/imports'
import { playlistNameMaxLength } from '@/playlists/presentation'

/**
 * The playlists of a file or service as the server read them: per playlist whether it is imported
 * (a music library holds many, so the profile picks), its name, whether the import updates the
 * playlist of an earlier import, how many songs the library has and how many become wanted songs,
 * and on request its songs with what happens to each. A single playlist
 * lists its songs at once; long lists show their first songs until "Show all songs".
 */
const props = withDefaults(
    defineProps<{
        playlists: readonly PreviewedPlaylist[]
        disabled?: boolean
        /** Shows why a name cannot be used (after a try to import). */
        showNameErrors?: boolean
    }>(),
    { disabled: false, showNameErrors: false },
)

const choices = defineModel<ImportChoice[]>('choices', { required: true })

const { t } = useI18n()
const format = useFormat()

/** Playlists whose songs are listed, and those that show all their songs. */
const openLists = reactive(new Set<number>(props.playlists.length === 1 ? [0] : []))
const fullLists = reactive(new Set<number>())

const several = computed(() => props.playlists.length > 1)
const counts = computed<ImportCounts[]>(() => props.playlists.map(importCountsOf))
const allChosen = computed({
    get: () => choices.value.length > 0 && choices.value.every((choice) => choice.include),
    set: (value: boolean) => {
        for (const choice of choices.value) {
            choice.include = value
        }
    },
})

function countsOf(index: number): ImportCounts {
    return counts.value[index] ?? { songs: 0, inLibrary: 0, wanted: 0, possibleMatches: 0 }
}

function nameError(choice: ImportChoice): string | undefined {
    if (!props.showNameErrors) {
        return undefined
    }

    switch (nameProblemOf(choice)) {
        case 'required':
            return t('playlists.errors.nameRequired')
        case 'tooLong':
            return t('validation.maxLength', { max: playlistNameMaxLength })
        default:
            return undefined
    }
}

function toggleList(index: number): void {
    if (openLists.has(index)) {
        openLists.delete(index)
    } else {
        openLists.add(index)
    }
}

function shownSongs(playlist: PreviewedPlaylist, index: number): PreviewedSong[] {
    const songs = playlist.songs ?? []
    return fullLists.has(index) ? songs : songs.slice(0, previewSongLimit)
}

function songState(song: PreviewedSong): string {
    return songStateOf(song) === 'wanted' && (song.possibleMatchCount ?? 0) > 0
        ? 'wanted possible-match'
        : songStateOf(song)
}

function songStateLabel(song: PreviewedSong): string {
    if (songStateOf(song) === 'in-library') {
        return t('playlistImport.songStates.inLibrary')
    }

    return (song.possibleMatchCount ?? 0) > 0
        ? t('playlistImport.songStates.possibleMatch')
        : t('playlistImport.songStates.wanted')
}

function songDuration(song: PreviewedSong): string {
    const seconds = durationSeconds(song.durationMilliseconds)
    return seconds === null ? '' : format.duration(seconds)
}
</script>

<template>
    <BaseCheckbox
        v-if="several"
        v-model="allChosen"
        data-field="import-all"
        :label="t('playlistImport.all')"
        :disabled="disabled"
    />
    <ul data-part="import-playlist-list" :aria-label="t('playlistImport.listLabel')">
        <li
            v-for="(playlist, index) in playlists"
            :key="index"
            data-part="import-playlist"
            :data-state="choices[index]?.include ? 'included' : 'excluded'"
            :data-update="updatesPlaylist(playlist) ? 'true' : undefined"
        >
            <template v-if="choices[index]">
                <BaseCheckbox
                    v-if="several"
                    v-model="choices[index].include"
                    data-field="import-playlist"
                    :label="t('playlistImport.include', { name: playlist.name ?? '' })"
                    :disabled="disabled"
                />
                <BaseTextField
                    v-model="choices[index].name"
                    data-field="import-playlist-name"
                    :label="t('playlistImport.name')"
                    :maxlength="playlistNameMaxLength"
                    :disabled="disabled || !choices[index].include"
                    :error="nameError(choices[index])"
                />
            </template>
            <p v-if="updatesPlaylist(playlist)" data-part="form-note" data-item="updates-playlist">
                {{ t('playlistImport.updatesPlaylist') }}
            </p>
            <div data-part="import-counts">
                <span data-part="badge" data-state="in-library">
                    <BaseIcon name="review-done" />
                    <span data-part="label">{{
                        t('playlistImport.counts.inLibrary', {
                            count: format.number(countsOf(index).inLibrary),
                        })
                    }}</span>
                </span>
                <span v-if="countsOf(index).wanted > 0" data-part="badge" data-state="wanted">
                    <BaseIcon name="wanted-song" />
                    <span data-part="label">{{
                        t('playlistImport.counts.wanted', {
                            count: format.number(countsOf(index).wanted),
                        })
                    }}</span>
                </span>
                <span
                    v-if="countsOf(index).possibleMatches > 0"
                    data-part="badge"
                    data-state="possible-match"
                >
                    <BaseIcon name="possible-match" />
                    <span data-part="label">{{
                        t('playlistImport.counts.possibleMatches', {
                            count: format.number(countsOf(index).possibleMatches),
                        })
                    }}</span>
                </span>
            </div>
            <BaseButton
                data-item="toggle-import-songs"
                :label="
                    openLists.has(index)
                        ? t('playlistImport.hideSongs')
                        : t('playlistImport.showSongs', {
                              count: format.number(countsOf(index).songs),
                          })
                "
                :aria-expanded="openLists.has(index) ? 'true' : 'false'"
                @click="toggleList(index)"
            />
            <template v-if="openLists.has(index)">
                <ol
                    data-part="import-song-list"
                    :aria-label="t('playlistImport.songsOf', { name: playlist.name ?? '' })"
                >
                    <li
                        v-for="(song, songIndex) in shownSongs(playlist, index)"
                        :key="songIndex"
                        data-part="import-song"
                        :data-state="songState(song)"
                    >
                        <BaseIcon
                            :name="
                                songStateOf(song) === 'in-library' ? 'review-done' : 'wanted-song'
                            "
                        />
                        <span data-part="label" data-field="title">{{ song.title }}</span>
                        <span data-part="label" data-field="artist">
                            {{ artistsText(song) || t('library.unknownArtist') }}
                        </span>
                        <span data-part="label" data-field="duration">
                            {{ songDuration(song) }}
                        </span>
                        <span data-part="label" data-field="state">
                            {{ songStateLabel(song) }}
                        </span>
                    </li>
                </ol>
                <BaseButton
                    v-if="!fullLists.has(index) && countsOf(index).songs > previewSongLimit"
                    data-item="all-import-songs"
                    :label="
                        t('playlistImport.allSongs', {
                            count: format.number(countsOf(index).songs),
                        })
                    "
                    @click="fullLists.add(index)"
                />
            </template>
        </li>
    </ul>
</template>
