<script setup lang="ts">
import { computed, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import LibraryCover from '@/components/library/LibraryCover.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import RadioReasonNote from './RadioReasonNote.vue'
import { useFormat } from '@/composables/useFormat'
import { useSongMenu } from '@/composables/useSongMenu'
import { artistLine, durationSeconds } from '@/library/presentation'
import type { Track } from '@/api/generated/schema'
import type { AutoplayEntry } from '@/player/autoplay'
import { stationKindName, type RadioChoice } from '@/player/radio'

/**
 * Autoplay below the queue: the songs that play after the list has ended, in their order. A song
 * plays at once when it is chosen (the songs before it are skipped), its button removes it, and
 * the button of the area turns autoplay off. The context menu of a song (right click, long press,
 * "More options" or the keyboard) is the menu of a song; "Play" plays it like choosing it, and
 * "Remove" in the group of the place removes it like its button.
 * While a radio plays, the same area shows its next songs (data-mode="radio", data-station with
 * its kind) and its button stops the radio instead. On a remote, the device that plays chooses the
 * songs of its radio or autoplay: the area lists the songs that device keeps waiting, which play or
 * are removed there, and names the device (autoplay-device); until that device published songs, it
 * shows the radio or autoplay and its button without songs (data-state="remote").
 */
const props = defineProps<{
    entries: readonly AutoplayEntry[]
    loading: boolean
    /** The running radio; null or missing for autoplay. */
    radio?: RadioChoice | null
    /**
     * On a remote: the name of the device that plays and chooses the songs of its radio or autoplay
     * (empty if it has none); null or missing on the device that plays.
     */
    remoteDevice?: string | null
}>()

const emit = defineEmits<{
    play: [key: string]
    remove: [key: string]
    turnOff: []
    stopRadio: []
}>()

const { t } = useI18n()
const format = useFormat()
const titleId = useId()
const hintId = useId()

/** Whether the radio or autoplay goes on on another device, which chooses its songs. */
const remote = computed(() => typeof props.remoteDevice === 'string')

const state = computed(() => {
    if (props.entries.length > 0) {
        return 'ready'
    }

    if (remote.value) {
        return 'remote'
    }

    return props.loading ? 'loading' : 'empty'
})

const title = computed(() => {
    if (!props.radio) {
        return t('autoplay.title')
    }

    return props.radio.name
        ? t('radio.queueTitleOf', { name: props.radio.name })
        : t('radio.personal')
})

const { open: openMenu, trigger } = useSongMenu((entry: AutoplayEntry) => ({
    type: 'song',
    place: 'autoplay',
    tracks: [entry.track],
    playFrom: () => emit('play', entry.key),
    autoplayEntry: { radio: !!props.radio, remove: () => emit('remove', entry.key) },
}))

/** On a remote: which device picks the songs of the radio or autoplay. */
const deviceText = computed(() =>
    props.remoteDevice
        ? t('radio.remoteStatus', { device: props.remoteDevice })
        : t('radio.remoteStatusUnnamed'),
)

const statusText = computed(() => {
    if (remote.value) {
        return deviceText.value
    }

    if (props.radio) {
        return props.loading ? t('radio.loading') : t('radio.exhausted')
    }

    return props.loading ? t('autoplay.loading') : t('autoplay.empty')
})

function artistName(track: Track): string {
    return artistLine(track, t)
}

function duration(track: Track): string {
    const seconds = durationSeconds(track.durationMilliseconds)
    return seconds === null ? '' : format.duration(seconds)
}
</script>

<template>
    <section
        data-part="autoplay"
        :data-state="state"
        :data-mode="radio ? 'radio' : 'autoplay'"
        :data-station="stationKindName(radio?.station)"
        :aria-labelledby="titleId"
        :aria-describedby="hintId"
        :aria-busy="loading && !remote ? 'true' : undefined"
    >
        <h3 :id="titleId" data-part="section-title">{{ title }}</h3>
        <BaseButton
            v-if="radio"
            data-item="stop-radio"
            icon="radio"
            :label="t('radio.stop')"
            @click="emit('stopRadio')"
        />
        <BaseButton
            v-else
            data-item="turn-off-autoplay"
            icon="autoplay"
            :label="t('autoplay.turnOff')"
            @click="emit('turnOff')"
        />
        <p :id="hintId" data-part="autoplay-hint">
            {{ radio ? t('radio.queueHint') : t('autoplay.hint') }}
        </p>
        <p v-if="remote && entries.length > 0" data-part="autoplay-device">
            {{ deviceText }}
        </p>
        <ol v-if="entries.length > 0" data-part="autoplay-list">
            <li
                v-for="(entry, index) in entries"
                :key="entry.key"
                data-part="autoplay-item"
                :data-state="entry.track.hasAudio === false ? 'video-only' : undefined"
                @contextmenu="trigger.onContextmenu($event, entry)"
                @keydown="trigger.onKeydown($event, entry)"
                @pointerdown="trigger.onPointerdown($event, entry)"
                @pointermove="trigger.onPointermove"
                @pointerup="trigger.cancel"
                @pointercancel="trigger.cancel"
                @pointerleave="trigger.cancel"
                @click.capture="trigger.onClickCapture"
            >
                <button
                    type="button"
                    data-part="autoplay-item-info"
                    :aria-label="
                        t(radio ? 'radio.playItem' : 'autoplay.playItem', {
                            title: entry.track.title ?? '',
                        })
                    "
                    :aria-describedby="entry.reason ? `${titleId}-reason-${index}` : undefined"
                    @click="emit('play', entry.key)"
                >
                    <LibraryCover
                        kind="track"
                        :id="entry.track.id"
                        :available="entry.track.hasCover ?? false"
                    />
                    <span data-part="autoplay-item-title">{{ entry.track.title }}</span>
                    <span data-part="autoplay-item-artist">{{ artistName(entry.track) }}</span>
                    <RadioReasonNote
                        v-if="entry.reason"
                        :id="`${titleId}-reason-${index}`"
                        :reason="entry.reason"
                    />
                </button>
                <span data-part="autoplay-item-duration">{{ duration(entry.track) }}</span>
                <div data-part="autoplay-item-actions" role="group">
                    <BaseButton
                        variant="icon"
                        icon="remove-from-queue"
                        data-item="remove"
                        :label="radio ? t('radio.remove') : t('autoplay.remove')"
                        @click="emit('remove', entry.key)"
                    />
                    <ItemMenuButton @open="(x: number, y: number) => openMenu(entry, x, y)" />
                </div>
            </li>
        </ol>
        <p v-else data-part="autoplay-status" role="status">
            {{ statusText }}
        </p>
    </section>
</template>
