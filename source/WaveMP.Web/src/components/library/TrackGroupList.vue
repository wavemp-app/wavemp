<script setup lang="ts">
import { computed, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Track } from '@/api/generated/schema'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseList, { type ListGroup, type ListRowBase } from '@/components/base/BaseList.vue'
import { keepUnchangedGroups } from '@/components/base/listRendering'
import DislikeButton from '@/components/collection/DislikeButton.vue'
import FavoriteButton from '@/components/collection/FavoriteButton.vue'
import RatingStars from '@/components/collection/RatingStars.vue'
import ArtistNames from './ArtistNames.vue'
import LibraryCover from './LibraryCover.vue'
import MetaItem from './MetaItem.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import { useFormat } from '@/composables/useFormat'
import { artistsOf } from '@/library/artists'
import type { TrackGroup } from '@/library/grouping'
import { otherGroupLetter } from '@/library/listGroups'
import {
    artistLabelKey,
    durationSeconds,
    namesTrackArtist,
    trackListState,
    trackRowState,
} from '@/library/presentation'
import type { PlayerSource } from '@/player/resume'
import { useContextMenuStore } from '@/stores/contextMenu'
import { usePlayerStore } from '@/stores/player'
import { useTrackDeletionsStore } from '@/stores/trackDeletions'

/**
 * Tracks in groups: the groups of the server for the sort order of a song list (album, artist,
 * genre, year, letter or unknown; data-kind of list-group) or the discs of the album page, or a
 * plain list (one group without title from groupTracksAsList, state "ungrouped"). Albums and
 * artists show a cover and details; the other groups only their heading (state "no-group-info"
 * while no group of the list shows details).
 * Details link to the pages of album, artist, genre and year; the context menu of a row (right
 * click, long press, the button "More options" or the keyboard) applies to all selected tracks
 * (Ctrl and Shift with a click choose several). The columns rating and favorite
 * show the stars and the heart of the profile; a click changes them. A double click, Enter or a tap
 * on a touch screen plays the tracks of the list from the row on; the playing track is marked.
 * Songs the admin deleted in this tab are left out (and a group that had only such songs) until
 * the list loads again.
 */
interface TrackRow extends ListRowBase {
    readonly track: Track
    /** The artist differs from the album artist of the group (or the group has none to go by). */
    readonly otherArtist: boolean
}

/** A group of the list with the group of tracks it shows (cover and details). */
interface TrackListGroup extends ListGroup<TrackRow> {
    readonly details: TrackGroup
}

const props = withDefaults(
    defineProps<{
        groups: readonly TrackGroup[]
        /** Accessible name of the list. */
        label: string
        /** Shows cover and details of each group; off where the page shows them already. */
        showGroupInfo?: boolean
        /** data-state tokens of the list, e.g. "placeholder". */
        state?: string
        /** Where the tracks come from (the album of the page), saved with the queue. */
        source?: PlayerSource
        /** The headings open the overview of the groups (lists with at least two groups). */
        groupJump?: boolean
        /** Whether the overview of the groups is open. */
        groupJumpOpen?: boolean
    }>(),
    {
        showGroupInfo: true,
        state: undefined,
        source: undefined,
        groupJump: false,
        groupJumpOpen: false,
    },
)

const emit = defineEmits<{
    /** The heading of a group was chosen: open the overview of the groups. */
    'group-jump': [position: number | undefined, opener: HTMLElement]
}>()

/** Id of the selected track. */
const selected = defineModel<string | undefined>('selected', { default: undefined })

const { t } = useI18n()
const format = useFormat()
const contextMenu = useContextMenuStore()
/** Ids of the selected tracks. */
const selection = ref<readonly string[]>([])
const player = usePlayerStore()
const playingId = computed(() => player.state.trackId)
const deletions = useTrackDeletionsStore()

/** The groups without the songs deleted in this tab; a group left without songs goes as well. */
const shownGroups = computed<readonly TrackGroup[]>(() => {
    if (deletions.deleted.size === 0) {
        return props.groups
    }

    return props.groups.flatMap((group) => {
        const tracks = group.tracks.filter((track) => !deletions.isDeleted(track.id))
        if (tracks.length === group.tracks.length) {
            return [group]
        }

        return tracks.length > 0 ? [{ ...group, tracks }] : []
    })
})

const columns = computed(() => [
    { id: 'number', label: t('list.columns.number') },
    { id: 'title', label: t('list.columns.title') },
    { id: 'duration', label: t('list.columns.duration') },
    { id: 'artist', label: t('list.columns.artist') },
    { id: 'rating', label: t('list.columns.rating') },
    { id: 'favorite', label: t('list.columns.favorite') },
])

function unknownTitle(group: TrackGroup): string {
    switch (group.unknown) {
        case 'artist':
            return t('library.unknownArtist')
        case 'genre':
            return t('library.unknownGenre')
        case 'year':
            return t('library.unknownYear')
        default:
            return t('library.unknownAlbum')
    }
}

function groupTitle(group: TrackGroup): string | undefined {
    if (group.untitled) {
        return undefined
    }

    if (group.disc !== undefined) {
        return t('library.disc', { number: format.number(group.disc) })
    }

    switch (group.kind) {
        case 'artist':
            return group.artist?.name || t('library.unknownArtist')
        case 'genre':
            return group.genreName || t('library.unknownGenre')
        case 'year':
            return group.year === null ? t('library.unknownYear') : format.year(group.year)
        case 'letter':
            return group.letter ?? otherGroupLetter
        case 'unknown':
            return unknownTitle(group)
        default:
            return group.title ?? t('library.unknownAlbum')
    }
}

/**
 * Albums and artists (and the groups without kind, of other lists) show cover and details, as do
 * the songs without album or artist where the list is sorted by them.
 */
function hasInfo(group: TrackGroup): boolean {
    switch (group.kind) {
        case undefined:
        case 'album':
        case 'artist':
            return true
        case 'unknown':
            return group.unknown === 'album' || group.unknown === 'artist'
        default:
            return false
    }
}

/** Whether two groups show the same: then the list keeps the group drawn as it is. */
function sameGroup(before: TrackListGroup, after: TrackListGroup): boolean {
    const { tracks: beforeTracks, ...beforeDetails } = before.details
    const { tracks: afterTracks, ...afterDetails } = after.details
    return (
        before.title === after.title &&
        before.titleLabel === after.titleLabel &&
        before.kind === after.kind &&
        before.info === after.info &&
        before.position === after.position &&
        before.rows.length === after.rows.length &&
        before.rows.every((row, index) => {
            const other = after.rows[index]!
            return (
                row.track === other.track &&
                row.otherArtist === other.otherArtist &&
                row.state?.join(' ') === other.state?.join(' ')
            )
        }) &&
        beforeTracks.length === afterTracks.length &&
        JSON.stringify(beforeDetails) === JSON.stringify(afterDetails)
    )
}

/** The groups of the last computation, to keep those that did not change (see sameGroup). */
let previousGroups = new Map<string, TrackListGroup>()

const listGroups = computed<TrackListGroup[]>(() => {
    const groups = shownGroups.value.map((group): TrackListGroup => ({
        id: group.id,
        title: groupTitle(group),
        titleLabel:
            group.kind === 'letter' && group.letter === otherGroupLetter
                ? t('library.otherLetter')
                : undefined,
        kind: group.kind,
        info: props.showGroupInfo && !ungrouped.value && hasInfo(group),
        position: group.position,
        rows: group.tracks.map((track) => ({
            id: track.id ?? '',
            state: [
                ...trackRowState(track),
                ...(track.id && track.id === playingId.value ? ['playing'] : []),
            ],
            track,
            otherArtist: namesTrackArtist(track, group),
        })),
        details: group,
    }))
    const kept = keepUnchangedGroups(previousGroups, groups, sameGroup)
    previousGroups = kept.byId
    return kept.groups
})

function artistName(group: TrackGroup): string {
    const key = artistLabelKey(group.artist, group.isCompilation)
    return key ? t(key) : (group.artist?.name ?? '')
}

const allTracks = computed(() => shownGroups.value.flatMap((group) => group.tracks))
/** A plain list (the view "List"): its group has no heading, cover or details. */
const ungrouped = computed(
    () => props.groups.length > 0 && props.groups.every((group) => group.untitled),
)
/**
 * "has-video" keeps a column for the video badge before the titles of all rows; "ungrouped" tells
 * a plain list, whose rows take the whole width.
 */
const listState = computed(() => {
    const state = trackListState(allTracks.value, props.state)
    if (ungrouped.value) {
        return [state, 'ungrouped'].filter(Boolean).join(' ')
    }

    const withoutInfo =
        props.showGroupInfo && props.groups.length > 0 && !props.groups.some(hasInfo)
    return withoutInfo ? [state, 'no-group-info'].filter(Boolean).join(' ') : state
})

function openMenu(rowId: string, x: number, y: number): void {
    const chosen = new Set(selection.value.includes(rowId) ? selection.value : [rowId])
    const tracks = allTracks.value.filter((item) => item.id && chosen.has(item.id))
    const track = tracks.length === 1 ? tracks[0] : undefined
    if (tracks.length > 0) {
        contextMenu.open(
            {
                type: 'song',
                place: 'list',
                tracks,
                playFrom: track ? () => playFrom(track) : undefined,
            },
            x,
            y,
        )
    }
}

/** The button "More options" of a row: its menu, for the row alone. */
function openRowMenu(rowId: string, x: number, y: number): void {
    selected.value = rowId
    selection.value = [rowId]
    openMenu(rowId, x, y)
}

/** Plays the tracks of the list from the track on; video-only tracks are left out. */
function playFrom(track: Track): void {
    if (!track.hasAudio || props.state?.split(' ').includes('placeholder')) {
        return
    }

    player.playTracks(allTracks.value, allTracks.value.indexOf(track), { source: props.source })
}

function activate(rowId: string): void {
    const track = allTracks.value.find((item) => item.id === rowId)
    if (track) {
        playFrom(track)
    }
}

const list = useTemplateRef<{ revealPosition(position: number): void; drawing: boolean }>('list')

/** Rows of the list still wait for their frame. */
const drawing = computed(() => list.value?.drawing ?? false)

/** Draws the group that starts at the position at once, if the list has not drawn it yet. */
function revealPosition(position: number): void {
    list.value?.revealPosition(position)
}

defineExpose({ revealPosition, drawing })
</script>

<template>
    <BaseList
        ref="list"
        v-model:selected="selected"
        v-model:selection="selection"
        :columns="columns"
        :groups="listGroups"
        :label="label"
        :state="listState"
        :group-jump="groupJump && !ungrouped"
        :group-jump-open="groupJumpOpen"
        :group-jump-hint="t('list.groupJump')"
        row-menu
        activate-on-tap
        multi-select
        @row-menu="openMenu"
        @row-activate="activate"
        @group-jump="(position, opener) => emit('group-jump', position, opener)"
    >
        <template #group-info="{ group: { details, title } }">
            <LibraryCover
                v-if="details.cover"
                :kind="details.cover.kind"
                :id="details.cover.id"
                :available="details.cover.available"
            />
            <BaseCover v-else />
            <div data-part="list-group-meta" role="gridcell" :aria-colspan="columns.length">
                <MetaItem v-if="details.albumId" field="album" :label="t('list.album')">
                    <BaseLink :to="{ name: 'library-album', params: { id: details.albumId } }">
                        {{ title }}
                    </BaseLink>
                </MetaItem>
                <MetaItem field="artist" :label="t('list.artist')">
                    <ArtistNames :artists="details.artists" :fallback="artistName(details)" />
                </MetaItem>
                <MetaItem v-if="details.genre" field="genre" :label="t('list.genre')">
                    <BaseLink :to="{ name: 'library-genre', params: { genre: details.genre } }">
                        {{ details.genre }}
                    </BaseLink>
                </MetaItem>
                <MetaItem v-if="details.year" field="year" :label="t('list.year')">
                    <BaseLink
                        :to="{ name: 'library-year', params: { year: String(details.year) } }"
                    >
                        {{ format.year(details.year) }}
                    </BaseLink>
                </MetaItem>
            </div>
        </template>
        <template #cell="{ row, column }">
            <template v-if="column.id === 'number'">
                {{ row.track.trackNumber ? format.number(row.track.trackNumber) : '' }}
            </template>
            <template v-else-if="column.id === 'title'">
                <span
                    v-if="row.track.hasVideo"
                    data-part="badge"
                    :data-state="trackRowState(row.track).join(' ')"
                    :title="row.track.hasAudio ? t('list.hasVideo') : t('list.videoOnly')"
                >
                    <BaseIcon name="has-video" />
                    <span data-part="label">{{
                        row.track.hasAudio ? t('list.hasVideo') : t('list.videoOnly')
                    }}</span>
                </span>
                <span data-part="label">{{ row.track.title }}</span>
                <span
                    data-part="list-subtitle"
                    :data-state="row.otherArtist ? 'other-artist' : undefined"
                >
                    <span data-part="label">
                        <ArtistNames
                            :artists="artistsOf(row.track)"
                            :fallback="t('library.unknownArtist')"
                            part="artist-link"
                            in-row
                        />
                    </span>
                </span>
            </template>
            <template v-else-if="column.id === 'duration'">
                {{
                    durationSeconds(row.track.durationMilliseconds) === null
                        ? ''
                        : format.duration(durationSeconds(row.track.durationMilliseconds)!)
                }}
            </template>
            <template v-else-if="column.id === 'artist'">
                <ArtistNames
                    :artists="artistsOf(row.track)"
                    :fallback="t('library.unknownArtist')"
                    part="artist-link"
                    in-row
                />
            </template>
            <RatingStars
                v-else-if="column.id === 'rating'"
                :track-id="row.track.id ?? ''"
                :rating="row.track.rating"
                :focusable="false"
            />
            <template v-else-if="column.id === 'favorite'">
                <FavoriteButton
                    type="Track"
                    :id="row.track.id ?? ''"
                    :favorite="row.track.isFavorite"
                    :focusable="false"
                />
                <DislikeButton
                    :id="row.track.id ?? ''"
                    :disliked="row.track.isDisliked"
                    :focusable="false"
                />
                <ItemMenuButton
                    :focusable="false"
                    @open="(x: number, y: number) => openRowMenu(row.id, x, y)"
                />
            </template>
        </template>
    </BaseList>
</template>
