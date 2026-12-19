<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { type TrackReview } from '@/api/generated/schema'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import LibraryCover from '@/components/library/LibraryCover.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import ReviewTagHints from './ReviewTagHints.vue'
import { selectionMode, type SelectionMode } from '@/components/base/selection'
import { useFormat } from '@/composables/useFormat'
import { useSongMenu } from '@/composables/useSongMenu'
import { isReviewed } from '@/review/inbox'
import { useTrackDeletionsStore } from '@/stores/trackDeletions'

/**
 * Songs of the review inbox: a checkbox for the bulk action, the cover, the title (opens the song
 * in the editor of the inbox), artist and album, the folder and base name of the files, when the
 * song was added, which tags its file lacks and whether the analysis is unsure where the song lies
 * in its files (or its video does not match the audio file), and whether it may be a wanted song of
 * a playlist under other tags (a link to the comparison). Songs reviewed since the list was
 * loaded stay in the list, marked as reviewed, so the list keeps its position. A click on a song
 * outside its links and buttons chooses it: alone, with Ctrl or Cmd in addition, with Shift the
 * songs from the last one chosen; in the selection mode (phones) a tap adds or removes it, also on
 * its title. Every song has the context menu of a song (loaded when it opens); on a selected song
 * of several it is the menu of all selected songs, with the entry that edits them together.
 * Songs the admin deleted in this tab are left out until the list loads again.
 */
const props = defineProps<{
    items: readonly TrackReview[]
    /** Songs marked as reviewed in this tab. */
    reviewed: ReadonlySet<string>
    /** Songs selected for the bulk action. */
    selected: ReadonlySet<string>
    /** The selected songs in the order of the selection, for the menu of several songs. */
    selectionOrder?: readonly string[]
    /** Selection mode: a tap on a song adds or removes it instead of opening it. */
    selecting?: boolean
    /** Songs the editor of several songs wrote since the list was loaded. */
    edited?: ReadonlySet<string>
    /** Accessible name of the list. */
    label: string
    busy?: boolean
}>()

const emit = defineEmits<{
    select: [trackId: string, selected: boolean]
    /** A click on the song outside its links and buttons, with the mode of its modifier keys. */
    choose: [trackId: string, mode: SelectionMode]
    /** The menu of several selected songs chose to edit them together. */
    editSelection: []
}>()

const { t } = useI18n()
const format = useFormat()
const deletions = useTrackDeletionsStore()
const shown = computed(() => props.items.filter((item) => !deletions.isDeleted(item.trackId)))

function idOf(item: TrackReview): string {
    return item.trackId ?? ''
}

const { open: openMenu, trigger } = useSongMenu((item: TrackReview) => {
    if (!item.trackId) {
        return undefined
    }

    const order = props.selectionOrder ?? []
    return props.selected.has(item.trackId) && order.length > 1
        ? {
              trackIds: order,
              place: {
                  place: 'review',
                  reviewEntry: { editTogether: () => emit('editSelection') },
              },
          }
        : { trackId: item.trackId, place: { place: 'review' } }
})

/** Elements of a song that act on their own: a click on them does not choose the song. */
const ownActions = 'a, button, input, label'

/**
 * Runs before the links of the song, so in the selection mode a tap on the title chooses the song
 * instead of opening it. The click after a long press (which opened the menu) is swallowed.
 */
function onClickCapture(item: TrackReview, event: MouseEvent): void {
    trigger.onClickCapture(event)
    if (event.defaultPrevented || isReviewed(item, props.reviewed)) {
        return
    }

    const target = event.target instanceof Element ? event.target : null
    if (props.selecting) {
        // The selection mode takes every tap on the song, also on its title.
        if (!target?.closest('button, input, label')) {
            event.preventDefault()
            emit('choose', idOf(item), 'toggle')
        }
        return
    }

    if (!target?.closest(ownActions)) {
        emit('choose', idOf(item), selectionMode(event))
    }
}

/** Shift and Ctrl with a click choose songs; they must not select the text of the list. */
function onMousedown(event: MouseEvent): void {
    if (selectionMode(event) !== 'only') {
        event.preventDefault()
    }
}

function context(item: TrackReview): string {
    return [item.artist?.name, item.album?.title].filter((part) => !!part).join(' · ')
}

function location(item: TrackReview): string {
    return [item.directoryPath, item.baseName].filter((part) => !!part).join('/')
}

function stateOf(item: TrackReview): string {
    return [
        isReviewed(item, props.reviewed) ? 'reviewed' : 'unreviewed',
        ...(props.selected.has(idOf(item)) ? ['selected'] : []),
        ...(props.edited?.has(idOf(item)) ? ['edited'] : []),
        ...((item.missingTags?.length ?? 0) > 0 ? ['missing-tags'] : []),
        ...(item.songSegmentNotice ? ['song-segment'] : []),
        ...((item.possibleMatchCount ?? 0) > 0 ? ['possible-match'] : []),
    ].join(' ')
}

/** Badge state of an unsure or mismatching song analysis. */
function songSegmentState(item: TrackReview): string {
    return item.songSegmentNotice === 'Mismatch' ? 'song-segment-mismatch' : 'song-segment-unsure'
}

function songSegmentLabelKey(item: TrackReview): string {
    return item.songSegmentNotice === 'Mismatch'
        ? 'reviewInbox.songSegmentMismatch'
        : 'reviewInbox.songSegmentLowConfidence'
}

function onChange(item: TrackReview, event: Event): void {
    emit('select', idOf(item), (event.target as HTMLInputElement).checked)
}
</script>

<template>
    <ul
        data-part="review-list"
        :aria-label="label"
        :aria-busy="busy ? 'true' : undefined"
        :data-state="selecting ? 'selecting' : undefined"
    >
        <li
            v-for="item in shown"
            :key="idOf(item)"
            data-part="review-item"
            :data-state="stateOf(item)"
            @contextmenu="trigger.onContextmenu($event, item)"
            @keydown="trigger.onKeydown($event, item)"
            @pointerdown="trigger.onPointerdown($event, item)"
            @pointermove="trigger.onPointermove"
            @pointerup="trigger.cancel"
            @pointercancel="trigger.cancel"
            @pointerleave="trigger.cancel"
            @click.capture="onClickCapture(item, $event)"
            @mousedown="onMousedown"
        >
            <!-- The label around the box is the area a finger taps (touch target on phones). -->
            <label
                data-part="review-select"
                :data-state="isReviewed(item, reviewed) ? 'disabled' : undefined"
            >
                <input
                    type="checkbox"
                    data-part="checkbox"
                    :checked="selected.has(idOf(item))"
                    :disabled="isReviewed(item, reviewed)"
                    :aria-label="t('reviewInbox.select', { title: item.title ?? '' })"
                    @change="onChange(item, $event)"
                />
            </label>
            <LibraryCover kind="track" :id="item.trackId" :available="!!item.hasCover" />
            <div data-part="review-info">
                <BaseLink
                    part="review-title"
                    :to="{ name: 'admin-review-track', params: { id: idOf(item) } }"
                >
                    {{ item.title }}
                </BaseLink>
                <span v-if="context(item)" data-part="label" data-field="context">
                    {{ context(item) }}
                </span>
                <span data-part="file-path">{{ location(item) }}</span>
                <span data-part="review-meta">
                    <span v-if="isReviewed(item, reviewed)" data-part="badge" data-state="reviewed">
                        <BaseIcon name="review-done" />
                        <span data-part="label">{{ t('reviewInbox.reviewed') }}</span>
                    </span>
                    <span v-if="edited?.has(idOf(item))" data-part="badge" data-state="edited">
                        <BaseIcon name="edit" />
                        <span data-part="label">{{ t('reviewInbox.edited') }}</span>
                    </span>
                    <span v-if="item.firstSeenAt" data-part="label" data-field="first-seen-at">
                        {{ t('reviewInbox.added', { date: format.date(item.firstSeenAt) }) }}
                    </span>
                    <ReviewTagHints :tags="item.missingTags" />
                    <span
                        v-if="item.songSegmentNotice"
                        data-part="badge"
                        :data-state="songSegmentState(item)"
                    >
                        <BaseIcon name="song-segment-notice" />
                        <span data-part="label">{{ t(songSegmentLabelKey(item)) }}</span>
                    </span>
                    <BaseLink
                        v-if="(item.possibleMatchCount ?? 0) > 0"
                        part="badge"
                        data-state="possible-match"
                        :to="{ name: 'admin-wanted', query: { trackId: idOf(item) } }"
                    >
                        <BaseIcon name="possible-match" />
                        <span data-part="label">{{ t('reviewInbox.possibleMatch') }}</span>
                    </BaseLink>
                </span>
            </div>
            <ItemMenuButton @open="(x: number, y: number) => openMenu(item, x, y)" />
        </li>
    </ul>
</template>
