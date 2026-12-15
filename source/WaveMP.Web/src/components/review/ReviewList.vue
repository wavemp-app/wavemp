<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import { type TrackReview } from '@/api/generated/schema'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import LibraryCover from '@/components/library/LibraryCover.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import ReviewTagHints from './ReviewTagHints.vue'
import { useFormat } from '@/composables/useFormat'
import { useSongMenu } from '@/composables/useSongMenu'
import { isReviewed } from '@/review/inbox'

/**
 * Songs of the review inbox: a checkbox for the bulk action, the cover, the title (opens the song
 * in the editor of the inbox), artist and album, the folder and base name of the files, when the
 * song was added, which tags its file lacks and whether the analysis is unsure where the song lies
 * in its files (or its video does not match the audio file), and whether it may be a wanted song of
 * a playlist under other tags (a link to the comparison). Songs reviewed since the list was
 * loaded stay in the list, marked as reviewed, so the list keeps its position. Every song has the
 * context menu of a song (loaded when it opens).
 */
const props = defineProps<{
    items: readonly TrackReview[]
    /** Songs marked as reviewed in this tab. */
    reviewed: ReadonlySet<string>
    /** Songs selected for the bulk action. */
    selected: ReadonlySet<string>
    /** Accessible name of the list. */
    label: string
    busy?: boolean
}>()

const emit = defineEmits<{
    select: [trackId: string, selected: boolean]
}>()

const { t } = useI18n()
const format = useFormat()

function idOf(item: TrackReview): string {
    return item.trackId ?? ''
}

const { open: openMenu, trigger } = useSongMenu((item: TrackReview) =>
    item.trackId ? { trackId: item.trackId, place: { place: 'review' } } : undefined,
)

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
    <ul data-part="review-list" :aria-label="label" :aria-busy="busy ? 'true' : undefined">
        <li
            v-for="item in items"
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
            @click.capture="trigger.onClickCapture"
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
