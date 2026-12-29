<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import FullscreenControls from './FullscreenControls.vue'
import VideoAmbient from './VideoAmbient.vue'
import VideoDiagnostics from './VideoDiagnostics.vue'
import VideoSeekOverlay from './VideoSeekOverlay.vue'
import { useFullscreen } from '@/composables/useFullscreen'
import { useShortcut } from '@/composables/useShortcut'
import { useVideoSeek } from '@/composables/useVideoSeek'
import { defaultVideoSeekSeconds } from '@/player/videoSettings'
import {
    videoArrowSeekSeconds,
    videoKeySeekSeconds,
    type VideoSeekDirection,
} from '@/player/videoSeek'
import type { VideoDiagnosticsSnapshot } from '@/player/videoDiagnostics'
import { videoAspectRatio, videoOrientation } from '@/player/videoOrientation'

/**
 * The video of the current track on the Now Playing stage, muted: the player plays the audio and
 * the video follows it. The element is handed to the player when it is shown (attach) and taken
 * back before it closes (detach); the song simply goes on. While the video view is active, the
 * button shows the stage in full screen (useFullscreen: the one of the browser or the own one of
 * the app, with fullscreen-controls; Escape, their close button or another view leave it), and a
 * double click or double tap on
 * the left or right half jumps back or forward by the seconds of the profile (further clicks or
 * taps add up, with one seek at the end); the video-seek notice shows the sum. While the video has
 * the focus, the arrow keys jump 5 seconds and J and L 10 seconds. The video is always shown whole
 * and undistorted in the middle of the stage; the orientation of its picture (data-orientation)
 * and its aspect ratio (--wmp-video-aspect-ratio) let the theme design the free areas around it,
 * for example with the video-backdrop behind it. Above the backdrop, the video-ambient fills these
 * areas with soft light in the colors of the picture, unless the profile switched it off. With the
 * developer setting of the device, the video-diagnostics lie above the video.
 */
const props = withDefaults(
    defineProps<{
        /** Whether the stage shows the video view. */
        active?: boolean
        /** Whether the profile shows the ambient light around the picture. */
        ambient?: boolean
        /** The diagnostics of the video, while this device shows them; null otherwise. */
        diagnostics?: VideoDiagnosticsSnapshot | null
        /** Seconds a double click or double tap jumps (setting of the profile). */
        seekSeconds?: number
        /** The position of the music in its file, in seconds. */
        position?: number
        /** The length of the file, in seconds. */
        duration?: number
    }>(),
    {
        active: true,
        ambient: true,
        diagnostics: null,
        seekSeconds: defaultVideoSeekSeconds,
        position: 0,
        duration: 0,
    },
)

const emit = defineEmits<{
    attach: [element: HTMLVideoElement]
    detach: [element: HTMLVideoElement]
    /** A jump back or forward: the music (and the video with it) goes to this position of its file. */
    seek: [position: number]
    /** The full screen started (true) or ended (false). */
    fullscreenChange: [fullscreen: boolean]
}>()

const { t } = useI18n()

const container = ref<HTMLElement | null>(null)
const video = ref<HTMLVideoElement | null>(null)
const pictureWidth = ref(0)
const pictureHeight = ref(0)

const orientation = computed(() => videoOrientation(pictureWidth.value, pictureHeight.value))
const aspectRatio = computed(() => videoAspectRatio(pictureWidth.value, pictureHeight.value))

const {
    shown: fullscreenShown,
    fullscreen,
    available: fullscreenAvailable,
    controlsShown,
    systemAvailable,
    enter: enterFullscreen,
    exit: exitFullscreen,
    toggle: toggleFullscreen,
    enterSystem,
    revealControls,
} = useFullscreen(container, {
    active: () => props.active,
    video: () => video.value,
    onChange: (shown) => emit('fullscreenChange', shown),
})

/** A tap or a movement of the mouse in full screen shows its controls. */
function onPointer(event: PointerEvent): void {
    if (event.type === 'pointerdown' || event.pointerType === 'mouse') {
        revealControls()
    }
}

/** Reads the size of the picture: when the metadata of a video is loaded and when it changes. */
function updateSize(): void {
    pictureWidth.value = video.value?.videoWidth ?? 0
    pictureHeight.value = video.value?.videoHeight ?? 0
}

const {
    overlay: seekOverlay,
    shown: seekShown,
    click: seekClick,
    key: seekKey,
} = useVideoSeek({
    step: () => props.seekSeconds,
    position: () => props.position,
    duration: () => props.duration,
    seek: (position) => emit('seek', position),
})

/** What keeps its own clicks on the stage: its buttons, the diagnostics and the full screen controls. */
const ownClicks = 'button, [data-part="video-diagnostics"], [data-part="fullscreen-controls"]'

/** A click or tap on the stage, part of a double click or double tap. */
function onClick(event: MouseEvent): void {
    const target = event.target as Element | null
    if (!props.active || !container.value || target?.closest(ownClicks)) {
        return
    }

    seekClick(event, container.value)
}

/** A key of the video while it (or the stage in full screen) has the focus; false hands it on. */
function seekByKey(event: KeyboardEvent, direction: VideoSeekDirection, seconds: number): boolean {
    const target = event.target as Node | null
    if (!props.active || !container.value || !target || !container.value.contains(target)) {
        return false
    }

    seekKey(direction, seconds)
    return true
}

useShortcut('seek-backward', (event) => seekByKey(event, 'backward', videoArrowSeekSeconds))
useShortcut('seek-forward', (event) => seekByKey(event, 'forward', videoArrowSeekSeconds))
useShortcut('video-seek-backward', (event) => seekByKey(event, 'backward', videoKeySeekSeconds))
useShortcut('video-seek-forward', (event) => seekByKey(event, 'forward', videoKeySeekSeconds))

const sizeEvents = ['loadedmetadata', 'resize', 'emptied'] as const

onMounted(() => {
    const element = video.value!
    for (const name of sizeEvents) {
        element.addEventListener(name, updateSize)
    }

    updateSize()
    emit('attach', element)
})

onBeforeUnmount(() => {
    const element = video.value!
    for (const name of sizeEvents) {
        element.removeEventListener(name, updateSize)
    }

    emit('detach', element)
})

/** Full screen for the context menu of the stage and for the full-screen player. */
defineExpose({ fullscreen, fullscreenAvailable, toggleFullscreen, enterFullscreen })
</script>

<template>
    <div
        ref="container"
        data-part="video-stage"
        :data-state="fullscreen ? 'fullscreen' : undefined"
        :data-fullscreen="fullscreenShown ?? undefined"
        :data-controls="fullscreen ? (controlsShown ? 'shown' : 'hidden') : undefined"
        :data-orientation="orientation"
        :style="{ '--wmp-video-aspect-ratio': aspectRatio }"
        @click="onClick"
        @pointerdown="onPointer"
        @pointermove="onPointer"
        @focusin="revealControls"
    >
        <span data-part="video-backdrop" aria-hidden="true"></span>
        <VideoAmbient :video="video" :enabled="ambient" :active="active" :fullscreen="fullscreen" />
        <video
            ref="video"
            data-part="video"
            muted
            playsinline
            disablepictureinpicture
            :tabindex="active ? 0 : -1"
            aria-keyshortcuts="ArrowLeft ArrowRight J L"
            :aria-label="t('nowPlaying.video')"
        ></video>
        <VideoSeekOverlay :overlay="seekOverlay" :shown="seekShown" live />
        <VideoDiagnostics v-if="diagnostics" :snapshot="diagnostics" />
        <BaseButton
            part="btn-fullscreen"
            variant="icon"
            :icon="fullscreen ? 'exit-fullscreen' : 'fullscreen'"
            :label="fullscreen ? t('nowPlaying.exitFullscreen') : t('nowPlaying.fullscreen')"
            :disabled="!fullscreenAvailable || (!active && !fullscreen)"
            :hidden="fullscreen || undefined"
            @click.stop="toggleFullscreen"
        />
        <FullscreenControls
            v-if="fullscreen && fullscreenShown !== 'system'"
            :shown="controlsShown"
            :system="systemAvailable"
            @close="exitFullscreen"
            @system="enterSystem"
        />
    </div>
</template>
