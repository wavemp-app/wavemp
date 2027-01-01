<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'
import { I18nT, useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseMarquee from '@/components/base/BaseMarquee.vue'
import BaseSegmentedControl, {
    type SegmentOption,
} from '@/components/base/BaseSegmentedControl.vue'
import BaseSlider from '@/components/base/BaseSlider.vue'
import DislikeButton from '@/components/collection/DislikeButton.vue'
import FavoriteButton from '@/components/collection/FavoriteButton.vue'
import CastButton from '@/components/player/CastButton.vue'
import DevicesControl from '@/components/player/DevicesControl.vue'
import PlayerVisualization from '@/components/player/PlayerVisualization.vue'
import StageVisualization from '@/components/player/StageVisualization.vue'
import VideoAmbient from '@/components/player/VideoAmbient.vue'
import VideoStage from '@/components/player/VideoStage.vue'
import VideoSeekOverlay from '@/components/player/VideoSeekOverlay.vue'
import RatingStars from '@/components/collection/RatingStars.vue'
import SleepTimerControl from '@/components/player/SleepTimerControl.vue'
import LibraryCover from '@/components/library/LibraryCover.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import { artworkBackdropSize } from '@/library/covers'
import { useContextMenuTrigger } from '@/composables/useContextMenuTrigger'
import { useFormat } from '@/composables/useFormat'
import { useMediaQuery } from '@/composables/useMediaQuery'
import { useOverhang } from '@/composables/useOverhang'
import { useShortcut } from '@/composables/useShortcut'
import { useSwipeDismiss } from '@/composables/useSwipeDismiss'
import { useVideoSeek } from '@/composables/useVideoSeek'
import { defaultVideoSeekSeconds } from '@/player/videoSettings'
import { type PlayerViewMode } from '@/api/generated/schema'
import type { FullscreenContext } from '@/menus/targets'
import type { VisualizationSettings } from '@/visualization/settings'
import { castStatusText } from '@/casting/presentation'
import { desktopMediaQuery } from '@/themes/breakpoints'
import {
    transportIcons,
    transportNeedsVideo,
    transportNeedsVisualization,
    transportStateTokens,
    transportView,
    transportViewChoice,
    type TransportStage,
    type PlayerMessage,
    type SleepTimerChoice,
    type TransportDevices,
    type TransportResume,
    type TransportState,
} from './transport'

/**
 * Transport bar: seek bar, mini player and playback controls. It is controlled through props and
 * events only; on mobile, the same DOM becomes the mini player and the full-screen player. The heart
 * and the stars of the current track save the favorite and the rating of the profile themselves.
 * While a casting device plays, the bar names it and greys out the crossfade and the equalizer.
 * The devices button shows the devices of the profile; while another device plays, the bar names
 * it, its controls act on that device, and the equalizer, the sleep timer and the visualization
 * (which belong to the device that plays) are greyed out.
 * The compact mode button opens and closes the mini player (desktop only).
 *
 * The full-screen player (mobile) closes with its button or by swiping it down (useSwipeDismiss).
 * Like the stage of Now Playing, it shows the cover, the video or the visualization the profile
 * chose; tapping the cover and title opens its view switch. Its video element is handed to the
 * player (attachVideo) and taken back before it goes (detachVideo). The video takes the whole room
 * of the cover area, not only the square of the cover; the ambient light of the profile fills the
 * free space around its picture. Title and artist scroll when they are too long for their place
 * (BaseMarquee). While it shows the video, a double tap on its left or right half jumps back or
 * forward by the seconds of the profile, like on Now Playing; a single tap opens the view switch
 * as before, once the time for a second tap has passed.
 *
 * While it shows the video or the visualization, btn-player-fullscreen, the key F and the entry
 * of the song menu show it in full screen: a video-stage or a visualization of its own, like on
 * Now Playing, that goes to full screen at once (the one of the browser or the own one of the app,
 * see useFullscreen) and closes again when the full screen ends; its video element is handed to
 * the player meanwhile, the visualization of the player rests.
 *
 * The current song has the context menu of a song (event menu): a right click, a long press or the
 * menu key on the mini player (now-playing-mini) and the button "More options" in its actions.
 */
const props = withDefaults(
    defineProps<{
        state: TransportState
        /** Full-screen player on mobile. */
        expanded?: boolean
        /** Whether the mini player (compact mode) is open. */
        compact?: boolean
        /** The state of another device was taken over: the notice to continue from there. */
        resume?: TransportResume | null
        /** The views of the full-screen player; without it, it shows the cover only. */
        stage?: TransportStage | null
        /** The output of the player for the visualization of the full-screen player. */
        audio?: AnalyserNode | null
        /** The visualization settings of the profile. */
        visualization?: VisualizationSettings
        /** The devices of the profile; without it, the devices button is hidden. */
        devices?: TransportDevices | null
    }>(),
    {
        expanded: false,
        compact: false,
        resume: null,
        stage: null,
        audio: null,
        visualization: undefined,
        devices: null,
    },
)

const emit = defineEmits<{
    play: []
    pause: []
    stop: []
    previous: []
    next: []
    seek: [position: number]
    toggleShuffle: []
    cycleRepeat: []
    toggleCrossfade: []
    toggleAutoplay: []
    toggleMute: []
    changeVolume: [volume: number]
    compact: []
    openEqualizer: []
    sleepTimer: [choice: SleepTimerChoice]
    /** Opens the device selection for casting. */
    cast: []
    /** Hands playback over to a device of the profile. */
    transfer: [deviceId: string]
    /** Allows or forbids remote control of this device (within the click). */
    remoteControl: [allowed: boolean]
    /** The notice of a command of this device that was not accepted was read. */
    dismissDeviceStatus: []
    showNowPlaying: []
    expand: []
    collapse: []
    /** Plays the state taken over from another device. */
    resume: []
    dismissResume: []
    /**
     * How far the resume notice reaches above the transport bar, in pixels (0 without it), so the
     * area above can make room for it.
     */
    resumeSpace: [pixels: number]
    /**
     * The resume notice appeared (its element) or went (null), so the area it floats over can
     * measure how far it reaches over it.
     */
    resumeNotice: [element: HTMLElement | null]
    /** The view switch of the full-screen player chose a view (the same choice as on Now Playing). */
    selectView: [mode: PlayerViewMode]
    /** The video element of the full-screen player is shown; the player shows videos there. */
    attachVideo: [element: HTMLVideoElement]
    /** The video element of the full-screen player closes. */
    detachVideo: [element: HTMLVideoElement]
    /**
     * Opens the context menu of the current song at the point, with the full screen of the
     * full-screen player while it is open.
     */
    menu: [x: number, y: number, fullscreen?: FullscreenContext]
}>()

const { t } = useI18n()
const format = useFormat()
const isDesktop = useMediaQuery(desktopMediaQuery)

/** The context menu of the current song; without one there is nothing to show. */
const menuTrigger = useContextMenuTrigger((_: null, x: number, y: number) => {
    if (props.state.trackId) {
        openMenu(x, y)
    }
})

const idle = computed(() => props.state.playback === 'idle')
/** Without a current track there is nothing to play, skip or seek. */
const empty = computed(() => !props.state.trackId)
const playing = computed(() => props.state.playback === 'playing')
const icons = computed(() => transportIcons(props.state))
const root = ref<HTMLElement | null>(null)
const resumeNotice = ref<HTMLElement | null>(null)
const resumeOverhang = useOverhang(resumeNotice, root)
watch(resumeOverhang, (pixels) => emit('resumeSpace', pixels), { immediate: true })
watch(resumeNotice, (element) => emit('resumeNotice', element), { immediate: true, flush: 'post' })
const videoElement = ref<HTMLVideoElement | null>(null)
const viewSwitchOpen = ref(false)
const viewSwitchId = useId()

/** Whether another device of the profile plays and this one controls it. */
const remote = computed(() => props.devices?.role === 'remote')

const swipe = useSwipeDismiss(root, {
    enabled: () => props.expanded && !isDesktop.value,
    onDismiss: () => emit('collapse'),
})
const swipePhase = swipe.phase
const swipeOffset = swipe.offset
const swipeProgress = swipe.progress
const swipeDuration = swipe.duration

const tokens = computed(() =>
    transportStateTokens(props.state.playback, props.expanded, props.state.loading ?? false, {
        swipe: swipePhase.value,
        viewSwitch: viewSwitchOpen.value,
        remote: remote.value,
        plainAudio: props.state.audioPath === 'plain',
        blocked: props.state.message === 'blocked',
        interrupted: props.state.message === 'interrupted',
    }),
)

/** The views of the full-screen player; on the bar it shows the cover only. */
const fullScreen = computed(() => props.expanded)
const needsVideo = computed(() => fullScreen.value && transportNeedsVideo(props.stage))
const needsVisualization = computed(
    () => fullScreen.value && transportNeedsVisualization(props.stage),
)
const shownView = computed(() => (fullScreen.value ? transportView(props.stage) : 'cover'))

/**
 * The view of the full-screen player shown in full screen; null while none is. It stays while the
 * view is chosen and the song has it, also while the video of the full screen still loads (the
 * full-screen player then shows the cover for a moment).
 */
const fullscreenView = ref<'video' | 'visualization' | null>(null)
const fullscreenStage = ref<InstanceType<typeof VideoStage | typeof StageVisualization> | null>(
    null,
)
/** Whether the full-screen player shows a view that has a full screen: the video or the visualization. */
const fullscreenAvailable = computed(
    () =>
        props.expanded &&
        !isDesktop.value &&
        (shownView.value === 'video' || shownView.value === 'visualization'),
)

/** Shows the video or the visualization of the full-screen player in full screen. */
async function openFullscreen(): Promise<void> {
    if (!fullscreenAvailable.value || fullscreenView.value !== null) {
        return
    }

    fullscreenView.value = shownView.value as 'video' | 'visualization'
    // Still within the tap or the key, which the full screen of the browser needs.
    await nextTick()
    const entered = (await fullscreenStage.value?.enterFullscreen()) ?? false
    if (!entered) {
        fullscreenView.value = null
    }
}

function closeFullscreen(): void {
    fullscreenView.value = null
}

function toggleFullscreen(): void {
    if (fullscreenView.value) {
        closeFullscreen()
    } else {
        void openFullscreen()
    }
}

/** The full screen ended (its close button, Escape, the browser or another view): it closes. */
function onFullscreenChange(active: boolean): void {
    if (!active) {
        closeFullscreen()
    }
}

/** The context menu of the current song; in the full-screen player with its full screen. */
function openMenu(x: number, y: number): void {
    if (!props.expanded || isDesktop.value) {
        emit('menu', x, y)
        return
    }

    emit('menu', x, y, {
        available: fullscreenAvailable.value,
        active: fullscreenView.value !== null,
        toggle: toggleFullscreen,
    })
}

// The key F shows the video or the visualization of the full-screen player in full screen and
// leaves it again; otherwise it is handed on (to the stage of Now Playing or the whole app).
useShortcut('fullscreen', () => {
    if (fullscreenView.value) {
        closeFullscreen()
        return
    }

    if (!fullscreenAvailable.value) {
        return false
    }

    void openFullscreen()
})
/** data-state of player-media: the shown view, and "loading" while the chosen video loads. */
const mediaTokens = computed(() =>
    needsVideo.value && shownView.value !== 'video'
        ? `${shownView.value} loading`
        : shownView.value,
)

const viewOptions = computed<SegmentOption[]>(() => [
    {
        value: 'Cover',
        item: 'cover',
        icon: 'view-cover',
        label: t('nowPlaying.viewCover'),
    },
    {
        value: 'Video',
        item: 'video',
        icon: 'view-video',
        label: t('nowPlaying.viewVideo'),
        disabled: !props.stage?.hasVideo,
    },
    {
        value: 'Visualization',
        item: 'visualization',
        icon: 'view-visualization',
        label: restingLabel(t('nowPlaying.viewVisualization'), {
            casting: !!props.stage?.casting,
            remote: !!props.stage?.remote,
        }),
        disabled: !!props.stage?.casting || !!props.stage?.remote,
    },
])

const viewChoice = computed(() => (props.stage ? transportViewChoice(props.stage) : 'Cover'))

function selectView(value: string): void {
    const option = viewOptions.value.find((item) => item.value === value)
    if (option && !option.disabled) {
        emit('selectView', option.value as PlayerViewMode)
    }
}

/** What the button with cover and title does, for assistive technology. */
const miniPlayerLabel = computed(() => {
    if (isDesktop.value) {
        return t('player.showNowPlaying')
    }

    return props.expanded ? t('player.chooseView') : t('player.open')
})

/** aria-expanded of the button: the full-screen player on the bar, the view switch in it. */
const miniPlayerExpanded = computed(() => {
    if (isDesktop.value) {
        return undefined
    }

    return (props.expanded ? viewSwitchOpen.value : false) ? 'true' : 'false'
})

// The view switch starts closed every time the full-screen player opens; closing the player
// leaves its full screen.
watch(
    () => props.expanded,
    (expanded) => {
        if (!expanded) {
            viewSwitchOpen.value = false
            closeFullscreen()
        }
    },
)

// The video element comes and goes with the chosen video; the player follows it.
watch(
    videoElement,
    (element, previous) => {
        if (previous) {
            emit('detachVideo', previous)
        }
        if (element) {
            emit('attachVideo', element)
        }
    },
    { flush: 'post' },
)

onBeforeUnmount(() => {
    if (videoElement.value) {
        emit('detachVideo', videoElement.value)
    }
})

const messageText = computed(() => {
    const messages: Record<PlayerMessage, string> = {
        unsupported: t('player.messages.unsupported'),
        unavailable: t('player.messages.unavailable'),
        failed: t('player.messages.failed'),
        blocked: t('player.messages.blocked'),
        interrupted: t('player.messages.interrupted'),
    }
    return props.state.message ? messages[props.state.message] : ''
})

/** Whether equalizer and crossfade apply; not while a casting device or another device plays. */
const effects = computed(() => props.state.effects !== false)
/** The crossfade of the profile can be switched from a remote, but not while casting. */
const crossfadeAvailable = computed(() => effects.value || remote.value)
/** The sleep timer belongs to the device that plays; one that runs here can still be stopped. */
const sleepTimerAvailable = computed(
    () => !remote.value || (props.state.sleepTimer?.mode ?? 'off') !== 'off',
)

/** The label of a control that rests while the music plays elsewhere. */
function restingLabel(name: string, elsewhere: { casting: boolean; remote: boolean }): string {
    if (elsewhere.remote) {
        return t('devices.unavailableWhileRemote', { name })
    }

    return elsewhere.casting ? t('cast.unavailableWhileCasting', { name }) : name
}

/** The label of a button that rests while casting or while another device plays. */
function effectLabel(name: string): string {
    return effects.value
        ? name
        : restingLabel(name, { casting: !remote.value, remote: remote.value })
}

/** "Playing on ..." while another device of the profile plays. */
const remoteStatus = computed(() =>
    remote.value && props.devices?.playingOn
        ? t('devices.playingOn', { device: props.devices.playingOn })
        : '',
)

/** "Playing on ..." while a casting device connects or plays. */
const castStatus = computed(() => {
    const text = castStatusText(props.state.cast)
    return text ? t(text.key, { ...text.params }) : ''
})

const repeatLabel = computed(() => {
    switch (props.state.repeat) {
        case 'all':
            return t('player.repeatAll')
        case 'one':
            return t('player.repeatOne')
        default:
            return t('player.repeatOff')
    }
})

const positionText = computed(() =>
    t('player.position', {
        position: format.duration(props.state.position),
        duration: format.duration(props.state.duration),
    }),
)

const {
    overlay: seekOverlay,
    shown: seekShown,
    click: seekClick,
} = useVideoSeek({
    step: () => props.stage?.seekSeconds ?? defaultVideoSeekSeconds,
    position: () => props.state.position,
    duration: () => props.state.duration,
    seek: (position) => emit('seek', position),
})

function toggleViewSwitch(): void {
    viewSwitchOpen.value = !viewSwitchOpen.value
}

function onMiniPlayer(event: MouseEvent): void {
    // A tap on the video of the full-screen player may be the first of a double tap.
    const video = videoElement.value
    if (
        props.expanded &&
        !isDesktop.value &&
        shownView.value === 'video' &&
        video &&
        video.contains(event.target as Node | null)
    ) {
        seekClick(event, video, toggleViewSwitch)
        return
    }

    if (isDesktop.value) {
        emit('showNowPlaying')
    } else if (!props.expanded) {
        emit('expand')
    } else {
        toggleViewSwitch()
    }
}
</script>

<template>
    <section
        ref="root"
        data-part="transport"
        :aria-label="t('player.label')"
        :data-state="tokens"
        :style="{
            '--wmp-swipe-offset': `${swipeOffset}px`,
            '--wmp-swipe-progress': swipeProgress,
            '--wmp-swipe-duration': `${swipeDuration}ms`,
        }"
    >
        <!-- The cover of the current song once more, for themes that blur it behind the player. -->
        <LibraryCover
            v-if="state.trackId"
            part="artwork-backdrop"
            kind="track"
            :id="state.trackId"
            :available="state.hasCover ?? false"
            :placeholder="false"
            :size="artworkBackdropSize"
        />
        <!-- The grip of the full-screen player that shows it can be swiped down (mobile). -->
        <span data-part="swipe-grip" aria-hidden="true"></span>
        <div data-part="seek" :data-state="idle ? 'disabled' : undefined">
            <BaseSlider
                :model-value="state.position"
                :min="0"
                :max="Math.max(state.duration, 1)"
                :step="1"
                :large-step="10"
                :label="t('player.seek')"
                :value-text="positionText"
                :disabled="idle"
                @update:model-value="emit('seek', $event)"
            />
        </div>
        <!-- Elapsed time and length for themes with a time display; the slider tells both. -->
        <span
            data-part="transport-time"
            aria-hidden="true"
            :data-state="idle ? 'empty' : undefined"
        >
            <span data-part="time-elapsed">{{ format.duration(state.position) }}</span>
            <span data-part="time-duration">{{ format.duration(state.duration) }}</span>
        </span>
        <button
            type="button"
            data-part="now-playing-mini"
            :data-state="state.title ? undefined : 'empty'"
            :aria-expanded="miniPlayerExpanded"
            :aria-controls="expanded && stage ? viewSwitchId : undefined"
            @click="onMiniPlayer"
            @contextmenu="menuTrigger.onContextmenu($event, null)"
            @keydown="menuTrigger.onKeydown($event, null)"
            @pointerdown="menuTrigger.onPointerdown($event, null)"
            @pointermove="menuTrigger.onPointermove"
            @pointerup="menuTrigger.cancel"
            @pointercancel="menuTrigger.cancel"
            @pointerleave="menuTrigger.cancel"
            @click.capture="menuTrigger.onClickCapture"
        >
            <span data-part="player-media" :data-state="mediaTokens">
                <LibraryCover
                    v-if="state.trackId"
                    kind="track"
                    :id="state.trackId"
                    :available="state.hasCover ?? false"
                />
                <BaseCover v-else />
                <VideoAmbient
                    v-if="needsVideo"
                    tag="span"
                    :video="videoElement"
                    :enabled="stage?.ambient ?? true"
                    :active="shownView === 'video'"
                />
                <video
                    v-if="needsVideo"
                    ref="videoElement"
                    data-part="player-video"
                    aria-hidden="true"
                    muted
                    playsinline
                    disablepictureinpicture
                ></video>
                <VideoSeekOverlay
                    v-if="needsVideo"
                    tag="span"
                    :overlay="seekOverlay"
                    :shown="seekShown"
                />
                <PlayerVisualization
                    v-if="needsVisualization"
                    :active="shownView === 'visualization' && fullscreenView === null"
                    :audio="audio"
                    :settings="visualization"
                />
            </span>
            <span data-part="now-playing-meta">
                <BaseMarquee
                    part="now-playing-title"
                    :text="state.title ?? t('player.nothingPlaying')"
                />
                <BaseMarquee part="now-playing-artist" :text="state.artist ?? ''" />
                <span v-if="castStatus" data-part="cast-status">{{ castStatus }}</span>
                <span v-if="remoteStatus" data-part="remote-status">{{ remoteStatus }}</span>
            </span>
            <span data-part="label">{{ miniPlayerLabel }}</span>
        </button>
        <BaseButton
            v-if="fullscreenAvailable"
            part="btn-player-fullscreen"
            variant="icon"
            icon="fullscreen"
            :label="t('nowPlaying.fullscreen')"
            @click="openFullscreen"
        />
        <VideoStage
            v-if="fullscreenView === 'video'"
            ref="fullscreenStage"
            :active="needsVideo"
            :ambient="stage?.ambient ?? true"
            :seek-seconds="stage?.seekSeconds ?? defaultVideoSeekSeconds"
            :position="state.position"
            :duration="state.duration"
            @seek="emit('seek', $event)"
            @attach="emit('attachVideo', $event)"
            @detach="emit('detachVideo', $event)"
            @fullscreen-change="onFullscreenChange"
        />
        <StageVisualization
            v-else-if="fullscreenView === 'visualization'"
            ref="fullscreenStage"
            :active="needsVisualization"
            :audio="audio"
            :settings="visualization"
            @fullscreen-change="onFullscreenChange"
        />
        <div
            v-if="expanded && stage"
            :id="viewSwitchId"
            data-part="player-view-switch"
            :data-state="viewSwitchOpen ? 'open' : 'closed'"
            :hidden="!viewSwitchOpen || undefined"
        >
            <BaseSegmentedControl
                item="player-view"
                :label="t('player.views')"
                :options="viewOptions"
                :model-value="viewChoice"
                @update:model-value="selectView"
            />
        </div>
        <div
            data-part="now-playing-actions"
            role="group"
            :aria-label="t('player.trackActions')"
            :data-state="state.trackId ? undefined : 'empty'"
        >
            <template v-if="state.trackId">
                <FavoriteButton type="Track" :id="state.trackId" :favorite="state.isFavorite" />
                <DislikeButton :id="state.trackId" :disliked="state.isDisliked" />
                <RatingStars :track-id="state.trackId" :rating="state.rating" />
                <ItemMenuButton @open="openMenu" />
            </template>
        </div>
        <p
            data-part="transport-message"
            role="status"
            :data-state="state.message ? state.message : 'empty'"
        >
            {{ messageText }}
        </p>
        <div v-if="resume" ref="resumeNotice" data-part="resume-notice" role="status">
            <BaseIcon name="resume-device" />
            <I18nT keypath="player.resume.from" tag="span" data-part="label" scope="global">
                <template #device>
                    <span data-part="resume-device">{{ resume.device }}</span>
                </template>
            </I18nT>
            <BaseButton
                part="btn-resume"
                variant="primary"
                icon="play"
                :label="t('player.resume.continue')"
                @click="emit('resume')"
            />
            <BaseButton
                part="btn-dismiss-resume"
                variant="icon"
                icon="close"
                :label="t('player.resume.dismiss')"
                @click="emit('dismissResume')"
            />
        </div>
        <div data-part="transport-controls" role="group" :aria-label="t('player.controls')">
            <BaseButton
                part="btn-shuffle"
                variant="icon"
                icon="shuffle"
                :label="t('player.shuffle')"
                :pressed="state.shuffle"
                :state="state.shuffle ? 'on' : 'off'"
                @click="emit('toggleShuffle')"
            />
            <BaseButton
                part="btn-repeat"
                variant="icon"
                :icon="icons.repeat"
                :label="repeatLabel"
                :pressed="state.repeat !== 'off'"
                :state="state.repeat"
                @click="emit('cycleRepeat')"
            />
            <BaseButton
                part="btn-crossfade"
                variant="icon"
                icon="crossfade"
                :label="
                    crossfadeAvailable ? t('player.crossfade') : effectLabel(t('player.crossfade'))
                "
                :pressed="state.crossfade ?? false"
                :state="state.crossfade ? 'on' : 'off'"
                :disabled="!crossfadeAvailable"
                @click="emit('toggleCrossfade')"
            />
            <BaseButton
                part="btn-autoplay"
                variant="icon"
                icon="autoplay"
                :label="t('player.autoplay')"
                :pressed="state.autoplay ?? false"
                :state="state.autoplay ? 'on' : 'off'"
                @click="emit('toggleAutoplay')"
            />
            <BaseButton
                part="btn-stop"
                variant="icon"
                icon="stop"
                :label="t('player.stop')"
                :disabled="idle"
                @click="emit('stop')"
            />
            <BaseButton
                part="btn-prev"
                variant="icon"
                icon="previous"
                :label="t('player.previous')"
                :disabled="empty"
                @click="emit('previous')"
            />
            <BaseButton
                part="btn-play"
                variant="round"
                :icon="icons.play"
                :label="playing ? t('player.pause') : t('player.play')"
                :state="state.playback"
                :disabled="empty"
                @click="playing ? emit('pause') : emit('play')"
            />
            <BaseButton
                part="btn-next"
                variant="icon"
                icon="next"
                :label="t('player.next')"
                :disabled="empty"
                @click="emit('next')"
            />
            <BaseButton
                part="btn-mute"
                variant="icon"
                :icon="icons.volume"
                :label="t('player.mute')"
                :pressed="state.muted"
                :state="state.muted ? 'muted' : 'unmuted'"
                @click="emit('toggleMute')"
            />
            <div data-part="volume" :data-state="state.muted ? 'muted' : undefined">
                <BaseSlider
                    :model-value="state.volume"
                    :step="0.05"
                    :large-step="0.1"
                    :label="t('player.volume')"
                    :value-text="format.percent(state.volume)"
                    @update:model-value="emit('changeVolume', $event)"
                />
            </div>
        </div>
        <div data-part="mode-switch" role="group" :aria-label="t('player.modes')">
            <BaseButton
                part="btn-compact"
                variant="icon"
                icon="compact"
                :label="t('player.compactMode')"
                :pressed="compact"
                :state="compact ? 'on' : 'off'"
                @click="emit('compact')"
            />
            <BaseButton
                part="btn-equalizer"
                variant="icon"
                icon="equalizer"
                :label="effectLabel(t('player.equalizer'))"
                :state="state.equalizer ? 'on' : 'off'"
                :disabled="!effects"
                @click="emit('openEqualizer')"
            />
            <SleepTimerControl
                :timer="state.sleepTimer"
                :disabled="!sleepTimerAvailable"
                :disabled-label="restingLabel(t('player.sleepTimer'), { casting: false, remote })"
                @choose="emit('sleepTimer', $event)"
            />
            <CastButton :cast="state.cast" @cast="emit('cast')" />
            <DevicesControl
                :devices="devices ?? undefined"
                @transfer="emit('transfer', $event)"
                @remote-control="emit('remoteControl', $event)"
                @dismiss-status="emit('dismissDeviceStatus')"
            />
        </div>
        <BaseButton
            part="btn-collapse"
            variant="icon"
            icon="collapse-player"
            :label="t('player.close')"
            @click="emit('collapse')"
        />
    </section>
</template>
