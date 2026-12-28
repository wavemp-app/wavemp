<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { WantedTrack, WantedTrackPossibleMatch } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import { useContextMenuTrigger } from '@/composables/useContextMenuTrigger'
import { useFormat } from '@/composables/useFormat'
import { useSongMenu } from '@/composables/useSongMenu'
import { durationSeconds } from '@/library/presentation'
import { useContextMenuStore } from '@/stores/contextMenu'
import { comparisonOf, wantedStateOf, type ComparisonRow } from '@/wanted/presentation'

/**
 * Wanted songs: songs of playlists the library has no file of. Each shows title, artist and album
 * as the playlists name it, since when it is wanted, which profiles want it in which playlists,
 * and the button "Will not be added" (or "Wanted again"). A possible match of the library stands
 * beside the wanted song field by field; the admin confirms it (the playlists then hold the song
 * of the library), dismisses it or corrects the tags of the song in the metadata editor, after
 * which the song is compared again. The song of the library of a possible match has the context
 * menu of a song (loaded when it opens); the wanted song itself has no file yet, its menu searches
 * it on music and video services ("Search on ...").
 */
const props = defineProps<{
    items: readonly WantedTrack[]
    /** Accessible name of the list. */
    label: string
    /** Ids of the songs a change of which runs. */
    pending: ReadonlySet<string>
    busy?: boolean
}>()

const emit = defineEmits<{
    decline: [id: string, declined: boolean]
    confirm: [id: string, trackId: string]
    dismiss: [id: string, trackId: string]
}>()

const { t } = useI18n()
const format = useFormat()

const { open: openMenu, trigger } = useSongMenu((match: WantedTrackPossibleMatch) =>
    match.track?.id ? { trackId: match.track.id, place: { place: 'wanted' } } : undefined,
)

const contextMenu = useContextMenuStore()

function openWantedMenu(item: WantedTrack, x: number, y: number): void {
    contextMenu.open({ type: 'wanted-track', wantedTrack: item }, x, y)
}

const wantedTrigger = useContextMenuTrigger(openWantedMenu)

/** Events within a possible match belong to the menu of its song of the library. */
function inMatch(event: Event): boolean {
    return (event.target as Element | null)?.closest?.('[data-part="wanted-match"]') != null
}

function onWantedContextmenu(event: MouseEvent, item: WantedTrack): void {
    if (!inMatch(event) && !event.defaultPrevented) {
        wantedTrigger.onContextmenu(event, item)
    }
}

function onWantedKeydown(event: KeyboardEvent, item: WantedTrack): void {
    if (!inMatch(event)) {
        wantedTrigger.onKeydown(event, item)
    }
}

function onWantedPointerdown(event: PointerEvent, item: WantedTrack): void {
    if (!inMatch(event)) {
        wantedTrigger.onPointerdown(event, item)
    }
}

function idOf(item: WantedTrack): string {
    return item.id ?? ''
}

function stateOf(item: WantedTrack): string {
    return [...wantedStateOf(item), ...(props.pending.has(idOf(item)) ? ['busy'] : [])].join(' ')
}

function context(item: WantedTrack): string {
    return [item.artist || t('library.unknownArtist'), item.album].filter(Boolean).join(' · ')
}

function duration(milliseconds: number | null | undefined): string {
    const seconds = durationSeconds(milliseconds)
    return seconds === null ? '' : format.duration(seconds)
}

function rowsOf(item: WantedTrack, match: WantedTrackPossibleMatch): ComparisonRow[] {
    return match.track ? comparisonOf(item, match, duration) : []
}

const fieldLabels: Readonly<Record<ComparisonRow['field'], string>> = {
    title: 'list.columns.title',
    artist: 'list.columns.artist',
    album: 'list.columns.album',
    duration: 'list.columns.duration',
}

function rowStateLabel(row: ComparisonRow): string {
    return t(`wantedTracks.compare.${row.state}`)
}
</script>

<template>
    <ul data-part="wanted-list" :aria-label="label" :aria-busy="busy ? 'true' : undefined">
        <li
            v-for="item in items"
            :key="idOf(item)"
            data-part="wanted-item"
            :data-state="stateOf(item)"
            @contextmenu="onWantedContextmenu($event, item)"
            @keydown="onWantedKeydown($event, item)"
            @pointerdown="onWantedPointerdown($event, item)"
            @pointermove="wantedTrigger.onPointermove"
            @pointerup="wantedTrigger.cancel"
            @pointercancel="wantedTrigger.cancel"
            @pointerleave="wantedTrigger.cancel"
            @click.capture="wantedTrigger.onClickCapture"
        >
            <div data-part="wanted-info">
                <span data-part="wanted-title">{{ item.title }}</span>
                <span data-part="label" data-field="context">{{ context(item) }}</span>
                <span data-part="wanted-meta">
                    <span v-if="item.declinedAt" data-part="badge" data-state="declined">
                        <BaseIcon name="wanted-declined" />
                        <span data-part="label">{{ t('wantedTracks.declined') }}</span>
                    </span>
                    <span
                        v-if="(item.possibleMatches?.length ?? 0) > 0"
                        data-part="badge"
                        data-state="possible-match"
                    >
                        <BaseIcon name="possible-match" />
                        <span data-part="label">{{
                            t('wantedTracks.possibleMatchCount', {
                                count: format.number(item.possibleMatches?.length ?? 0),
                            })
                        }}</span>
                    </span>
                    <span v-if="item.durationMilliseconds" data-part="label" data-field="duration">
                        {{ duration(item.durationMilliseconds) }}
                    </span>
                    <span v-if="item.createdAt" data-part="label" data-field="created-at">
                        {{ t('wantedTracks.since', { date: format.date(item.createdAt) }) }}
                    </span>
                </span>
            </div>
            <ul data-part="wanted-wishes" :aria-label="t('wantedTracks.wishesLabel')">
                <li
                    v-for="group in item.profiles"
                    :key="group.userId ?? ''"
                    data-part="wanted-wish"
                >
                    <span data-part="label" data-field="profile">{{
                        t('wantedTracks.wishProfile', { name: group.userName })
                    }}</span>
                    <span data-part="label" data-field="playlists">
                        {{ (group.playlists ?? []).map((playlist) => playlist.name).join(', ') }}
                    </span>
                </li>
            </ul>
            <div data-part="wanted-actions">
                <BaseButton
                    v-if="item.declinedAt"
                    data-item="restore-wanted"
                    icon="restore-wanted"
                    :label="t('wantedTracks.restore')"
                    :disabled="pending.has(idOf(item))"
                    @click="emit('decline', idOf(item), false)"
                />
                <BaseButton
                    v-else
                    data-item="decline-wanted"
                    icon="decline-wanted"
                    :label="t('wantedTracks.decline')"
                    :disabled="pending.has(idOf(item))"
                    @click="emit('decline', idOf(item), true)"
                />
                <ItemMenuButton @open="(x: number, y: number) => openWantedMenu(item, x, y)" />
            </div>
            <ul
                v-if="(item.possibleMatches?.length ?? 0) > 0"
                data-part="wanted-matches"
                :aria-label="t('wantedTracks.matchesLabel', { title: item.title ?? '' })"
            >
                <li
                    v-for="match in item.possibleMatches"
                    :key="match.track?.id ?? ''"
                    data-part="wanted-match"
                    @contextmenu="trigger.onContextmenu($event, match)"
                    @keydown="trigger.onKeydown($event, match)"
                    @pointerdown="trigger.onPointerdown($event, match)"
                    @pointermove="trigger.onPointermove"
                    @pointerup="trigger.cancel"
                    @pointercancel="trigger.cancel"
                    @pointerleave="trigger.cancel"
                    @click.capture="trigger.onClickCapture"
                >
                    <table data-part="wanted-compare">
                        <caption data-part="wanted-compare-caption">
                            {{
                                t('wantedTracks.compare.caption', {
                                    score: format.number(match.score ?? 0),
                                })
                            }}
                        </caption>
                        <thead>
                            <tr>
                                <th scope="col" data-side="field">
                                    {{ t('wantedTracks.compare.field') }}
                                </th>
                                <th scope="col" data-side="wanted">
                                    {{ t('wantedTracks.compare.wanted') }}
                                </th>
                                <th scope="col" data-side="library">
                                    {{ t('wantedTracks.compare.library') }}
                                </th>
                            </tr>
                        </thead>
                        <tbody>
                            <tr
                                v-for="row in rowsOf(item, match)"
                                :key="row.field"
                                data-part="wanted-compare-row"
                                :data-field="row.field"
                                :data-state="row.state"
                            >
                                <th scope="row" data-side="field">
                                    <span data-part="label">{{ t(fieldLabels[row.field]) }}</span>
                                    <span data-part="label" data-field="comparison">
                                        {{ rowStateLabel(row) }}
                                    </span>
                                </th>
                                <td data-side="wanted">
                                    {{ row.wanted ?? t('wantedTracks.compare.none') }}
                                </td>
                                <td data-side="library">
                                    {{ row.library ?? t('wantedTracks.compare.none') }}
                                </td>
                            </tr>
                        </tbody>
                    </table>
                    <div data-part="wanted-match-actions">
                        <BaseButton
                            data-item="confirm-match"
                            variant="primary"
                            icon="confirm-match"
                            :label="t('wantedTracks.confirm')"
                            :disabled="pending.has(idOf(item)) || !match.track?.id"
                            @click="emit('confirm', idOf(item), match.track?.id ?? '')"
                        />
                        <BaseButton
                            data-item="dismiss-match"
                            icon="dismiss-match"
                            :label="t('wantedTracks.dismiss')"
                            :disabled="pending.has(idOf(item)) || !match.track?.id"
                            @click="emit('dismiss', idOf(item), match.track?.id ?? '')"
                        />
                        <BaseLink
                            v-if="match.track?.id"
                            data-item="edit-metadata"
                            :to="{
                                name: 'library-track',
                                params: { id: match.track.id },
                                query: { edit: 'metadata' },
                            }"
                        >
                            <BaseIcon name="edit" />
                            <span data-part="label">{{ t('wantedTracks.editMetadata') }}</span>
                        </BaseLink>
                        <ItemMenuButton
                            v-if="match.track?.id"
                            @open="(x: number, y: number) => openMenu(match, x, y)"
                        />
                    </div>
                </li>
            </ul>
        </li>
    </ul>
</template>
