<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import VideoAmbient from './VideoAmbient.vue'
import VideoDiagnostics from './VideoDiagnostics.vue'
import VideoSeekOverlay from './VideoSeekOverlay.vue'
import { useShortcut } from '@/composables/useShortcut'
import { useVideoSeek } from '@/composables/useVideoSeek'
import { defaultVideoSeekSeconds } from '@/player/videoSettings'
import {
    videoArrowSeekSeconds,
    videoKeySeekSeconds,
    type VideoSeekDirection,
} from '@/player/videoSeek'
import type { VideoDiagnosticsSnapshot } from '@/player/videoDiagnostics'
import { canFullscreen, enterFullscreen, exitFullscreen, isFullscreen } from '@/player/fullscreen'
import { videoAspectRatio, videoOrientation } from '@/player/videoOrientation'

/**
 * The video of the current track on the Now Playing stage, muted: the player plays the audio and
 * the video follows it. The element is handed to the player when it is shown (attach) and taken
 * back before it closes (detach); the song simply goes on. While the video view is active, the
 * button shows the stage in full screen (Escape leaves it), and a double click or double tap on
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
}>()

const { t } = useI18n()

const container = ref<HTMLElement | null>(null)
const video = ref<HTMLVideoElement | null>(null)
const fullscreen = ref(false)
const fullscreenAvailable = ref(false)
const pictureWidth = ref(0)
const pictureHeight = ref(0)

const orientation = computed(() => videoOrientation(pictureWidth.value, pictureHeight.value))
const aspectRatio = computed(() => videoAspectRatio(pictureWidth.value, pictureHeight.value))

function update(): void {
    if (container.value && video.value) {
        fullscreen.value = isFullscreen(container.value, video.value)
    }
}

/** Reads the size of the picture: when the metadata of a video is loaded and when it changes. */
function updateSize(): void {
    pictureWidth.value = video.value?.videoWidth ?? 0
    pictureHeight.value = video.value?.videoHeight ?? 0
}

async function toggleFullscreen(): Promise<void> {
    if (!container.value || !video.value || !fullscreenAvailable.value) {
        return
    }

    // A hidden video never enters full screen; one in full screen may always leave it.
    if (!props.active && !isFullscreen(container.value, video.value)) {
        return
    }

    if (isFullscreen(container.value, video.value)) {
        await exitFullscreen(container.value, video.value)
    } else {
        await enterFullscreen(container.value, video.value)
    }

    update()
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

/** What keeps its own clicks on the stage: its buttons and the diagnostics. */
const ownClicks = 'button, [data-part="video-diagnostics"]'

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
    fullscreenAvailable.value = canFullscreen(container.value!, element)
    document.addEventListener('fullscreenchange', update)
    element.addEventListener('webkitbeginfullscreen', update)
    element.addEventListener('webkitendfullscreen', update)
    for (const name of sizeEvents) {
        element.addEventListener(name, updateSize)
    }

    updateSize()
    emit('attach', element)
})

onBeforeUnmount(() => {
    const element = video.value!
    document.removeEventListener('fullscreenchange', update)
    element.removeEventListener('webkitbeginfullscreen', update)
    element.removeEventListener('webkitendfullscreen', update)
    for (const name of sizeEvents) {
        element.removeEventListener(name, updateSize)
    }

    if (fullscreen.value) {
        void exitFullscreen(container.value!, element)
    }

    emit('detach', element)
})

/** Full screen for the context menu of the stage. */
defineExpose({ fullscreen, fullscreenAvailable, toggleFullscreen })
</script>

<template>
    <div
        ref="container"
        data-part="video-stage"
        :data-state="fullscreen ? 'fullscreen' : undefined"
        :data-orientation="orientation"
        :style="{ '--wmp-video-aspect-ratio': aspectRatio }"
        @click="onClick"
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
            @click.stop="toggleFullscreen"
        />
    </div>
</template>
