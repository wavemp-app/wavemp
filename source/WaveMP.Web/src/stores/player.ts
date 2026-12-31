import { defineStore } from 'pinia'
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue'
import {
    type AudioFormat,
    type PlayerViewMode,
    type RadioStation,
    type SongSegment,
    type SoundSource,
    type Track,
    type TrackPlayback,
    type TrackSongSegments,
    type TrackVideoPlayback,
} from '@/api/generated/schema'
import { statusOf } from '@/api/problems'
import { CastEngine } from '@/casting/engine'
import type { CastLayer } from '@/casting/layer'
import { castMediaKind, castMediaOf, castsSoundInstead } from '@/casting/media'
import {
    nextRepeatMode,
    type PlaybackState,
    type PlayerMessage,
    type RepeatMode,
    type TransportState,
} from '@/components/shell/transport'
import { getHandoverState } from '@/devices/api'
import { runCommand, type CommandTarget, type RemoteAction } from '@/devices/commands'
import { CommandStatusObject } from '@/devices/protocol'
import { PlaybackPublisher } from '@/devices/publisher'
import { livePositionMilliseconds, radioFailureOf } from '@/devices/remote'
import { artistsOf, artistText, plainArtistSeparators } from '@/library/artists'
import { getLyrics } from '@/lyrics/api'
import type { TrackLyrics } from '@/lyrics/timing'
import {
    getAutoplayTracks,
    getPlayback,
    getRadioTracks,
    getVideoPlayback,
    recordPlay,
    recordSkip,
    reportNowPlaying,
} from '@/player/api'
import {
    autoplayBatchSize,
    autoplayContext,
    autoplayExcluded,
    autoplayMaxSkips,
    autoplayRefillBelow,
    autoplaySignature,
    insertAutoplay,
    isEndOfList,
    isPlaybackFresh,
    toAutoplayEntries,
    withoutUpcomingAutoplay,
    type AutoplayAnswerTrack,
    type AutoplayEntry,
} from '@/player/autoplay'
import {
    applyAudioSession,
    backgroundPathSupported,
    pageLifecycle,
    type PlaybackPath,
} from '@/player/backgroundAudio'
import { crossfadeDuration } from '@/player/crossfade'
import {
    AudioEngine,
    browserAudioEnvironment,
    isPlayRefused,
    sourceSwitchCrossfade,
    type DeckSource,
    type EngineEvents,
} from '@/player/engine'
import { browserAudioFormats } from '@/player/formats'
import { PlayHistoryTracker } from '@/player/history'
import {
    connectMediaSession,
    keepPlaybackState,
    refreshMediaSession,
    updateMediaSession,
    type MediaSessionArtwork,
    type MediaSessionState,
} from '@/player/mediaSession'
import { PlaybackPathEngine, type PathEngineOptions } from '@/player/pathEngine'
import {
    append,
    clearUpcoming,
    currentItem,
    emptyQueue,
    insertNext,
    jumpTo,
    move,
    moveNext,
    moveTo,
    nextIndex,
    playTracks,
    previousIndex,
    remove,
    setShuffle,
    withIndex,
    type Queue,
    type QueueItem,
} from '@/player/queue'
import {
    radioChoiceOf,
    radioExcluded,
    radioMaxTracks,
    radioPlayed,
    radioSkipped,
    type RadioChoice,
    type RadioFailure,
} from '@/player/radio'
import { replayGainFactor } from '@/player/replayGain'
import { fromSavedState, type PlayerSource, type RestoredState } from '@/player/resume'
import { shouldPreload, shouldRestart } from '@/player/scheduling'
import {
    filePosition,
    loudnessMatchFactor,
    mapPosition,
    skipWindow,
    songPosition,
    soundForView,
} from '@/player/songSegments'
import {
    browserSleepTimerClock,
    SleepTimer,
    sleepTimerOff,
    type SleepTimerClock,
    type SleepTimerMode,
    type SleepTimerState,
} from '@/player/sleepTimer'
import {
    VideoFollower,
    type FollowerClock,
    type VideoFollowerEvents,
    type VideoFollowerSource,
    type VideoMapping,
} from '@/player/videoFollower'
import { browserVideoFormats, type VideoFormats } from '@/player/videoFormats'
import { stageViewOf, type StageView, type VideoState } from '@/player/videoSync'
import { clampVolume, loadVolume, saveVolume, volumeToGain } from '@/player/volume'
import {
    loadVideoDiagnostics,
    saveVideoDiagnostics,
    type VideoDiagnosticsSnapshot,
} from '@/player/videoDiagnostics'
import { useCastStore } from './cast'
import { useCollectionStore } from './collection'
import { useCoversStore } from './covers'
import { devicesDependencies, useDevicesStore } from './devices'
import { useEqualizerStore } from './equalizer'
import { useSessionStore } from './session'

/**
 * What the store needs from the engine; tests replace the engine. The optional members are those
 * of the engine of the browser with its two playback paths (see PlaybackPathEngine); the engine of
 * a casting device has none of them.
 */
export type PlayerEngine = Pick<
    AudioEngine,
    | 'load'
    | 'prepare'
    | 'play'
    | 'pause'
    | 'stop'
    | 'seek'
    | 'setVolume'
    | 'setTrackGain'
    | 'setEqualizer'
    | 'fadeOut'
    | 'restoreOutput'
    | 'equalizerAvailable'
    | 'hasPrepared'
    | 'position'
    | 'analyser'
> & {
    /** The playback path that plays now. */
    readonly path?: PlaybackPath
    /** Whether the current track does not play (the browser may have stopped it). */
    readonly paused?: boolean
    /** The page went to the background or came back. */
    setPageHidden?(hidden: boolean): void
    /** Resumes the effects path within a gesture of the user (see PlaybackPathEngine). */
    resumeEffects?(): void
    /** Unlocks playback within a gesture of the user without playing anything. */
    unlock?(): void
    /**
     * Lets the audio elements start later without a gesture, within a gesture of the user (see
     * AudioEngine.unlockElements), so the next song can follow by itself.
     */
    unlockElements?(): void
    /** Whether an audio element may still need a gesture of the user to start. */
    readonly elementsLocked?: boolean
    /** Switches the current track to another source of the song (see AudioEngine.switchTo). */
    switchTo?(
        source: DeckSource,
        mapPosition: (position: number) => number,
        crossfadeSeconds?: number,
    ): Promise<boolean>
}

/** What the store tells the engine of the browser about its playback paths. */
export type PlayerEngineHooks = Pick<
    PathEngineOptions,
    'supported' | 'onPathChange' | 'onEffectsPending'
>

/** What the store needs from the video follower; tests replace it. */
export type PlayerVideoFollower = Pick<
    VideoFollower,
    | 'load'
    | 'unload'
    | 'setActive'
    | 'setOffset'
    | 'sync'
    | 'dispose'
    | 'allowPlayback'
    | 'setDiagnostics'
>

/** Parts of the browser the player uses; tests replace them. */
export const playerDependencies = {
    createEngine: (
        events: EngineEvents,
        hooks: PlayerEngineHooks = { supported: false },
    ): PlayerEngine => new PlaybackPathEngine(events, hooks),
    /** The engine while a casting device plays. */
    createCastEngine: (layer: CastLayer, events: EngineEvents): PlayerEngine =>
        new CastEngine(layer, events),
    /** Origin of the server as the browser reaches it; casting devices load absolute URLs. */
    origin: (): string => (typeof window === 'undefined' ? '' : window.location.origin),
    createVideoFollower: (
        element: HTMLVideoElement,
        clock: () => FollowerClock,
        events: VideoFollowerEvents,
    ): PlayerVideoFollower => new VideoFollower(element, clock, events),
    audioFormats: (): readonly AudioFormat[] => browserAudioFormats(),
    videoFormats: (): VideoFormats => browserVideoFormats(),
    random: (): number => Math.random(),
    now: (): number => Date.now(),
    mediaSession: true,
    /** Whether the browser has Web Audio, which the equalizer and the crossfade need. */
    webAudio: (): boolean => browserAudioEnvironment.webAudio !== false,
    /**
     * Whether the browser stops the audio graph in the background (iPhone and iPad), so the music
     * plays on there through the plain path, without equalizer, crossfade and visualization.
     */
    backgroundAudio: (): boolean => backgroundPathSupported(),
    sleepClock: browserSleepTimerClock as SleepTimerClock,
    /**
     * Whether an event of the page is a gesture of the user (a tap, click or key press of the user,
     * not one a script sent), within which the browser lets audio elements start.
     */
    userGesture: (event: Event): boolean => event.isTrusted,
}

/**
 * Sizes of the cover shown by the media session (lock screen, notifications, car displays); the
 * system picks the one that fits.
 */
const artworkSizes = [96, 192, 300, 600] as const

interface Loaded {
    readonly key: string
    /** The audio playback; for a casting device also the video playback. */
    readonly playback: TrackPlayback | TrackVideoPlayback
    readonly source: DeckSource
    /** The sound the player asked for (the server plays the other one when it is missing). */
    readonly sound: SoundSource
}

/** The sound a playback plays: the audio file unless it says otherwise. */
function soundOf(value: TrackPlayback | TrackVideoPlayback): SoundSource {
    return 'sound' in value && value.sound === 'Video' ? 'Video' : 'Audio'
}

/** Where the song lies in the file of a playback; the whole file without an analysis. */
function segmentOf(
    value: TrackPlayback | TrackVideoPlayback | null | undefined,
): SongSegment | null {
    return value?.songSegment ?? null
}

/**
 * The file a loaded track plays: the video (also when a casting device shows it) or the audio file.
 * Positions in the same file need no mapping between the song segments.
 */
function fileOf(value: Loaded): SoundSource {
    return value.source.cast?.kind === 'video' ? 'Video' : soundOf(value.playback)
}

/** Where the music plays: in the browser or on a casting device. */
type Output = 'local' | 'cast'

function isHls(value: TrackPlayback | TrackVideoPlayback): boolean {
    return value.method === 'Transcode' || value.protocol === 'Hls'
}

function seconds(milliseconds: number | null | undefined): number {
    return typeof milliseconds === 'number' && milliseconds > 0 ? milliseconds / 1000 : 0
}

/** All artists of the track as one text, e.g. "Bob Sinclar feat. K.Flay"; undefined without one. */
function artistOf(track: Track | undefined): string | undefined {
    return artistText(artistsOf(track), plainArtistSeparators) || undefined
}

/**
 * The player: the queue, the playback through the audio engine and the state the transport bar
 * shows. The server decides per track whether the browser plays the file directly or a transcoded
 * HLS stream; tracks that cannot be played or fail are skipped with a notice. Plays count for the
 * history once they were listened to long enough.
 *
 * The audio always leads, also for tracks with a video: the Now Playing stage shows the cover, the
 * video or the visualization of the current track, and switching between them never touches the
 * audio. The video plays muted and follows the position of the audio plus the offset of the track;
 * it is only loaded while the stage shows it.
 *
 * The equalizer and the crossfade of the profile apply through the engine; tracks only fade into
 * each other when one ends on its own. The sleep timer belongs to this device: it fades out and
 * pauses after a time, at the end of the track or at the end of the queue.
 *
 * Autoplay (see src/player/autoplay.ts): while it is on for the profile and repeat is off, the
 * server chooses songs that fit the list; they wait below the queue. When the list has ended, the
 * first one moves into the queue (marked as autoplay) and plays, early enough to fade into it or
 * play it without a gap, and more songs load before the waiting ones run out. Adding songs to the
 * queue, repeat or turning autoplay off takes back the songs autoplay put after the current one.
 *
 * While a casting device is connected (see src/casting), the device plays instead of the browser:
 * the queue and the controls stay here, the device gets one track after the other (its video while
 * the video view is chosen), and equalizer, crossfade, ReplayGain and the visualization rest. A
 * change of the view loads the video or the sound on the device at the same moment of the song,
 * the sound of a video at the level of the audio file; songs with only a video skip their intro and
 * outro outside the video view there as well.
 *
 * On iPhone and iPad the browser stops the audio graph in the background: there the engine plays
 * on through plain audio elements while the page is hidden (see src/player/pathEngine.ts), and
 * equalizer, crossfade and visualization pause until it returns. Back in the foreground, a playback
 * the browser stopped meanwhile shows paused, and a paused track whose stream URL expired loads
 * again; play also loads such a track again instead of resuming the expired URL.
 *
 * With the devices of the profile (see src/stores/devices.ts), this player is either the one that
 * plays (local) or a remote of the active device. As the active device it publishes its state:
 * at once for play, pause, stop, a new song, a seek and the switches, shortly after changes of the
 * queue, throttled while the volume moves and every 10 seconds while it plays; a user action that
 * starts playback while another device is active takes playback over (claim). Commands of remotes
 * run through the same functions as the actions of its own user. As a remote, every command goes
 * to the active device instead, the queue shows the live queue and the state the live playback,
 * and the local engine, autoplay, video and visualization rest. When the active device closes or
 * forbids remote control, its state waits here paused with the notice where it comes from; a
 * hand-over to this device loads the saved state of the profile and plays it.
 */
export const usePlayerStore = defineStore('player', () => {
    const session = useSessionStore()
    const covers = useCoversStore()
    const equalizer = useEqualizerStore()
    const cast = useCastStore()
    const devices = useDevicesStore()

    const queue = shallowRef<Queue>(emptyQueue)
    const playback = ref<PlaybackState>('idle')
    const loading = ref(false)
    const position = ref(0)
    const duration = ref(0)
    const repeat = ref<RepeatMode>('off')
    const message = ref<PlayerMessage | null>(null)
    const storedVolume = loadVolume()
    const volume = ref(storedVolume.volume)
    const muted = ref(storedVolume.muted)
    /** The cover of the current track in the sizes of the media session, once loaded. */
    const artwork = shallowRef<readonly MediaSessionArtwork[]>([])
    /** The video element of the Now Playing stage, while the stage is open. */
    const videoElement = shallowRef<HTMLVideoElement | null>(null)
    /** State of the video of the current track. */
    const videoState = ref<VideoState>('idle')
    /** Whether this device shows the diagnostics of the video (a developer setting). */
    const videoDiagnosticsEnabled = ref(loadVideoDiagnostics())
    /** The diagnostics of the current video while they are shown; null otherwise. */
    const videoDiagnostics = shallowRef<VideoDiagnosticsSnapshot | null>(null)
    /** Whether the page is visible; a hidden page shows no video. */
    const pageVisible = ref(
        typeof document === 'undefined' || document.visibilityState !== 'hidden',
    )
    /** Whether the page is in the background, as the playback paths of the engine know it. */
    let pageHidden = !pageVisible.value
    /**
     * Whether the video shows in the native full screen with its own controls (iPhone and iPad);
     * it stays shown there, also when the browser reports the page as hidden meanwhile.
     */
    const videoOwnControls = ref(false)
    /**
     * Whether the browser stops the audio graph in the background (iPhone and iPad): the music then
     * plays on there through the plain path, without equalizer, crossfade and visualization.
     */
    const backgroundAudio = playerDependencies.backgroundAudio()
    /** The playback path of the browser: effects (through Web Audio) or plain (audio elements). */
    const audioPath = ref<PlaybackPath>('effects')
    /** Whether the equalizer can shape the sound in this browser. */
    const localEqualizer = ref(playerDependencies.webAudio())
    /** Whether a casting device plays the music. */
    const casting = computed(() => cast.connected)
    /** Whether this device controls the active device of the profile instead of playing. */
    const remote = computed(() => devices.remote)
    /** Whether the equalizer, crossfade and ReplayGain apply: not while casting or remote. */
    const equalizerAvailable = computed(
        () => localEqualizer.value && !casting.value && !remote.value,
    )
    /**
     * The output of the player (after volume and equalizer) for the visualizations; null without Web
     * Audio and before the first playback, which builds the audio graph.
     */
    const analyser = shallowRef<AnalyserNode | null>(null)
    /** The sleep timer and the seconds until a timer with a duration ends. */
    const sleepTimer = ref<SleepTimerState>(sleepTimerOff)
    const sleepRemaining = ref(0)
    /**
     * Where the song lies in the file the engine plays for the current track (an intro and outro of
     * a music video, parts it lacks or adds); null for the whole file. The lyrics follow the song.
     */
    const soundSegment = shallowRef<SongSegment | null>(null)
    /** The lyrics of the current track; null while they load and for tracks without lyrics. */
    const lyrics = shallowRef<TrackLyrics | null>(null)
    /** The songs autoplay plays after the list, in their order. */
    const autoplay = shallowRef<readonly AutoplayEntry[]>([])
    /** Whether songs of autoplay are being requested. */
    const autoplayLoading = ref(false)
    /** Where the list in the queue came from; null for single songs. */
    const listSource = shallowRef<PlayerSource | null>(null)
    /** The radio this device plays; null while none plays here. */
    const ownRadio = shallowRef<RadioChoice | null>(null)
    /** Whether the radio of this device waits for its first songs to start. */
    const ownRadioStarting = ref(false)
    /**
     * Why the last radio of this device could not start (it had no songs or its request failed),
     * or as a remote why the active device did not accept the start; null otherwise.
     */
    const ownRadioFailure = ref<RadioFailure | null>(null)

    /**
     * The running radio: the one this device plays, or as a remote the one the active device plays
     * (from its live state); null while none plays.
     */
    const radio = computed<RadioChoice | null>(() =>
        remote.value ? radioChoiceOf(devices.live?.radio) : ownRadio.value,
    )
    /**
     * Whether the running radio waits for its first songs to start: the one of this device, or as a
     * remote the one the active device starts.
     */
    const radioStarting = computed(() =>
        remote.value
            ? radio.value !== null && devices.live?.radioStarting === true
            : ownRadioStarting.value,
    )
    /**
     * Why the last radio could not start: the one of this device, or as a remote the one the active
     * device could not start (from its live state) or did not accept; null otherwise.
     */
    const radioFailure = computed<RadioFailure | null>(() =>
        remote.value
            ? (ownRadioFailure.value ?? radioFailureOf(devices.live))
            : ownRadioFailure.value,
    )
    const current = computed<QueueItem | undefined>(() => currentItem(queue.value))
    const shuffle = computed(() => queue.value.shuffle)
    const hasVideo = computed(() => current.value?.track.hasVideo === true)
    /** The view mode chosen by the profile. */
    const viewMode = computed<PlayerViewMode>(() => session.playerViewMode)
    /** What the stage shows: the video only once it is ready at the right position. */
    /** Whether the current track has lyrics (loaded). */
    const hasLyrics = computed(
        () =>
            lyrics.value !== null &&
            current.value !== undefined &&
            lyrics.value.trackId === current.value.track.id,
    )
    /**
     * What the stage shows. While casting it shows the cover instead of the video (the device shows
     * it) and of the visualization (the browser does not hear the music).
     */
    const stageView = computed<StageView>(() => {
        const view = stageViewOf(viewMode.value, hasVideo.value, videoState.value, hasLyrics.value)
        return (casting.value || remote.value) && (view === 'visualization' || view === 'video')
            ? 'cover'
            : view
    })
    /**
     * Whether the video element lies in another window than the app, the floating mini player:
     * that window stays above the others, so its video keeps playing while the app is hidden.
     */
    const videoInOtherWindow = computed(() => {
        const owner = videoElement.value?.ownerDocument
        return !!owner && typeof document !== 'undefined' && owner !== document
    })
    /** Whether the video of the current track is to be shown. */
    const videoWanted = computed(
        () =>
            videoElement.value !== null &&
            hasVideo.value &&
            viewMode.value === 'Video' &&
            (pageVisible.value || videoInOtherWindow.value || videoOwnControls.value) &&
            !casting.value &&
            !remote.value,
    )
    /**
     * The songs waiting below the queue as Now Playing lists them: those of autoplay or of the radio
     * of this device, or as a remote those the radio of the active device keeps waiting.
     */
    const waiting = computed<readonly AutoplayEntry[]>(() =>
        remote.value ? devices.waiting : autoplay.value,
    )
    /** The songs of the list autoplay goes on from. */
    const autoplayList = computed(() => autoplayContext(queue.value))
    /**
     * Whether autoplay goes on after the list: on for the profile, repeat off and a list to follow.
     * A running radio goes on the same way, also while autoplay is off for the profile.
     */
    const autoplayActive = computed(
        () =>
            repeat.value === 'off' &&
            !remote.value &&
            (ownRadio.value !== null ||
                (session.autoplay.enabled && autoplayList.value.length > 0)),
    )

    let engine: PlayerEngine | null = null
    /** The engine of the casting device, created with the first connection. */
    let castEngine: PlayerEngine | null = null
    /** Where the music plays; events of the other engine are ignored. */
    let output: Output = 'local'
    let follower: PlayerVideoFollower | null = null
    /**
     * The video elements that want to show the video, the newest last: the stage of Now Playing
     * and the mini player. Only the newest one shows it; when it goes, the one before takes over.
     */
    const videoElements: HTMLVideoElement[] = []
    /** The queue entry whose video is loaded or requested. */
    let videoKey: string | null = null
    /** Increases with every request of a video, so late answers are ignored. */
    let videoGeneration = 0
    /** The entry whose failed video was already requested once more. */
    let videoRetried: string | null = null
    /** Where the song lies in the loaded video; null for the whole file. */
    let videoSegment: SongSegment | null = null
    /** Increases with every switch of the sound, so late answers are ignored. */
    let soundGeneration = 0
    /** The loaded track and its playback; null while loading or idle. */
    let loaded: Loaded | null = null
    /** Where the user moved the track while it was still loading; it starts there once loaded. */
    let seekWhileLoading: number | null = null
    /** The track prepared on the other deck. */
    let prepared: Loaded | null = null
    let preparing: string | null = null
    /** Increases with every new track, so late answers of older requests are ignored. */
    let generation = 0
    /** Tracks skipped in a row; stops when the whole queue failed. */
    let skipped = 0
    let retried: string | null = null
    /**
     * The entry of a restored state that waits paused and was not played yet. When it cannot be
     * loaded (a request canceled by a reload, a server error), the player waits at it instead of
     * moving on: nothing played, so the saved state must not change. Play requests it again.
     */
    let restoredKey: string | null = null
    let artworkHeld: { id: string; version: string | undefined } | null = null
    /** Increases with every new list of autoplay, so late answers for an older list are ignored. */
    let autoplayGeneration = 0
    /** The running request of autoplay songs. */
    let autoplayRequest: Promise<void> | null = null
    /** Whether the server had no more songs for the list; more are requested for the next list. */
    let autoplayExhausted = false
    /** Songs the user removed from autoplay or skipped there; they do not come back for this list. */
    const autoplayDismissed = new Set<string>()
    /** Playbacks autoplay already brought for its songs in the queue, by key; each is used once. */
    const autoplayPlaybacks = new Map<string, TrackPlayback>()
    /** Increases with every radio started, so the waiting songs follow a new radio of the same kind. */
    let radioRun = 0
    /** The songs of the running radio the user skipped, the oldest first. */
    let radioSkippedIds: string[] = []

    const history = new PlayHistoryTracker(
        (trackId, playedAt) => recordPlay(trackId, playedAt),
        undefined,
        (trackId) => reportNowPlaying(trackId),
    )

    const engineEvents: EngineEvents = {
        timeupdate: onTimeUpdate,
        playing: () => {
            analyser.value = output === 'local' ? (engine?.analyser ?? null) : null
            playback.value = 'playing'
            loading.value = false
            skipped = 0
            clearBlocked()
        },
        paused: (bySystem) => {
            // Loading a new source pauses the element as well; that is no pause of the user. A
            // pause of the system (headphones taken out, a call) pauses the player in every state.
            if (playback.value === 'playing' && (!loading.value || bySystem === true)) {
                playback.value = 'paused'
                loading.value = false
            }
        },
        // The system gave the play of the lock screen or the headphones to the audio graph.
        systemPlay: () => {
            if (playback.value === 'paused') {
                play()
            }
        },
        outputLost: () => {
            // Nothing is heard and nothing could take over: the player waits and says so.
            playback.value = 'paused'
            loading.value = false
            message.value = 'interrupted'
        },
        waiting: () => {
            // Only a playing track waits for data; a paused one does not load.
            if (playback.value === 'playing') {
                loading.value = true
            }
        },
        ended: onEnded,
        advanced: onAdvanced,
        error: onError,
    }

    /** The events of the engine of an output; only those of the current output count. */
    function eventsOf(source: Output): EngineEvents {
        const when =
            <T extends unknown[]>(handler: ((...args: T) => void) | undefined) =>
            (...args: T): void => {
                if (output === source) {
                    handler?.(...args)
                }
            }
        return {
            timeupdate: when(engineEvents.timeupdate),
            playing: when(engineEvents.playing),
            paused: when(engineEvents.paused),
            waiting: when(engineEvents.waiting),
            ended: when(engineEvents.ended),
            advanced: when(engineEvents.advanced),
            error: when(engineEvents.error),
            systemPlay: when(engineEvents.systemPlay),
            outputLost: when(engineEvents.outputLost),
        }
    }

    function outputGain(): number {
        return volumeToGain({ volume: volume.value, muted: muted.value })
    }

    const sleepClock = playerDependencies.sleepClock
    let sleepTicker: number | null = null
    const sleep = new SleepTimer(
        {
            fadeOut: (seconds) => runningEngine()?.fadeOut(seconds),
            restore: () => runningEngine()?.restoreOutput(),
            pause: () => pause(),
            changed: (value) => {
                sleepTimer.value = value
                updateSleepTicker()
            },
        },
        () => session.sleepTimer.fadeSeconds,
        sleepClock,
    )

    function getEngine(): PlayerEngine {
        if (!engine) {
            const created = playerDependencies.createEngine(eventsOf('local'), {
                supported: backgroundAudio,
                onPathChange: (path) => {
                    audioPath.value = path
                },
                onEffectsPending: awaitGesture,
            })
            engine = created
            created.setEqualizer(equalizer.output, equalizer.layout)
            if (pageHidden) {
                created.setPageHidden?.(true)
            }

            audioPath.value = created.path ?? 'effects'
        }

        engine.setVolume(outputGain())
        return engine
    }

    function getCastEngine(): PlayerEngine {
        castEngine ??= playerDependencies.createCastEngine(cast.layer, eventsOf('cast'))
        return castEngine
    }

    /** The engine of the current output. */
    function activeEngine(): PlayerEngine {
        return output === 'cast' ? getCastEngine() : getEngine()
    }

    /** The engine of the current output, if it was created. */
    function runningEngine(): PlayerEngine | null {
        return output === 'cast' ? castEngine : engine
    }

    /** Events of a gesture of the user that allow the browser to resume the audio graph. */
    const gestureEvents = ['touchend', 'click', 'keydown'] as const
    let awaitingGesture = false

    /**
     * The effects path waits for a gesture of the user (true; the browser kept its audio graph
     * suspended on the return to the foreground) or no longer (false): the next tap, click or key
     * press anywhere on the page resumes it.
     */
    function awaitGesture(pending: boolean): void {
        if (typeof document === 'undefined' || pending === awaitingGesture) {
            return
        }

        awaitingGesture = pending
        for (const name of gestureEvents) {
            if (pending) {
                document.addEventListener(name, onGesture, { capture: true, passive: true })
            } else {
                document.removeEventListener(name, onGesture, { capture: true })
            }
        }
    }

    function onGesture(): void {
        awaitGesture(false)
        engine?.resumeEffects?.()
    }

    /**
     * Every tap, click or key press of the user lets the audio elements of the browser start later
     * without a gesture, until all of them may (see AudioEngine.unlockElements): WebKit (iPhone, iPad
     * and Safari) refuses to start an element that never loaded or played within a gesture, so the
     * next song would stay paused when it takes over at the end of the current one. It runs before
     * the page handles the gesture, on its own events, so the gesture of the user still counts.
     */
    function followUnlockGestures(): () => void {
        const options = { capture: true, passive: true } as const
        const stop = (): void => {
            for (const name of gestureEvents) {
                document.removeEventListener(name, onUnlockGesture, options)
            }
        }
        function onUnlockGesture(event: Event): void {
            if (!playerDependencies.userGesture(event)) {
                return
            }

            const player = getEngine()
            player.unlockElements?.()
            if (player.elementsLocked !== true) {
                stop()
            }
        }
        for (const name of gestureEvents) {
            document.addEventListener(name, onUnlockGesture, options)
        }

        return stop
    }

    /**
     * Whether the signed stream URL of the loaded track expired (or is about to): the browser can no
     * longer load from it, so the track is requested again before it plays on.
     */
    function loadedExpired(): boolean {
        const value = loaded?.playback
        return (
            output === 'local' &&
            !!value?.expiresAt &&
            !isPlaybackFresh(value as TrackPlayback, playerDependencies.now())
        )
    }

    /**
     * The page came back to the foreground. The browser may have stopped the playback in the
     * background (iPhone and iPad after a long interruption, or a play on the lock screen that never
     * started): the player then pauses at its position. A paused track whose stream URL expired
     * meanwhile loads again, paused at its position, so the next tap plays it at once.
     */
    function reconcileAfterReturn(): void {
        if (!reconcilePlayback() || !engine) {
            return
        }

        if (playback.value === 'paused' && loadedExpired()) {
            engine.stop()
            void startCurrent(false, position.value)
        }
    }

    /**
     * Shows the state the engine of the browser really has: paused when the browser stopped the
     * track without telling the page, playing when it plays although the player shows it paused
     * (e.g. after the native full screen of the video, where the system plays and pauses as well).
     * Returns whether a loaded track of this browser was checked.
     */
    function reconcilePlayback(): boolean {
        if (output !== 'local' || remote.value || !loaded || !engine) {
            return false
        }

        if (!loading.value) {
            if (playback.value === 'playing' && engine.paused === true) {
                pauseHere()
            } else if (playback.value === 'paused' && engine.paused === false) {
                playback.value = 'playing'
            }
        }

        return true
    }

    /** Starts the engine and notes whether its equalizer works (only the browser has one). */
    async function startEngine(player: PlayerEngine): Promise<void> {
        await player.play()
        if (player === engine) {
            localEqualizer.value = player.equalizerAvailable
        }
    }

    /**
     * Whether the current entry is the last one of the list in the order of the queue, without
     * repeat; songs of autoplay do not count, so the sleep timer stops at the end of the list.
     */
    function isLastEntry(): boolean {
        return isEndOfList(queue.value)
    }

    /** Counts down the seconds of a timer with a duration; also checks it while nothing plays. */
    function updateSleepTicker(): void {
        const { mode, endsAt } = sleepTimer.value
        if (mode !== 'duration' || endsAt === null) {
            if (sleepTicker !== null) {
                sleepClock.clearTimeout(sleepTicker)
                sleepTicker = null
            }

            sleepRemaining.value = 0
            return
        }

        sleepRemaining.value = Math.max(0, Math.ceil((endsAt - sleepClock.now()) / 1000))
        if (sleepTicker === null) {
            const tick = (): void => {
                sleepTicker = null
                sleep.check()
                updateSleepTicker()
            }
            sleepTicker = sleepClock.setTimeout(tick, 1000)
        }
    }

    /**
     * The gain of a playback: its ReplayGain, and for the sound of a video the difference to the
     * loudness of the audio file of the track, so both sources play at the same level.
     */
    function gainOf(value: TrackPlayback | TrackVideoPlayback | null | undefined): number {
        const replayGain = replayGainFactor(
            session.replayGain,
            value && 'replayGain' in value ? value.replayGain : undefined,
        )
        const match = value && 'loudnessMatchDb' in value ? value.loudnessMatchDb : undefined
        return replayGain * loudnessMatchFactor(match)
    }

    /**
     * Whether a playback skips intro and outro: the sound of a video played for the cover, the
     * visualization or the lyrics (the track has no audio file), with the setting of the profile.
     */
    function skipsIntroAndOutro(
        value: TrackPlayback | TrackVideoPlayback,
        wanted: SoundSource,
    ): boolean {
        return wanted === 'Audio' && soundOf(value) === 'Video' && session.video.skipIntroAndOutro
    }

    function sourceOf(value: TrackPlayback, wanted: SoundSource = 'Audio'): DeckSource | null {
        if (!value.streamUrl) {
            return null
        }

        const window = skipWindow(segmentOf(value), skipsIntroAndOutro(value, wanted))
        const source: DeckSource = {
            url: value.streamUrl,
            gain: gainOf(value),
            ...(isHls(value) ? { hls: true } : {}),
            ...(window && window.start > 0 ? { start: window.start } : {}),
            ...(window?.end !== undefined ? { end: window.end } : {}),
        }
        return source
    }

    /** Sets the loaded track and the segment of its sound, which the lyrics follow. */
    function setLoaded(value: Loaded | null): void {
        loaded = value
        soundSegment.value = value ? segmentOf(value.playback) : null
    }

    /** The sound the player wants for an entry in the current view. */
    function soundWantedFor(item: QueueItem): SoundSource {
        return soundForView(viewMode.value, item.track.hasVideo === true)
    }

    function videoSourceOf(value: TrackVideoPlayback | undefined): VideoFollowerSource | null {
        if (!value?.streamUrl) {
            return null
        }

        return isHls(value) ? { url: value.streamUrl, hls: true } : { url: value.streamUrl }
    }

    /** The playback of an entry for the current output, or the notice why it cannot play. */
    async function fetchPlayback(item: QueueItem): Promise<Loaded | PlayerMessage> {
        try {
            return output === 'cast'
                ? await fetchCastPlayback(item)
                : await fetchLocalPlayback(item)
        } catch (error) {
            const status = statusOf(error)
            return status === undefined || status >= 500 ? 'failed' : 'unavailable'
        }
    }

    async function fetchLocalPlayback(item: QueueItem): Promise<Loaded | PlayerMessage> {
        const sound = soundWantedFor(item)
        const known = autoplayPlaybacks.get(item.key)
        autoplayPlaybacks.delete(item.key)
        // Autoplay brings the playback of the audio file (of the video for songs without one); the
        // video view asks for the sound of the video when the song has both.
        const fits =
            !!known &&
            (sound === 'Audio' || soundOf(known) === sound || item.track.hasAudio === false)
        const result =
            fits && isPlaybackFresh(known, playerDependencies.now())
                ? known
                : await getPlayback(item.track.id ?? '', playerDependencies.audioFormats(), sound)
        const source = result ? sourceOf(result, sound) : null
        return result && source ? { key: item.key, playback: result, source, sound } : 'unsupported'
    }

    /**
     * The playback for the casting device, decided by its formats: the video of the track while the
     * video view is chosen and the track has one, otherwise its sound. A video without sound gives
     * way to the audio file, which the browser plays beside it as well (see castsSoundInstead). The
     * sound of the video of a song without an audio file skips intro and outro with the setting, as
     * in the browser.
     */
    async function fetchCastPlayback(item: QueueItem): Promise<Loaded | PlayerMessage> {
        const track = item.track
        const id = track.id ?? ''
        const formats = cast.layer.formats()
        let kind = castMediaKind(viewMode.value, track.hasVideo === true)
        let result: TrackPlayback | TrackVideoPlayback | undefined
        if (kind === 'video') {
            const video = await getVideoPlayback(id, formats.video, 'Cast')
            result = video
            if (video && castsSoundInstead(video, track)) {
                kind = 'audio'
            }
        }

        if (kind === 'audio') {
            result = await getPlayback(id, formats.audio, undefined, 'Cast')
        }

        const media = result ? castMediaOf(result, kind, track, playerDependencies.origin()) : null
        if (!result || !media) {
            return 'unsupported'
        }

        const window =
            kind === 'audio'
                ? skipWindow(segmentOf(result), skipsIntroAndOutro(result, 'Audio'))
                : null
        return {
            key: item.key,
            playback: result,
            source: {
                url: media.url,
                gain: 1,
                cast: media,
                ...(window && window.start > 0 ? { start: window.start } : {}),
                ...(window?.end !== undefined ? { end: window.end } : {}),
            },
            sound: kind === 'video' ? 'Video' : 'Audio',
        }
    }

    function forgetPrepared(): void {
        prepared = null
        preparing = null
        runningEngine()?.prepare(null)
    }

    /**
     * Loads the current entry and plays it (autoplay) or waits paused at the position. The position
     * belongs to the file of `before` when given (the playback of the other output): it moves to the
     * same moment of the song in the file that loads now. With fade, a song playing in the browser
     * fades into the entry with the short crossfade of a switch of the source (see fadeInto).
     */
    async function startCurrent(
        autoplay = true,
        startPosition = 0,
        before: Loaded | null = null,
        fade = false,
    ): Promise<void> {
        const item = current.value
        const token = ++generation
        // Any other load ends the wait of the restored entry.
        if (autoplay || item?.key !== restoredKey) {
            restoredKey = null
        }

        forgetPrepared()
        setLoaded(null)
        seekWhileLoading = null
        history.stop()
        if (!item) {
            reset()
            return
        }

        loading.value = true
        position.value = startPosition
        duration.value = seconds(item.track.durationMilliseconds)
        playback.value = autoplay ? 'playing' : 'paused'

        const result = await fetchPlayback(item)
        if (token !== generation) {
            return
        }

        // Paused while loading: the track waits.
        const shouldPlay = autoplay && playback.value === 'playing'
        if (typeof result === 'string') {
            skip(result, shouldPlay)
            return
        }

        if (shouldPlay && fade && (await fadeInto(item, result, token))) {
            return
        }

        if (token !== generation) {
            return
        }

        setLoaded(result)
        duration.value = seconds(result.playback.durationMilliseconds) || duration.value
        // A seek of the user while the track loaded wins over the position it was started at; a
        // skipped intro moves the start of the track.
        const from =
            before && startPosition ? positionIn(before, result, startPosition) : startPosition
        const at = seekWhileLoading ?? (from || result.source.start || 0)
        seekWhileLoading = null
        position.value = at
        const player = activeEngine()
        player.load(result.source, at)
        history.start(item.track.id ?? '', at)
        if (shouldPlay) {
            playback.value = 'playing'
            await startEngine(player)
        } else {
            playback.value = 'paused'
            loading.value = false
        }
    }

    /**
     * Starts the entry while the song before it still plays in the browser: the new song loads on
     * the other deck and fades in with the short crossfade of a switch of the source while the old
     * one fades out (see AudioEngine.switchTo). Until then the old song plays on, and its time and
     * its end move nothing. A pause meanwhile leaves the entry paused at its start. False when it
     * does not apply (casting, or nothing plays in the browser); the entry then loads as usual.
     */
    async function fadeInto(item: QueueItem, result: Loaded, token: number): Promise<boolean> {
        const player = activeEngine()
        if (output !== 'local' || !player.switchTo || player.paused !== false) {
            return false
        }

        const at = seekWhileLoading ?? (result.source.start || 0)
        seekWhileLoading = null
        position.value = at
        duration.value = seconds(result.playback.durationMilliseconds) || duration.value
        const switched = await player.switchTo(result.source, () => at, sourceSwitchCrossfade)
        if (token !== generation) {
            return true
        }

        setLoaded(result)
        history.start(item.track.id ?? '', at)
        if (!switched) {
            player.load(result.source, at)
        } else if (seekWhileLoading !== null) {
            player.seek(seekWhileLoading)
        }

        seekWhileLoading = null
        if (playback.value === 'playing') {
            await startEngine(player)
        } else {
            loading.value = false
        }

        return true
    }

    /** Shows the notice and moves on to the next entry, unless every entry failed. */
    function skip(notice: PlayerMessage, autoplay: boolean): void {
        if (!autoplay && restoredKey !== null && current.value?.key === restoredKey) {
            waitAtRestored()
            return
        }

        message.value = notice
        loading.value = false
        skipped++
        let next = nextIndex(queue.value, repeat.value, false)
        if (next === null && skipped <= autoplayMaxSkips) {
            next = promoteAutoplay()
        }

        if (next === null || skipped >= queue.value.items.length) {
            skipped = 0
            stopPlayback()
            return
        }

        queue.value = withIndex(queue.value, next)
        void startCurrent(autoplay)
    }

    /**
     * The restored entry could not be loaded: it waits paused at its position without a notice
     * (nothing was skipped, and a canceled request needs none); play requests it again.
     */
    function waitAtRestored(): void {
        forgetPrepared()
        setLoaded(null)
        history.stop()
        runningEngine()?.stop()
        loading.value = false
        playback.value = 'paused'
    }

    function onTimeUpdate(time: number, length: number): void {
        // While the next track loads, the time of the previous one is not its position.
        if (!loaded) {
            return
        }

        position.value = time
        if (length > 0) {
            duration.value = length
        }

        history.progress(time, duration.value)
        sleep.check()
        if (duration.value > 0) {
            sleep.progress(duration.value - time, isLastEntry())
        }

        if (shouldPreload(time, duration.value)) {
            void prepareNext()
        }
    }

    /** Seconds the current track fades into the entry; 0 plays it gapless. */
    function crossfadeInto(item: QueueItem): number {
        const track = current.value?.track
        return track ? crossfadeDuration(session.crossfade, track, item.track, duration.value) : 0
    }

    /**
     * Loads the next entry on the other deck, so it starts without a gap or fades in. Nothing is
     * prepared when the sleep timer stops after the current track. At the end of the list, the next
     * song of autoplay moves into the queue now, so it can follow the same way.
     */
    async function prepareNext(): Promise<void> {
        if (output === 'cast' || !loaded || sleep.stopsAfterCurrent(isLastEntry())) {
            return
        }

        let index = nextIndex(queue.value, repeat.value, true)
        if (index === null && playback.value === 'playing') {
            index = promoteAutoplay()
        }

        const item = index === null ? undefined : queue.value.items[index]
        if (!item || prepared?.key === item.key || preparing === item.key) {
            return
        }

        preparing = item.key
        const token = generation
        const result = await fetchPlayback(item)
        if (token !== generation || preparing !== item.key) {
            return
        }

        preparing = null
        if (typeof result === 'string') {
            // It fails again when it is due and is skipped then.
            return
        }

        prepared = result
        const crossfade = crossfadeInto(item)
        getEngine().prepare(crossfade > 0 ? { ...result.source, crossfade } : result.source)
    }

    function onAdvanced(): void {
        const next = prepared
        prepared = null
        const index = next ? queue.value.items.findIndex((item) => item.key === next.key) : -1
        if (!next || index < 0) {
            return
        }

        generation++
        queue.value = withIndex(queue.value, index)
        setLoaded(next)
        retried = null
        message.value = null
        position.value = next.source.start ?? 0
        duration.value = seconds(next.playback.durationMilliseconds)
        history.start(queue.value.items[index]?.track.id ?? '')
    }

    /**
     * The sleep timer stops after the track that ended: at the end of the queue the last track stays,
     * otherwise the next entry waits paused at its start, so play goes on with it.
     */
    function stopForSleep(): void {
        const index =
            sleep.state.mode === 'endOfTrack' ? nextIndex(queue.value, repeat.value, true) : null
        history.stop()
        if (index === null) {
            playback.value = 'paused'
            loading.value = false
        } else {
            queue.value = withIndex(queue.value, index)
            void startCurrent(false)
        }

        sleep.trackEnded()
    }

    function onEnded(): void {
        // While the next track loads, the end of the previous one moves nothing on: after a jump
        // in the queue in the last moments of a song, the queue would otherwise move on from the
        // chosen entry to the one after it.
        if (!loaded) {
            return
        }

        if (sleep.stopsAfterCurrent(isLastEntry())) {
            stopForSleep()
            return
        }

        const index = nextIndex(queue.value, repeat.value, true) ?? promoteAutoplay()
        if (index !== null) {
            queue.value = withIndex(queue.value, index)
            void startCurrent(true)
            return
        }

        history.stop()
        const request = autoplayActive.value ? autoplayRequest : null
        if (request) {
            // Autoplay is still choosing its songs: the first one plays once it has them.
            const token = generation
            playback.value = 'playing'
            loading.value = true
            void request.then(() => {
                if (token === generation && playback.value === 'playing') {
                    continueWithAutoplay()
                }
            })
            return
        }

        // The end of the queue: the last track stays, play starts it again.
        playback.value = 'paused'
        loading.value = false
    }

    /** Plays the next song of autoplay after the list has ended, or stops at the end. */
    function continueWithAutoplay(): void {
        const index = promoteAutoplay()
        if (index === null) {
            playback.value = 'paused'
            loading.value = false
            return
        }

        queue.value = withIndex(queue.value, index)
        void startCurrent(true)
    }

    function onError(error: unknown): void {
        const item = current.value
        const wasPlaying = playback.value === 'playing'
        if (isPlayRefused(error)) {
            // The browser refused to start the track without a gesture of the user. A track that
            // should play (the next one at the end of the current one) does not pause silently:
            // the player says so, and play starts it.
            playback.value = 'paused'
            loading.value = false
            if (wasPlaying) {
                message.value = 'blocked'
            }

            return
        }

        // A stream URL may have expired while paused: load the track once more at its position.
        if (item && retried !== item.key) {
            retried = item.key
            void startCurrent(wasPlaying, position.value)
            return
        }

        retried = null
        skip('failed', wasPlaying)
    }

    /**
     * The notice that the browser refused to start the track, or that its sound was interrupted
     * and could not be restored, ends once it plays or the user acts.
     */
    function clearBlocked(): void {
        if (message.value === 'blocked' || message.value === 'interrupted') {
            message.value = null
        }
    }

    function reset(): void {
        clearBlocked()
        loading.value = false
        playback.value = 'idle'
        position.value = 0
        duration.value = current.value ? seconds(current.value.track.durationMilliseconds) : 0
    }

    function stopPlayback(): void {
        generation++
        forgetPrepared()
        setLoaded(null)
        history.stop()
        runningEngine()?.stop()
        reset()
    }

    /**
     * Replaces the queue with the tracks and plays the one at start. The source names the album,
     * artist or playlist the tracks come from.
     */
    function playTrackList(
        tracks: readonly Track[],
        start = 0,
        options: { shuffle?: boolean; source?: PlayerSource } = {},
    ): void {
        if (delegated({ kind: 'playTracks', tracks, start, ...options })) {
            return
        }

        endRadio()
        ownRadioFailure.value = null
        const shuffled = options.shuffle ?? queue.value.shuffle
        queue.value = playTracks(tracks, start, shuffled, playerDependencies.random)
        listSource.value = options.source ?? null
        message.value = null
        skipped = 0
        retried = null
        restoredKey = null
        void startCurrent(true)
    }

    /** Without a current track, the first new entry becomes current, ready to play. */
    function afterAdding(): void {
        if (!current.value && queue.value.items.length > 0) {
            queue.value = withIndex(queue.value, 0)
            void startCurrent(false)
        } else {
            forgetPrepared()
        }
    }

    /** Songs of the user come before those of autoplay, which follow the new list. */
    function playNext(tracks: readonly Track[]): void {
        if (delegated({ kind: 'playNext', tracks })) {
            return
        }

        retractAutoplay()
        queue.value = insertNext(queue.value, tracks)
        afterAdding()
    }

    function addToQueue(tracks: readonly Track[]): void {
        if (delegated({ kind: 'addToQueue', tracks })) {
            return
        }

        retractAutoplay()
        queue.value = append(queue.value, tracks)
        afterAdding()
    }

    function playItem(key: string): void {
        if (delegated({ kind: 'playItem', key })) {
            return
        }

        if (key !== current.value?.key) {
            noteSkip()
        }

        queue.value = jumpTo(queue.value, key)
        retried = null
        restoredKey = null
        void startCurrent(true)
    }

    function removeItem(key: string): void {
        if (delegated({ kind: 'removeItem', key })) {
            return
        }

        queue.value = remove(queue.value, key)
        forgetPrepared()
    }

    function moveItem(key: string, offset: -1 | 1): void {
        if (delegated({ kind: 'moveItem', key, offset })) {
            return
        }

        queue.value = move(queue.value, key, offset)
        forgetPrepared()
    }

    /** Moves an entry of the queue right after the current one. */
    function moveItemNext(key: string): void {
        if (delegated({ kind: 'moveItemNext', key })) {
            return
        }

        queue.value = moveNext(queue.value, key)
        forgetPrepared()
    }

    function clearQueue(): void {
        if (delegated({ kind: 'clearQueue' })) {
            return
        }

        queue.value = clearUpcoming(queue.value)
        forgetPrepared()
    }

    function play(): void {
        if (delegated({ kind: 'play' })) {
            return
        }

        restoredKey = null
        clearBlocked()
        // A track paused for long (e.g. on the lock screen) loads again with a fresh stream URL.
        if (!loaded || (playback.value !== 'playing' && loadedExpired())) {
            void startCurrent(true, position.value)
            return
        }

        playback.value = 'playing'
        const player = activeEngine()
        // After a stop of the sleep timer the output is back already; this only covers a fade it left.
        if (!sleep.state.fading) {
            player.restoreOutput()
        }

        void startEngine(player)
    }

    function pause(): void {
        if (!delegated({ kind: 'pause' })) {
            pauseHere()
        }
    }

    /** Pauses the player of this device. */
    function pauseHere(): void {
        clearBlocked()
        runningEngine()?.pause()
        if (playback.value === 'playing') {
            playback.value = 'paused'
        }
        // A loaded track that waited for data stops waiting; one that is still being requested
        // shows loading until startCurrent has it.
        if (loaded) {
            loading.value = false
        }
    }

    function togglePlay(): void {
        if (delegated({ kind: 'togglePlay' })) {
            return
        }

        if (playback.value === 'playing') {
            pause()
        } else {
            play()
        }
    }

    function stop(): void {
        if (!delegated({ kind: 'stop' })) {
            stopPlayback()
        }
    }

    function goTo(index: number | null, fade = false): void {
        if (index === null) {
            stopPlayback()
            return
        }

        const autoplay = playback.value !== 'paused'
        queue.value = withIndex(queue.value, index)
        retried = null
        restoredKey = null
        message.value = null
        void startCurrent(autoplay, 0, null, fade)
    }

    /** Skips to the next entry; at the end of a playing list to the next song of autoplay. */
    function next(): void {
        if (delegated({ kind: 'next' })) {
            return
        }

        if (current.value) {
            skipCurrent(false)
        }
    }

    /**
     * The user moves on from the current entry: the skip counts, then the next entry plays. A skip
     * after a thumbs down in the radio (disliked) fades the current song into the next one with the
     * short crossfade of a switch of the source, and goes on with the next song of the radio also
     * while paused (it then waits paused).
     */
    function skipCurrent(disliked: boolean): void {
        // First, so a radio choosing its next songs right now already knows the skip.
        noteSkip()
        let index = nextIndex(queue.value, repeat.value, false)
        if (index === null && (disliked || playback.value === 'playing')) {
            index = promoteAutoplay()
        }

        goTo(index, disliked)
    }

    /**
     * The profile gave a song the thumbs down, here or (while this device plays) on another device.
     * Only a radio of this device reacts: the song leaves the songs the radio keeps waiting and put
     * after the current entry, and if it plays now and the profile skips such songs (setting
     * radio.skipDisliked), the radio goes on with its next song at once, like a skip of the user.
     * Albums, playlists and the queue without a radio never skip because of a thumbs down.
     */
    function trackDisliked(trackId: string): void {
        if (remote.value || ownRadio.value === null || !trackId) {
            return
        }

        dropUpcomingRadioSong(trackId)
        if (current.value?.track.id === trackId && session.radio.skipDisliked) {
            skipCurrent(true)
        }
    }

    /** Takes a song out of the songs the radio keeps waiting and put after the current entry. */
    function dropUpcomingRadioSong(trackId: string): void {
        const waiting = autoplay.value.filter((entry) => entry.track.id === trackId)
        if (waiting.length > 0) {
            dismissAutoplay(waiting)
            autoplay.value = autoplay.value.filter((entry) => entry.track.id !== trackId)
            refillAutoplay()
        }

        const upcoming = queue.value.items.filter(
            (item, at) => item.autoplay && at > queue.value.index && item.track.id === trackId,
        )
        if (upcoming.length > 0) {
            for (const item of upcoming) {
                queue.value = remove(queue.value, item.key)
                autoplayPlaybacks.delete(item.key)
            }

            forgetPrepared()
        }
    }

    function previous(): void {
        if (delegated({ kind: 'previous' })) {
            return
        }

        if (!current.value) {
            return
        }

        const index = previousIndex(queue.value, repeat.value)
        if (shouldRestart(position.value) || index === null) {
            seek(0)
        } else {
            goTo(index)
        }
    }

    function seek(to: number): void {
        if (delegated({ kind: 'seek', seconds: to })) {
            return
        }

        const target = Math.max(0, duration.value > 0 ? Math.min(to, duration.value) : to)
        position.value = target
        history.seek(target)
        if (loaded) {
            activeEngine().seek(target)
        } else if (loading.value) {
            // The track is still being requested: it starts at this position once it is loaded.
            seekWhileLoading = target
        }

        follower?.sync()
        if (publishing()) {
            publisher.now()
        }
    }

    function toggleShuffle(): void {
        if (delegated({ kind: 'toggleShuffle' })) {
            return
        }

        queue.value = setShuffle(queue.value, !queue.value.shuffle, playerDependencies.random)
        forgetPrepared()
    }

    function cycleRepeat(): void {
        if (delegated({ kind: 'cycleRepeat' })) {
            return
        }

        repeat.value = nextRepeatMode(repeat.value)
        forgetPrepared()
    }

    /**
     * Turns the crossfade of the profile on or off; it applies from the next track on. If saving
     * fails, the switch goes back (the settings page shows the same state).
     */
    function toggleCrossfade(): void {
        if (delegated({ kind: 'toggleCrossfade' })) {
            return
        }

        session.setCrossfadeEnabled(!session.crossfade.enabled).catch(() => undefined)
    }

    /**
     * Turns autoplay of the profile on or off. Off takes back the songs it put after the current
     * one; the current song plays on. If saving fails, the switch goes back.
     */
    function toggleAutoplay(): void {
        if (delegated({ kind: 'toggleAutoplay' })) {
            return
        }

        session.setAutoplayEnabled(!session.autoplay.enabled).catch(() => undefined)
    }

    /**
     * Moves the first waiting song of autoplay into the queue, at its end (or right after the
     * current entry), and loads more songs when few are left. Returns its index, or null if autoplay
     * is off or no song waits.
     */
    function promoteAutoplay(afterCurrent = false): number | null {
        const entry = autoplay.value[0]
        if (!autoplayActive.value || !entry) {
            return null
        }

        autoplay.value = autoplay.value.slice(1)
        if (entry.playback) {
            autoplayPlaybacks.set(entry.key, entry.playback)
        }

        queue.value = insertAutoplay(queue.value, entry, afterCurrent)
        refillAutoplay()
        return queue.value.items.findIndex((item) => item.key === entry.key)
    }

    /**
     * Requests songs of autoplay for the current list: a new list replaces the waiting songs, a
     * refill adds to them. Answers for an older list are ignored; a failed request leaves the songs
     * as they are.
     */
    async function fetchAutoplay(replace: boolean): Promise<void> {
        if (!autoplayActive.value) {
            return
        }

        const token = replace ? ++autoplayGeneration : autoplayGeneration
        const waiting = replace ? [] : autoplay.value
        const station = ownRadio.value?.station ?? null
        autoplayLoading.value = true
        const request = (async () => {
            let items
            try {
                items = (await requestAutoplayTracks(station, waiting))?.items
            } catch {
                items = null
            }

            if (token !== autoplayGeneration) {
                return
            }

            autoplayLoading.value = false
            if (!items) {
                if (ownRadioStarting.value) {
                    failRadioStart('error')
                }

                return
            }

            const base = replace ? [] : autoplay.value
            const added = toAutoplayEntries(items, [
                ...autoplayDismissed,
                ...base.map((entry) => entry.track.id),
                ...queue.value.items.filter((item) => item.autoplay).map((item) => item.track.id),
            ])
            autoplayExhausted = added.length === 0
            autoplay.value = [...base, ...added]
            if (ownRadioStarting.value) {
                beginRadio()
            }
        })()
        autoplayRequest = request
        await request
        if (autoplayRequest === request) {
            autoplayRequest = null
        }
    }

    /**
     * The next songs from the server: those of the radio while one plays, otherwise those of
     * autoplay for the list.
     */
    function requestAutoplayTracks(
        station: RadioStation | null,
        waiting: readonly AutoplayEntry[],
    ): Promise<{ readonly items: readonly AutoplayAnswerTrack[] } | undefined> {
        const audioFormats = playerDependencies.audioFormats()
        if (station) {
            return getRadioTracks({
                station,
                playedTrackIds: radioPlayed(queue.value),
                skippedTrackIds: radioSkipped(radioSkippedIds),
                excludedTrackIds: radioExcluded(queue.value, waiting, autoplayDismissed),
                audioFormats,
                count: autoplayBatchSize,
            })
        }

        return getAutoplayTracks(
            autoplayList.value,
            autoplayExcluded(queue.value, waiting, autoplayDismissed),
            audioFormats,
            autoplayBatchSize,
        )
    }

    /**
     * Starts a radio in place of the queue. With first songs (the song of a song radio), they play
     * at once and the radio follows them; otherwise the radio plays its first song as soon as the
     * server chose it. Repeat turns off, since the radio never ends. On a remote, the active device
     * starts the radio as if its own user did and goes on choosing its songs there.
     */
    function startRadio(choice: RadioChoice, first: readonly Track[] = []): void {
        ownRadioFailure.value = null
        if (remote.value) {
            void startRadioRemotely(choice, first)
            return
        }

        beginOwnRadio(choice)
        repeat.value = 'off'
        listSource.value = null
        message.value = null
        skipped = 0
        retried = null
        restoredKey = null
        autoplayPlaybacks.clear()
        if (first.length > 0) {
            ownRadioStarting.value = false
            queue.value = playTracks(first, 0, false, playerDependencies.random)
            void startCurrent(true)
            return
        }

        stopPlayback()
        queue.value = emptyQueue
        ownRadioStarting.value = true
        loading.value = true
    }

    /** The radio this device plays from now on; its skips start anew. */
    function beginOwnRadio(choice: RadioChoice): void {
        radioRun++
        ownRadio.value = choice
        radioSkippedIds = []
    }

    /**
     * On a remote: the active device starts the radio (StartRadio). Its live state then shows the
     * radio here; a command the hub did not accept shows the failure.
     */
    async function startRadioRemotely(choice: RadioChoice, first: readonly Track[]): Promise<void> {
        const status = await devices.sendAction({ kind: 'startRadio', choice, first })
        if (status !== CommandStatusObject.Accepted) {
            ownRadioFailure.value = 'error'
        }
    }

    /** The first songs of a starting radio arrived: the first one plays. */
    function beginRadio(): void {
        ownRadioStarting.value = false
        const index = promoteAutoplay()
        if (index === null) {
            failRadioStart('empty')
            return
        }

        queue.value = withIndex(queue.value, index)
        void startCurrent(true)
    }

    /** A radio could not start: it ends with the reason. */
    function failRadioStart(failure: RadioFailure): void {
        endRadio()
        ownRadioFailure.value = failure
        loading.value = false
    }

    /**
     * Stops the radio: the song playing now plays on, the songs the radio put after it are taken
     * back (or autoplay follows the queue, if it is on).
     */
    function stopRadio(): void {
        if (remote.value) {
            if (radio.value) {
                void devices.sendAction({ kind: 'stopRadio' })
            }

            return
        }

        if (ownRadio.value === null && !ownRadioStarting.value) {
            return
        }

        const waitedForFirst = ownRadioStarting.value
        endRadio()
        if (waitedForFirst && !current.value) {
            loading.value = false
        }
    }

    /** Forgets the radio, e.g. when another list plays. */
    function endRadio(): void {
        ownRadio.value = null
        ownRadioStarting.value = false
        radioSkippedIds = []
    }

    /**
     * The user moves on from the current song: if it started but its play did not count yet, the
     * skip is recorded for the profile (best effort) and the radio takes it into account.
     */
    function noteSkip(): void {
        const trackId = history.skip()
        if (!trackId) {
            return
        }

        if (ownRadio.value) {
            radioSkippedIds = [...radioSkippedIds, trackId].slice(-radioMaxTracks)
        }

        recordSkip(trackId, new Date()).catch(() => undefined)
    }

    /** Loads more songs of autoplay when few are left, unless the list has no more. */
    function refillAutoplay(): void {
        if (
            autoplayActive.value &&
            !autoplayRequest &&
            !autoplayExhausted &&
            autoplay.value.length < autoplayRefillBelow
        ) {
            void fetchAutoplay(false)
        }
    }

    /** Forgets the waiting songs and ignores answers still on their way. */
    function resetAutoplay(): void {
        autoplayGeneration++
        autoplayRequest = null
        autoplayExhausted = false
        autoplayDismissed.clear()
        autoplay.value = []
        autoplayLoading.value = false
    }

    /** Takes back the songs autoplay put after the current entry. */
    function retractAutoplay(): void {
        const retracted = withoutUpcomingAutoplay(queue.value)
        if (retracted !== queue.value) {
            const kept = new Set(retracted.items.map((item) => item.key))
            for (const item of queue.value.items) {
                if (!kept.has(item.key)) {
                    autoplayPlaybacks.delete(item.key)
                }
            }

            queue.value = retracted
            forgetPrepared()
        }
    }

    function dismissAutoplay(entries: readonly AutoplayEntry[]): void {
        for (const entry of entries) {
            if (entry.track.id) {
                autoplayDismissed.add(entry.track.id)
            }
        }
    }

    /**
     * Removes a waiting song of autoplay; more load when few are left. On a remote, the active
     * device removes the waiting song of its radio.
     */
    function removeAutoplayEntry(key: string): void {
        if (delegated({ kind: 'removeWaiting', key })) {
            return
        }

        dismissAutoplay(autoplay.value.filter((entry) => entry.key === key))
        autoplay.value = autoplay.value.filter((entry) => entry.key !== key)
        refillAutoplay()
    }

    /**
     * Plays a waiting song of autoplay now: the songs before it are skipped, the song follows the
     * current entry in the queue and plays. On a remote, the active device plays the waiting song of
     * its radio.
     */
    function playAutoplayEntry(key: string): void {
        if (delegated({ kind: 'playWaiting', key })) {
            return
        }

        const at = autoplay.value.findIndex((entry) => entry.key === key)
        if (at < 0) {
            return
        }

        noteSkip()
        retractAutoplay()
        dismissAutoplay(autoplay.value.slice(0, at))
        autoplay.value = autoplay.value.slice(at)
        const index = promoteAutoplay(true)
        if (index !== null) {
            queue.value = withIndex(queue.value, index)
            retried = null
            message.value = null
            void startCurrent(true)
        }
    }

    function applyVolume(): void {
        saveVolume({ volume: volume.value, muted: muted.value })
        engine?.setVolume(outputGain())
    }

    /** The audio the video follows. */
    function clock(): FollowerClock {
        const player = runningEngine()
        return {
            position: loaded && player ? player.position : position.value,
            playing: playback.value === 'playing' && !loading.value && loaded !== null,
        }
    }

    /**
     * The position of the music in seconds as the audio plays it right now, between the time
     * updates of the engine; for views that follow the music closely, such as the lyrics.
     */
    function livePosition(): number {
        const remoteLive = remote.value ? devices.live : null
        return remoteLive
            ? livePositionMilliseconds(remoteLive, devices.receivedAt, devicesDependencies.now()) /
                  1000
            : clock().position
    }

    /** Increases with every request of lyrics, so late answers are ignored. */
    let lyricsGeneration = 0

    /**
     * Loads the lyrics of a track if it is the current one; tracks without lyrics or with failed
     * requests have none. Also called after the lyrics of a track were downloaded.
     */
    async function loadLyrics(trackId: string | null): Promise<void> {
        const request = ++lyricsGeneration
        if (lyrics.value?.trackId !== trackId) {
            lyrics.value = null
        }

        if (!trackId) {
            return
        }

        let loadedLyrics: TrackLyrics | null = null
        try {
            loadedLyrics = await getLyrics(trackId)
        } catch {
            loadedLyrics = null
        }

        if (request === lyricsGeneration && current.value?.track.id === trackId) {
            lyrics.value = loadedLyrics ?? null
        }
    }

    /** Loads the lyrics of a track again if it is the current one, e.g. after a download. */
    function refreshLyrics(trackId: string): void {
        if (current.value?.track.id === trackId) {
            void loadLyrics(trackId)
        }
    }

    /**
     * Chooses what the stage shows; the audio is never touched. Called within the tap or click on
     * the view, so a browser that lets a video play only after a gesture of the user (Safari on the
     * iPhone and iPad) allows the video of the stage to play from now on.
     */
    function selectViewMode(mode: PlayerViewMode): void {
        if (mode === 'Video') {
            follower?.allowPlayback()
        }

        void session.updatePlayerViewMode(mode)
    }

    /**
     * A view shows its video element (the stage of Now Playing or the mini player); it shows the
     * video of tracks with one from now on. The newest element shows the video, the ones before
     * rest until it goes.
     */
    function attachVideo(element: HTMLVideoElement): void {
        if (videoElements.includes(element)) {
            return
        }

        videoElements.push(element)
        showVideoIn(element)
    }

    /**
     * A view closes its video element (without one: the element that shows the video); the audio
     * simply goes on, and the element before takes over the video.
     */
    function detachVideo(element?: HTMLVideoElement): void {
        const target = element ?? videoElement.value
        if (!target) {
            return
        }

        const index = videoElements.indexOf(target)
        if (index >= 0) {
            videoElements.splice(index, 1)
        }

        if (target === videoElement.value) {
            releaseVideo()
            const previous = videoElements.at(-1)
            if (previous) {
                showVideoIn(previous)
            }
        }
    }

    /** Lets the video follow the audio in the element; the element before stops showing it. */
    function showVideoIn(element: HTMLVideoElement): void {
        releaseVideo()
        follower = playerDependencies.createVideoFollower(element, clock, {
            stateChange: onVideoState,
            // The own controls of the video (e.g. full screen on the iPhone) control the audio.
            userPlay: play,
            userPause: pause,
            userSeek: seek,
            ownControlsChange: onVideoOwnControls,
            diagnostics: (snapshot) => {
                videoDiagnostics.value = snapshot
            },
        })
        follower.setDiagnostics(videoDiagnosticsEnabled.value)
        videoElement.value = element
        // Not left to the watcher: when another element showed the video before, whether it is
        // wanted does not change, but the new element has to load it.
        updateVideo(false)
    }

    /** The element that showed the video stops showing it. */
    function releaseVideo(): void {
        if (!videoElement.value) {
            return
        }

        videoGeneration++
        videoKey = null
        videoElement.value = null
        follower?.dispose()
        follower = null
        videoState.value = 'idle'
        videoDiagnostics.value = null
        videoOwnControls.value = false
    }

    /** Shows or hides the diagnostics of the video on this device. */
    function setVideoDiagnostics(enabled: boolean): void {
        videoDiagnosticsEnabled.value = enabled
        saveVideoDiagnostics(enabled)
        if (!enabled) {
            videoDiagnostics.value = null
        }

        follower?.setDiagnostics(enabled)
    }

    /**
     * The video entered or left the native full screen with its own controls. Back on the page,
     * the player shows the state the engine really has (the system plays and pauses there, too),
     * and the media session shows it again, which the full screen of the video may have replaced.
     */
    function onVideoOwnControls(shown: boolean): void {
        videoOwnControls.value = shown
        if (shown) {
            return
        }

        reconcilePlayback()
        if (playerDependencies.mediaSession) {
            refreshMediaSession(mediaSessionState())
        }
    }

    /**
     * Applies new song segments of a track (a correction of the admin) at once, if it is the current
     * one: the video follows them and the lyrics move along; a skipped intro or outro changes with
     * the next start of the track.
     */
    function applySongSegments(trackId: string, segments: TrackSongSegments): void {
        if (current.value?.track.id !== trackId) {
            return
        }

        if (segments.video?.effective) {
            videoSegment = segments.video.effective
        }

        const now = loaded
        if (now) {
            const file = fileOf(now) === 'Video' ? segments.video : segments.audio
            if (file?.effective) {
                setLoaded({ ...now, playback: { ...now.playback, songSegment: file.effective } })
            }
        }

        follower?.sync()
    }

    /**
     * The position of the video for a position of the engine: the same while the engine plays the
     * sound of the video, otherwise the moment of the song the audio file plays.
     */
    const videoMapping: VideoMapping = {
        toVideo: (position) =>
            loaded && soundOf(loaded.playback) !== 'Video'
                ? mapPosition(segmentOf(loaded.playback), videoSegment, position)
                : position,
        toClock: (videoPosition) =>
            loaded && soundOf(loaded.playback) !== 'Video'
                ? mapPosition(videoSegment, segmentOf(loaded.playback), videoPosition)
                : videoPosition,
    }

    /**
     * The view changed between the video and the cover or visualization (or the setting to skip
     * intro and outro): the current track switches to the sound for it without a gap, at the same
     * moment of the song. A track that has only one of both sources keeps it and only skips intro
     * and outro or not. While casting, the device switches (see switchCastSound).
     */
    async function switchSound(): Promise<void> {
        const item = current.value
        const now = loaded
        if (remote.value || !item || !now || now.key !== item.key) {
            return
        }

        if (output === 'cast') {
            await switchCastSound(item, now)
            return
        }

        const wanted = soundWantedFor(item)
        const token = generation
        const request = ++soundGeneration
        let result: TrackPlayback | undefined = now.playback as TrackPlayback
        if (wanted !== now.sound) {
            try {
                result = await getPlayback(
                    item.track.id ?? '',
                    playerDependencies.audioFormats(),
                    wanted,
                )
            } catch {
                return
            }
        }

        if (token !== generation || request !== soundGeneration || loaded !== now || !result) {
            return
        }

        const source = sourceOf(result, wanted)
        if (!source) {
            return
        }

        const next: Loaded = { key: now.key, playback: result, source, sound: wanted }
        const sameFile = soundOf(result) === soundOf(now.playback)
        if (sameFile && source.start === now.source.start && source.end === now.source.end) {
            // Nothing to hear differently (e.g. a video without sound in the video view).
            setLoaded(next)
            return
        }

        const from = segmentOf(now.playback)
        const to = segmentOf(result)
        const map = (position: number): number => {
            const target = sameFile ? position : mapPosition(from, to, position)
            return source.start !== undefined && target < source.start ? source.start : target
        }
        const player = getEngine()
        const switched = player.switchTo
            ? await player.switchTo(source, map)
            : (player.load(source, map(player.position)), true)
        if (!switched || token !== generation || loaded !== now) {
            return
        }

        setLoaded(next)
        follower?.sync()
    }

    /**
     * The view changed between the video and the cover, visualization or lyrics while casting (or the
     * setting to skip intro and outro): the device loads the video or the sound for the view at the
     * same moment of the song, the sound of a video at the level of the audio file. A device plays
     * one stream at a time, so it switches with a short pause instead of a crossfade. When the device
     * cannot play the other one, it keeps playing what it plays.
     */
    async function switchCastSound(item: QueueItem, now: Loaded): Promise<void> {
        const token = generation
        const request = ++soundGeneration
        const result = await fetchPlayback(item)
        if (token !== generation || request !== soundGeneration || loaded !== now) {
            return
        }

        if (typeof result === 'string') {
            return
        }

        const sameFile = fileOf(result) === fileOf(now)
        const { source } = result
        if (
            sameFile &&
            source.cast?.kind === now.source.cast?.kind &&
            source.start === now.source.start &&
            source.end === now.source.end
        ) {
            // Nothing to play differently (e.g. the setting changed for a song with an audio file).
            setLoaded(result)
            return
        }

        const at = positionIn(now, result, position.value)
        setLoaded(result)
        position.value = at
        duration.value = seconds(result.playback.durationMilliseconds) || duration.value
        const player = getCastEngine()
        player.load(source, at)
        if (playback.value === 'playing') {
            loading.value = true
            await startEngine(player)
        }
    }

    /**
     * The position in the file of `to` at the same moment of the song as the position in the file
     * of `from`: the same in the same file, otherwise mapped through the song segments of both; not
     * before a skipped intro of `to`.
     */
    function positionIn(from: Loaded, to: Loaded, position: number): number {
        const target =
            fileOf(from) === fileOf(to)
                ? position
                : mapPosition(segmentOf(from.playback), segmentOf(to.playback), position)
        const start = to.source.start
        return start !== undefined && target < start ? start : target
    }

    /** The position of the song for the lyrics: NaN during an intro or outro (no line is sung). */
    const lyricsPosition = computed(() => songPosition(soundSegment.value, position.value))

    /** The length of the song for the lyrics; the duration of the file without an analysis. */
    const songDuration = computed(() => {
        const segment = soundSegment.value
        const pieces = segment?.pieces ?? []
        const last = pieces.at(-1)
        return last
            ? ((last.songStartMilliseconds ?? 0) + (last.durationMilliseconds ?? 0)) / 1000
            : duration.value
    })

    /** The exact position of the song right now, for the lyrics (see livePosition). */
    function lyricsClock(): number {
        return songPosition(soundSegment.value, livePosition())
    }

    /** Moves the music to a position of the song (a line of the lyrics). */
    function seekSong(songSeconds: number): void {
        seek(filePosition(soundSegment.value, songSeconds))
    }

    function onVideoState(state: VideoState): void {
        videoState.value = state
        const item = current.value
        // A signed URL may have expired while the video waited: request it once more.
        if (state === 'failed' && item && videoKey === item.key && videoRetried !== item.key) {
            videoRetried = item.key
            void loadVideo(item)
        }
    }

    /** Requests the video of the entry and loads it into the follower. */
    async function loadVideo(item: QueueItem): Promise<void> {
        const token = ++videoGeneration
        videoKey = item.key
        videoState.value = 'loading'
        let result: TrackVideoPlayback | undefined
        try {
            result = await getVideoPlayback(item.track.id ?? '', playerDependencies.videoFormats())
        } catch {
            result = undefined
        }

        if (token !== videoGeneration || !follower) {
            return
        }

        const source = videoSourceOf(result)
        if (!source) {
            onVideoState('failed')
            return
        }

        videoSegment = segmentOf(result)
        follower.load(source, videoMapping)
        follower.setActive(videoWanted.value)
    }

    /** Loads, shows or hides the video of the current entry; a new entry unloads the previous one. */
    function updateVideo(entryChanged: boolean): void {
        const item = current.value
        if (entryChanged) {
            videoGeneration++
            videoKey = null
            videoRetried = null
            follower?.unload()
            videoState.value = 'idle'
            videoDiagnostics.value = null
        }

        if (!follower) {
            return
        }

        if (!videoWanted.value || !item) {
            follower.setActive(false)
        } else if (videoKey === item.key) {
            follower.setActive(true)
        } else {
            void loadVideo(item)
        }
    }

    /** Mutes the browser, or the device while casting. */
    function toggleMute(): void {
        if (delegated({ kind: 'toggleMute' })) {
            return
        }

        if (casting.value) {
            cast.setMuted(!cast.muted)
            return
        }

        muted.value = !muted.value
        applyVolume()
    }

    /** Sets the volume of the browser, or of the device while casting. */
    function setVolume(value: number): void {
        if (delegated({ kind: 'setVolume', volume: value })) {
            return
        }

        if (casting.value) {
            const level = clampVolume(value)
            cast.setVolume(level)
            if (level > 0 && cast.muted) {
                cast.setMuted(false)
            }

            return
        }

        volume.value = clampVolume(value)
        if (volume.value > 0) {
            muted.value = false
        }

        applyVolume()
    }

    /**
     * Moves the playback to the casting device or back to the browser: the engine of the previous
     * output stops, and the current track loads on the new one at the same moment of the song (the
     * position moves through the song segments when the other output plays another file, e.g. the
     * video instead of the audio file). On the device it goes on playing if it played; back in the
     * browser it waits paused.
     */
    function switchOutput(next: Output): void {
        if (next === output) {
            return
        }

        const wasPlaying = playback.value === 'playing'
        const at = position.value
        const before = loaded
        generation++
        forgetPrepared()
        runningEngine()?.stop()
        output = next
        setLoaded(null)
        analyser.value = null
        history.stop()
        if (current.value && playback.value !== 'idle') {
            void startCurrent(next === 'cast' && wasPlaying, at, before)
        }
    }

    /** Opens the device selection; the preview helps AirPlay to offer its devices. */
    function requestCast(): void {
        cast.requestSession(output === 'local' ? (loaded?.source.url ?? null) : null)
    }

    /**
     * Starts the sleep timer, or stops it with off. A timer that stops after the current track
     * forgets the prepared one, so nothing fades into it.
     */
    function startSleepTimer(mode: SleepTimerMode, minutes?: number): void {
        // The sleep timer belongs to the device that plays.
        if (remote.value && mode !== 'off') {
            return
        }

        if (mode === 'off') {
            cancelSleepTimer()
            return
        }

        sleep.start(mode, minutes)
        forgetPrepared()
        if (duration.value > 0) {
            sleep.progress(duration.value - position.value, isLastEntry())
        }
    }

    /** Stops the sleep timer; a running fade-out returns smoothly. */
    function cancelSleepTimer(): void {
        sleep.cancel()
        forgetPrepared()
    }

    /** Stops and empties the queue, e.g. when the profile changes. */
    function clear(): void {
        endRadio()
        ownRadioFailure.value = null
        restoredKey = null
        sleep.cancel()
        stopPlayback()
        queue.value = emptyQueue
        listSource.value = null
        autoplayPlaybacks.clear()
        message.value = null
        reset()
    }

    function dismissMessage(): void {
        message.value = null
    }

    /**
     * Takes over a saved state (see src/player/resume.ts) in place of the queue: the current entry
     * waits paused at the saved position, so play goes on there. Browsers do not start playback
     * without an action of the user, so nothing plays by itself.
     */
    function restore(state: RestoredState): void {
        endRadio()
        ownRadioFailure.value = null
        stopPlayback()
        queue.value = state.queue
        repeat.value = state.repeat
        if (state.radio) {
            // The radio goes on choosing the songs after the queue, as before the reload.
            beginOwnRadio(state.radio)
            repeat.value = 'off'
        }

        listSource.value = state.source
        message.value = null
        skipped = 0
        retried = null
        autoplayPlaybacks.clear()
        restoredKey = current.value?.key ?? null
        if (current.value) {
            void startCurrent(false, state.position)
        }
    }

    // A new ReplayGain mode applies to the current track at once and to the next when it loads.
    watch(
        () => session.replayGain,
        () => {
            if (loaded && output === 'local') {
                engine?.setTrackGain(gainOf(loaded.playback))
            }

            forgetPrepared()
        },
    )

    // A new list or radio, autoplay turned on or off, repeat or the choice of songs with a video
    // only: the waiting songs of autoplay follow. Off (or repeat) also takes back those it put into
    // the queue. A radio does not follow the list, so songs added to the queue keep its songs.
    watch(
        [
            autoplayActive,
            () => (ownRadio.value ? `radio:${radioRun}` : autoplaySignature(autoplayList.value)),
            () => session.autoplay.includeVideoOnly,
        ],
        ([active]) => {
            resetAutoplay()
            if (active) {
                void fetchAutoplay(true)
            } else if (!remote.value) {
                // The queue of a remote is the live queue; autoplay of the active device fills it.
                retractAutoplay()
            }
        },
    )

    // A new crossfade applies from the next track on.
    watch(
        () => session.crossfade,
        () => forgetPrepared(),
        { deep: true },
    )

    // The equalizer follows every change at once, also during playback.
    watch(
        () => [equalizer.output, equalizer.layout] as const,
        ([curve, layout]) => engine?.setEqualizer(curve, layout),
    )

    // A new entry, view mode, stage or visibility: the video follows; the audio is not touched.
    watch([() => current.value?.key ?? null, videoWanted], ([key], [previousKey]) =>
        updateVideo(key !== previousKey),
    )

    // The video view is chosen or left, or the setting to skip intro and outro changes: the current
    // track switches to the sound for the view (see switchSound), also on a casting device.
    watch(
        () =>
            [
                current.value ? soundWantedFor(current.value) : null,
                session.video.skipIntroAndOutro,
            ] as const,
        ([sound, skip], [previousSound, previousSkip]) => {
            if (sound !== null && (sound !== previousSound || skip !== previousSkip)) {
                void switchSound()
            }
        },
    )

    // The audio starts, pauses or waits for data: the video does the same at once.
    watch([playback, loading], () => follower?.sync())

    // A new current track: its lyrics load in the background, for the lyrics view of the stage.
    watch(
        () => current.value?.track.id ?? null,
        (trackId) => void loadLyrics(trackId),
    )

    // The page goes to the background or comes back: a hidden page shows no video, and the engine
    // moves the playback to the path for it (the plain one in the background on iPhone and iPad).
    if (typeof document !== 'undefined' && typeof window !== 'undefined') {
        const stopFollowing = pageLifecycle(document, window, (hidden) => {
            pageVisible.value = !hidden
            if (!hidden) {
                // First, so a playback the browser stopped does not start again on the way back.
                reconcileAfterReturn()
            }

            pageHidden = hidden
            engine?.setPageHidden?.(hidden)
        })
        const stopUnlocking = followUnlockGestures()
        onScopeDispose(() => {
            stopFollowing()
            stopUnlocking()
            awaitGesture(false)
        })
    }

    // Music keeps playing in the background and with the ringer switched off where the browser
    // knows audio sessions (WebKit on iPhone and iPad).
    if (backgroundAudio) {
        applyAudioSession()
    }

    // A casting device connects or goes: the playback moves to it or back to the browser.
    watch(casting, (now) => switchOutput(now ? 'cast' : 'local'), { immediate: true })

    // Another profile (or none) gets an empty player: stream URLs and history belong to the session.
    watch(
        () => session.token,
        () => clear(),
    )

    // The cover of the current track for the media session, loaded again after a cover rule changed.
    watch(
        () =>
            [
                current.value?.track.hasCover ? (current.value.track.id ?? null) : null,
                covers.versionOf('track'),
            ] as const,
        async ([id, version]) => {
            if (artworkHeld) {
                for (const size of artworkSizes) {
                    covers.release('track', artworkHeld.id, size, artworkHeld.version)
                }

                artworkHeld = null
            }

            artwork.value = []
            if (id && playerDependencies.mediaSession) {
                const held = { id, version }
                artworkHeld = held
                const urls = await Promise.all(
                    artworkSizes.map((size) => covers.acquire('track', id, size, version)),
                )
                if (artworkHeld === held) {
                    artwork.value = artworkSizes.flatMap((size, index) => {
                        const src = urls[index]
                        return src ? [{ src, sizes: `${size}x${size}` }] : []
                    })
                }
            }
        },
    )

    /**
     * Sends an action of the user to the active device while this device is a remote; returns
     * whether it did, so the action does nothing here.
     */
    function delegated(action: RemoteAction): boolean {
        if (!remote.value) {
            return false
        }

        void devices.sendAction(action)
        return true
    }

    /**
     * Whether changes of the player are published: as the registered device that plays, or while
     * its claim of playback is on its way (the devices store sends them once the hub took it).
     */
    function publishing(): boolean {
        return (devices.isActive || devices.claimPending) && !remote.value
    }

    const publisher = new PlaybackPublisher((claim) => void devices.publish(claim), {
        setTimeout: (handler, milliseconds) =>
            devicesDependencies.setTimeout(handler, milliseconds),
        clearTimeout: (id) => devicesDependencies.clearTimeout(id),
        setInterval: (handler, milliseconds) =>
            devicesDependencies.setInterval(handler, milliseconds),
        clearInterval: (id) => devicesDependencies.clearInterval(id),
    })
    // A disposed player publishes nothing more: its waiting publications and the heartbeat stop.
    onScopeDispose(() => publisher.dispose())

    /** The functions commands of remotes run; this device plays, so nothing is delegated. */
    const commandTarget: CommandTarget = {
        play,
        pause,
        stop,
        next,
        previous,
        seek,
        setVolume,
        setMuted: (value) => {
            if ((casting.value ? cast.muted : muted.value) !== value) {
                toggleMute()
            }
        },
        setShuffle: (enabled) => {
            if (queue.value.shuffle !== enabled) {
                toggleShuffle()
            }
        },
        setRepeat: (mode) => {
            repeat.value = mode
            forgetPrepared()
        },
        setCrossfade: (enabled) => {
            if (session.crossfade.enabled !== enabled) {
                toggleCrossfade()
            }
        },
        setAutoplay: (enabled) => {
            if (session.autoplay.enabled !== enabled) {
                toggleAutoplay()
            }
        },
        playTracks: playTrackList,
        addToQueue,
        playNext,
        playAt: (index) => {
            const key = queue.value.items[index]?.key
            if (key) {
                playItem(key)
            }
        },
        removeAt: (index) => {
            const key = queue.value.items[index]?.key
            if (key) {
                removeItem(key)
            }
        },
        moveTo: (index, toIndex) => {
            queue.value = moveTo(queue.value, index, toIndex)
            forgetPrepared()
        },
        clearQueue,
        startRadio,
        stopRadio,
        playWaiting: (trackId) => {
            const entry = autoplay.value.find((waitingEntry) => waitingEntry.track.id === trackId)
            if (entry) {
                playAutoplayEntry(entry.key)
            }
        },
        removeWaiting: (trackId) => {
            const entry = autoplay.value.find((waitingEntry) => waitingEntry.track.id === trackId)
            if (entry) {
                removeAutoplayEntry(entry.key)
            }
        },
    }

    /**
     * Playback was handed over to this device: the server saved the live state as the playback
     * state of the profile, which loads here and plays if asked (a browser may still block it
     * without a gesture; the player then waits paused).
     */
    async function takeOverPlayback(start: boolean): Promise<void> {
        let saved
        try {
            saved = await getHandoverState()
        } catch {
            saved = undefined
        }

        if (saved) {
            restore(fromSavedState(saved))
        }

        if (start && current.value) {
            play()
        }
    }

    /**
     * Unlocks audio playback within a click (e.g. "Allow remote control"), so a remote can start
     * playback here later: browsers block playback that no gesture of the user started.
     */
    function unlockAudio(): void {
        getEngine().unlock?.()
    }

    /** This device became a remote: the local playback rests and the queue shows the live one. */
    function enterRemote(): void {
        publisher.dispose()
        sleep.cancel()
        endRadio()
        ownRadioFailure.value = null
        stopPlayback()
        resetAutoplay()
        autoplayPlaybacks.clear()
        restoredKey = null
        skipped = 0
        retried = null
        message.value = null
        listSource.value = null
        queue.value = devices.mirror
    }

    /**
     * This device stopped being a remote. Unless playback is being handed over to it, the state of
     * the device that played waits here paused, with the notice where it comes from.
     */
    function leaveRemote(): void {
        const state = devices.handingOver ? null : devices.mirrorState()
        const device = devices.activeDevice?.name ?? null
        queue.value = emptyQueue
        listSource.value = null
        reset()
        if (state && state.queue.items.length > 0 && !devices.resumeFromRemote(state, device)) {
            restore(state)
        }
    }

    devices.attachPlayer({
        snapshot: () => ({
            queue: queue.value,
            repeat: repeat.value,
            position: clock().position,
            duration: duration.value,
            playback: playback.value,
            loading: loading.value,
            volume: casting.value ? cast.volume : volume.value,
            muted: casting.value ? cast.muted : muted.value,
            crossfade: session.crossfade.enabled,
            autoplay: session.autoplay.enabled,
            source: listSource.value,
            radio: ownRadio.value,
            radioStarting: ownRadioStarting.value,
            // The songs that wait while the radio or autoplay goes on after the queue.
            waiting: autoplayActive.value ? autoplay.value : [],
            radioFailure: ownRadioFailure.value,
        }),
        playing: () => playback.value === 'playing',
        execute: (command, windowStart, waitingIds) => {
            runCommand(command, commandTarget, windowStart, waitingIds)
        },
        handover: takeOverPlayback,
        yieldPlayback: pauseHere,
        trackDisliked,
        unlockAudio,
        publishNow: () => {
            if (publishing()) {
                publisher.now()
            }
        },
    })

    // A thumbs down given on this device reaches its radio at once, one given on another device
    // through the hub (trackDisliked of attachPlayer).
    onScopeDispose(useCollectionStore().onDisliked(trackDisliked))

    // This device becomes a remote of the active device, or plays on its own again.
    watch(remote, (now, before) => {
        if (now) {
            enterRemote()
        } else if (before) {
            leaveRemote()
        }
    })

    // A remote shows the live queue.
    watch(
        () => devices.mirror,
        (value) => {
            if (remote.value) {
                queue.value = value
            }
        },
    )

    // Play, pause, stop and a new song publish at once; starting playback here while this device
    // is not the active one takes playback over, also before the device is registered (the
    // devices store sends that claim once it is). A change while the claim is on its way (a pause
    // right after play on a busy machine) is published once the hub took the claim.
    watch([playback, loading, () => current.value?.key ?? null], ([value], [before]) => {
        if (remote.value) {
            return
        }

        if (value === 'playing' && before !== 'playing' && !devices.isActive) {
            publisher.now(true)
        } else if (devices.isActive || devices.claimPending) {
            publisher.now()
        }
    })

    // A radio that starts, gets its first songs, stops or cannot start publishes at once, so the
    // remotes show it (with the reason why it could not start).
    watch([ownRadio, ownRadioStarting, ownRadioFailure], () => {
        if (publishing()) {
            publisher.now()
        }
    })

    // The songs a radio or autoplay keeps waiting publish shortly after they change, so remotes list
    // them.
    watch(
        () => (autoplayActive.value ? autoplay.value : null),
        () => {
            if (publishing()) {
                publisher.soon()
            }
        },
    )

    // The queue, shuffle, repeat and the source publish shortly after their change.
    watch([queue, repeat, listSource], () => {
        if (publishing()) {
            publisher.soon()
        }
    })

    // The volume publishes while it moves, at most every 250 ms.
    watch([volume, muted, () => cast.volume, () => cast.muted, casting], () => {
        if (publishing()) {
            publisher.throttled()
        }
    })

    // Crossfade and autoplay of the profile publish at once.
    watch([() => session.crossfade.enabled, () => session.autoplay.enabled], () => {
        if (publishing()) {
            publisher.now()
        }
    })

    // While the active device plays, it publishes every 10 seconds, so remotes keep the position.
    watch(
        () => publishing() && playback.value === 'playing',
        (on) => publisher.heartbeat(on),
    )

    const state = computed<TransportState>(() => {
        const track = current.value?.track
        const remoteState = devices.transport
        return {
            playback: playback.value,
            loading: loading.value,
            trackId: track?.id ?? undefined,
            hasCover: track?.hasCover ?? false,
            title: track?.title ?? undefined,
            artist: artistOf(track),
            isFavorite: track?.isFavorite ?? false,
            isDisliked: track?.isDisliked ?? false,
            rating: track?.rating ?? 0,
            position: position.value,
            duration: duration.value,
            shuffle: shuffle.value,
            repeat: repeat.value,
            volume: casting.value ? cast.volume : volume.value,
            muted: casting.value ? cast.muted : muted.value,
            message: message.value,
            equalizer: equalizer.settings.enabled,
            crossfade: session.crossfade.enabled,
            autoplay: session.autoplay.enabled,
            sleepTimer: {
                mode: sleepTimer.value.mode,
                remaining: sleepRemaining.value,
                fading: sleepTimer.value.fading,
            },
            effects: !casting.value && !remoteState,
            // The path of this browser only; a casting device and the active device of a remote
            // play on their own.
            audioPath: casting.value || remoteState ? 'effects' : audioPath.value,
            cast: {
                availability: cast.availability,
                connection: cast.connection,
                technology: cast.technology,
                device: cast.deviceName,
                devicesFound: cast.devicesFound,
            },
            // A remote shows the live playback of the active device.
            ...(remoteState ? { ...remoteState, message: null } : {}),
        }
    })

    if (playerDependencies.mediaSession) {
        connectMediaSession({
            play,
            pause,
            stop,
            previous,
            next,
            seekTo: seek,
        })
        watch(mediaSessionState, (value) => updateMediaSession(value))
        // WebKit writes the playback state itself on each play and pause of an element.
        onScopeDispose(keepPlaybackState(() => state.value.playback))
    }

    /** What the media session shows: the state of the transport bar with the cover. */
    function mediaSessionState(): MediaSessionState {
        const value = state.value
        return {
            playback: value.playback,
            title: value.title,
            artist: value.artist,
            album: current.value?.track.album?.title ?? undefined,
            artwork: artwork.value,
            position: value.position,
            duration: value.duration,
        }
    }

    if (typeof window !== 'undefined') {
        window.addEventListener('online', () => void history.flush())
    }

    return {
        queue,
        current,
        state,
        playback,
        loading,
        position,
        duration,
        repeat,
        shuffle,
        volume,
        muted,
        message,
        viewMode,
        stageView,
        videoState,
        videoDiagnosticsEnabled,
        videoDiagnostics,
        hasVideo,
        lyrics,
        hasLyrics,
        livePosition,
        lyricsPosition,
        lyricsClock,
        songDuration,
        seekSong,
        refreshLyrics,
        equalizerAvailable,
        casting,
        remote,
        analyser,
        audioPath,
        backgroundAudio,
        sleepTimer,
        sleepRemaining,
        autoplay,
        waiting,
        autoplayLoading,
        autoplayActive,
        radio,
        radioStarting,
        radioFailure,
        source: listSource,
        restore,
        playTracks: playTrackList,
        playNext,
        addToQueue,
        playItem,
        removeItem,
        moveItem,
        moveItemNext,
        clearQueue,
        play,
        pause,
        togglePlay,
        stop,
        next,
        previous,
        seek,
        toggleShuffle,
        cycleRepeat,
        toggleCrossfade,
        toggleAutoplay,
        removeAutoplayEntry,
        playAutoplayEntry,
        startRadio,
        stopRadio,
        toggleMute,
        setVolume,
        clear,
        dismissMessage,
        selectViewMode,
        attachVideo,
        detachVideo,
        applySongSegments,
        setVideoDiagnostics,
        startSleepTimer,
        cancelSleepTimer,
        requestCast,
        unlockAudio,
    }
})
