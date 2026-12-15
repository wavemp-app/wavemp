<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseIcon from '@/components/base/BaseIcon.vue'
import { useFormat } from '@/composables/useFormat'
import type { VideoSeekOverlay } from '@/player/videoSeek'

/**
 * The short notice on the left or right half of a video while a double click, a double tap or a
 * key jumps back or forward: the direction and the seconds of the series (e.g. "-20 s"). It stays
 * in the page, so a theme can fade it in and out (state active); data-kind is the direction,
 * data-count the clicks, taps or keys so far, and the icon starts anew with each of them. It
 * announces the seconds where the video can have the focus (live), otherwise it is hidden from
 * assistive technology.
 */
const props = withDefaults(
    defineProps<{
        /** The series that runs; null while none does. */
        overlay: VideoSeekOverlay | null
        /** The last series shown, whose content stays while the notice fades out. */
        shown: VideoSeekOverlay | null
        /** The element: span inside a button. */
        tag?: 'div' | 'span'
        /** Whether it announces the seconds (role status). */
        live?: boolean
    }>(),
    { tag: 'div', live: false },
)

const { t } = useI18n()
const format = useFormat()

const state = computed(() => {
    if (!props.overlay) {
        return 'idle'
    }

    return props.overlay.limit ? 'active limit' : 'active'
})

const label = computed(() => {
    const series = props.shown
    if (!series) {
        return ''
    }

    const seconds = format.number(series.seconds)
    return series.direction === 'backward'
        ? t('nowPlaying.videoSeekBackward', { seconds })
        : t('nowPlaying.videoSeekForward', { seconds })
})
</script>

<template>
    <component
        :is="tag"
        data-part="video-seek"
        :data-state="state"
        :data-kind="shown?.direction"
        :data-count="overlay?.count"
        :role="live ? 'status' : undefined"
        :aria-hidden="live ? undefined : 'true'"
    >
        <BaseIcon
            v-if="shown"
            :key="shown.serial"
            :name="shown.direction === 'backward' ? 'video-seek-backward' : 'video-seek-forward'"
        />
        <span data-part="label">{{ label }}</span>
    </component>
</template>
