<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseSegmentedControl, {
    type SegmentOption,
} from '@/components/base/BaseSegmentedControl.vue'
import LibraryCover from '@/components/library/LibraryCover.vue'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import { useContextMenuTrigger } from '@/composables/useContextMenuTrigger'
import { useShortcut } from '@/composables/useShortcut'
import { useContextMenuStore } from '@/stores/contextMenu'
import LyricsStage from './LyricsStage.vue'
import StageVisualization from './StageVisualization.vue'
import VideoStage from './VideoStage.vue'
import type { VideoDiagnosticsSnapshot } from '@/player/videoDiagnostics'
import { defaultVideoSeekSeconds } from '@/player/videoSettings'
import VisualizationControls from './VisualizationControls.vue'
import RadioReasonNote from './RadioReasonNote.vue'
import ArtistNames from '@/components/library/ArtistNames.vue'
import { artistsOf } from '@/library/artists'
import type { TrackLyrics } from '@/lyrics/timing'
import { type PlayerViewMode, type RadioReason, type Track } from '@/api/generated/schema'
import type { StageView, VideoState } from '@/player/videoSync'
import {
    defaultVisualizationSettings,
    type VisualizationSettings,
    type VisualizationSettingsChange,
} from '@/visualization/settings'

/**
 * The stage of Now Playing: the cover, the video, the visualization or the lyrics of the current
 * track, with title, artist and album, or a hint while nothing plays. The views lie on top of each
 * other and fade into each other; the buttons choose the view, the music goes on. While the
 * visualization is shown, its controls lie in a toolbar right below the views, never on the picture. The video view
 * stays in the page as long as the track has a video, the lyrics view as long as it has lyrics, so
 * switching back to them is quick. While a casting device plays, the stage names it, shows the cover
 * instead of the video (the device shows it) and offers no visualization; the same while another
 * device of the profile plays and this one is its remote. The context menu of the
 * stage (right click, long press, the button "More options" or the keyboard) chooses the view and
 * shows the video or the visualization in full screen, like the key F.
 */
const props = withDefaults(
    defineProps<{
        track?: Track
        /** Why the radio chose the current song; none outside of a radio. */
        reason?: RadioReason
        /** The view mode chosen by the profile. */
        mode?: PlayerViewMode
        /** The view the stage shows. */
        view?: StageView
        /** State of the video of the track. */
        videoState?: VideoState
        /** The output of the player for the visualization. */
        audio?: AnalyserNode | null
        /** The visualization settings of the profile. */
        visualization?: VisualizationSettings
        /** Whether videos show the ambient light around their picture. */
        ambient?: boolean
        /** Seconds a double click or double tap on the video jumps (setting of the profile). */
        videoSeekSeconds?: number
        /** The position of the music in its file in seconds, as the transport bar shows it. */
        filePosition?: number
        /** The length of the file in seconds, as the transport bar shows it. */
        fileDuration?: number
        /** The diagnostics of the video, while this device shows them; null otherwise. */
        videoDiagnostics?: VideoDiagnosticsSnapshot | null
        /** The lyrics of the track; null for tracks without lyrics. */
        lyrics?: TrackLyrics | null
        /** Whether the music plays. */
        playing?: boolean
        /** The position of the music in seconds. */
        position?: number
        /** Duration of the track in seconds. */
        duration?: number
        /** The exact position of the music right now, in seconds. */
        clock?: () => number
        /** Whether a casting device plays the music. */
        casting?: boolean
        /** The notice while casting, e.g. "Playing on Living Room". */
        castNotice?: string
        /** The notice while another device of the profile plays, e.g. "Playing on Living room PC". */
        remoteNotice?: string
        /** Whether the full-screen player covers the stage; its visualization rests meanwhile. */
        covered?: boolean
    }>(),
    {
        track: undefined,
        mode: 'Video',
        view: 'cover',
        videoState: 'idle',
        audio: null,
        visualization: () => defaultVisualizationSettings,
        ambient: true,
        videoSeekSeconds: defaultVideoSeekSeconds,
        filePosition: 0,
        fileDuration: 0,
        videoDiagnostics: null,
        lyrics: null,
        playing: false,
        position: 0,
        duration: 0,
        clock: undefined,
        casting: false,
        castNotice: '',
        remoteNotice: '',
        covered: false,
    },
)

const emit = defineEmits<{
    selectMode: [mode: PlayerViewMode]
    /** The video element of the stage is shown; the player shows videos there. */
    attachVideo: [element: HTMLVideoElement]
    /** The video element closes. */
    detachVideo: [element: HTMLVideoElement]
    /** A change of the visualization settings (preset, automatic change). */
    updateVisualization: [change: VisualizationSettingsChange]
    /** A line of the lyrics was chosen: the music goes to its start, in seconds. */
    seek: [seconds: number]
    /** The video jumped back or forward: the music goes to this position of its file, in seconds. */
    jump: [position: number]
}>()

const { t } = useI18n()

const hasVideo = computed(() => props.track?.hasVideo === true)
const hasLyrics = computed(
    () =>
        props.lyrics !== null &&
        props.track?.id !== undefined &&
        props.lyrics.trackId === props.track.id,
)

/** data-state of the video view: shown, still loading or positioning, or failed. */
const videoViewState = computed(() => {
    if (props.view === 'video') {
        return 'active'
    }

    return props.videoState === 'loading' || props.videoState === 'failed'
        ? props.videoState
        : undefined
})

const videoFailed = computed(
    () => hasVideo.value && props.mode === 'Video' && props.videoState === 'failed',
)

/** Whether the music plays elsewhere: on a casting device or on another device of the profile. */
const elsewhere = computed(() => props.casting || !!props.remoteNotice)

/**
 * The pressed button: the chosen mode, but the cover for a track without a video or with a failed
 * one and for a track without lyrics. While the video loads, its button is pressed and the cover
 * stays until the video is ready.
 */
const selected = computed<PlayerViewMode>(() => {
    if (props.mode === 'Video' && (!hasVideo.value || videoFailed.value)) {
        return 'Cover'
    }

    if (props.mode === 'Visualization' && elsewhere.value) {
        return 'Cover'
    }

    return props.mode === 'Lyrics' && !hasLyrics.value ? 'Cover' : props.mode
})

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
        disabled: !hasVideo.value,
    },
    {
        value: 'Visualization',
        item: 'visualization',
        icon: 'view-visualization',
        // While another device plays, the notice of the stage right above names it; a longer
        // label would widen the group beyond the stage.
        label:
            props.casting && !props.remoteNotice
                ? t('cast.unavailableWhileCasting', { name: t('nowPlaying.viewVisualization') })
                : t('nowPlaying.viewVisualization'),
        disabled: elsewhere.value,
    },
    {
        value: 'Lyrics',
        item: 'lyrics',
        icon: 'view-lyrics',
        label: t('nowPlaying.viewLyrics'),
        disabled: !hasLyrics.value,
    },
])

function selectMode(value: string): void {
    const mode = viewOptions.value.find((option) => option.value === value)?.value
    if (mode) {
        emit('selectMode', mode as PlayerViewMode)
    }
}

const contextMenu = useContextMenuStore()
const videoStage = ref<InstanceType<typeof VideoStage> | null>(null)
const stageVisualization = ref<InstanceType<typeof StageVisualization> | null>(null)

/** The module, the preset and the automatic change chosen in the controls of the visualization. */
function selectVisualizationModule(module: VisualizationSettings['module']): void {
    emit('updateVisualization', { module })
}

function toggleAutoChange(): void {
    emit('updateVisualization', { autoChange: !props.visualization.autoChange })
}

/** The shown view that has a full screen: the video or the visualization. */
function fullscreenView() {
    return props.view === 'video'
        ? videoStage.value
        : props.view === 'visualization'
          ? stageVisualization.value
          : null
}

/**
 * The menu of the current song with the entries of the stage: its views, full screen and, for
 * admins, where the song lies in its video.
 */
function openMenu(_: unknown, x: number, y: number): void {
    if (!props.track) {
        return
    }

    // In full screen the menu would lie behind the picture.
    const shown = fullscreenView()
    if (shown?.fullscreen) {
        return
    }

    contextMenu.open(
        {
            type: 'song',
            place: 'now-playing',
            tracks: [props.track],
            nowPlaying: {
                views: viewOptions.value.map((option) => ({
                    mode: option.value as PlayerViewMode,
                    available: !option.disabled,
                })),
                selected: selected.value,
                selectView: (mode) => emit('selectMode', mode),
                fullscreen: {
                    available: !!shown?.fullscreenAvailable,
                    active: !!shown?.fullscreen,
                    toggle: () => void shown?.toggleFullscreen(),
                },
            },
        },
        x,
        y,
    )
}

const trigger = useContextMenuTrigger(openMenu)

// The key F shows the video or the visualization in full screen and leaves it again; with the
// cover or the lyrics the shell shows the whole app in full screen instead. While the full-screen
// player covers the stage, it takes the key.
useShortcut('fullscreen', () => {
    const shown = fullscreenView()
    if (!props.track || !shown?.fullscreenAvailable || (props.covered && !shown.fullscreen)) {
        return false
    }

    void shown.toggleFullscreen()
})
</script>

<template>
    <div data-part="stage" :data-state="view" @keydown="trigger.onKeydown($event, null)">
        <div
            data-part="stage-views"
            @contextmenu="trigger.onContextmenu($event, null)"
            @pointerdown="trigger.onPointerdown($event, null)"
            @pointermove="trigger.onPointermove"
            @pointerup="trigger.cancel"
            @pointercancel="trigger.cancel"
            @pointerleave="trigger.cancel"
            @click.capture="trigger.onClickCapture"
        >
            <div
                data-part="stage-view"
                data-kind="cover"
                :data-state="view === 'cover' ? 'active' : undefined"
                :aria-hidden="view === 'cover' ? undefined : 'true'"
            >
                <LibraryCover
                    v-if="track?.id"
                    kind="track"
                    :id="track.id"
                    :available="track.hasCover ?? false"
                />
                <BaseCover v-else />
            </div>
            <div
                v-if="hasVideo"
                data-part="stage-view"
                data-kind="video"
                :data-state="videoViewState"
                :aria-hidden="view === 'video' ? undefined : 'true'"
            >
                <VideoStage
                    ref="videoStage"
                    :active="view === 'video'"
                    :ambient="ambient"
                    :diagnostics="videoDiagnostics"
                    :seek-seconds="videoSeekSeconds"
                    :position="filePosition"
                    :duration="fileDuration"
                    @seek="emit('jump', $event)"
                    @attach="emit('attachVideo', $event)"
                    @detach="emit('detachVideo', $event)"
                />
            </div>
            <div
                data-part="stage-view"
                data-kind="visualization"
                :data-state="view === 'visualization' ? 'active' : undefined"
                :aria-hidden="view === 'visualization' ? undefined : 'true'"
            >
                <StageVisualization
                    ref="stageVisualization"
                    :active="view === 'visualization' && !covered"
                    :audio="audio"
                    :settings="visualization"
                    @update="emit('updateVisualization', $event)"
                />
            </div>
            <div
                v-if="hasLyrics"
                data-part="stage-view"
                data-kind="lyrics"
                :data-state="view === 'lyrics' ? 'active' : undefined"
                :aria-hidden="view === 'lyrics' ? undefined : 'true'"
            >
                <LyricsStage
                    :lyrics="lyrics"
                    :active="view === 'lyrics'"
                    :playing="playing"
                    :position="position"
                    :duration="duration"
                    :clock="clock"
                    @seek="emit('seek', $event)"
                />
            </div>
        </div>
        <VisualizationControls
            v-if="view === 'visualization' && stageVisualization"
            :presets="stageVisualization.presetChoices"
            :preset="stageVisualization.preset"
            :color-schemes="stageVisualization.colorSchemeChoices"
            :color-scheme="stageVisualization.colorScheme"
            :settings="visualization"
            :fullscreen="stageVisualization.fullscreen"
            :fullscreen-available="stageVisualization.fullscreenAvailable"
            :active="!covered"
            @select-preset="stageVisualization.selectPreset"
            @select-color-scheme="stageVisualization.selectColorScheme"
            @select-module="selectVisualizationModule"
            @toggle-auto-change="toggleAutoChange"
            @toggle-fullscreen="stageVisualization.toggleFullscreen"
        />
        <p v-if="videoFailed && !elsewhere" data-part="stage-notice" role="status">
            {{ t('nowPlaying.videoFailed') }}
        </p>
        <p v-if="casting && castNotice" data-part="stage-notice" data-kind="cast" role="status">
            {{ castNotice }}
        </p>
        <p v-else-if="remoteNotice" data-part="stage-notice" data-kind="remote" role="status">
            {{ remoteNotice }}
        </p>
        <div v-if="track" data-part="stage-info">
            <p data-part="stage-title">{{ track.title }}</p>
            <p data-part="stage-subtitle">
                <ArtistNames
                    :artists="artistsOf(track)"
                    :fallback="t('library.unknownArtist')"
                    part="artist-link"
                /><template v-if="track.album?.title"
                    >{{ t('nowPlaying.albumSeparator') }}{{ track.album.title }}</template
                >
            </p>
            <RadioReasonNote v-if="reason" :reason="reason" />
        </div>
        <div v-else data-part="empty-state">
            <p data-part="empty-state-title">{{ t('nowPlaying.emptyTitle') }}</p>
            <p data-part="empty-state-text">{{ t('nowPlaying.emptyText') }}</p>
        </div>
        <div v-if="track" data-part="stage-actions">
            <BaseSegmentedControl
                item="stage-view"
                :label="t('nowPlaying.stageActions')"
                :options="viewOptions"
                :model-value="selected"
                @update:model-value="selectMode"
            />
            <ItemMenuButton @open="(x: number, y: number) => openMenu(null, x, y)" />
        </div>
    </div>
</template>
