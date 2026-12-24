import { defineStore } from 'pinia'
import { computed, onScopeDispose, ref, shallowRef, watch } from 'vue'
import {
    type SpotifyCommand,
    type SpotifyConnection,
    type SpotifyDevice,
    type SpotifyPlayer,
    type StreamingServices,
} from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'
import { usePolling } from '@/composables/usePolling'
import { usePlayerStore } from '@/stores/player'
import { useSessionStore } from '@/stores/session'
import {
    connectSpotify,
    disconnectSpotify,
    getAppleMusicDeveloperToken,
    getSpotifyDevices,
    getSpotifyPlayer,
    getStreamingServices,
    sendSpotifyCommand,
    testSpotify,
} from '@/streaming/api'
import { createAppleMusicPlayer, type AppleMusicPlayer } from '@/streaming/musicKit'
import {
    nothingPlaying,
    spotifyConnectionState,
    spotifyNowPlaying,
    streamingErrorKey,
    streamingRetryAfter,
    type StreamingNowPlaying,
    type StreamingServiceId,
} from '@/streaming/presentation'
import { appVersion } from '@/version'

/** How often the app asks Spotify what plays while the page or the transport shows it. */
export const spotifyPollingMilliseconds = 5000

/** Pause after a command before the app asks Spotify again, so the answer already shows it. */
const settleMilliseconds = 600

export type StreamingLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/**
 * The streaming services of the current profile: the Spotify connection and its playback (asked
 * from the server every few seconds while shown), and Apple Music through MusicKit in this browser.
 * One source plays at a time: playing a streaming service pauses the own player, and the own player
 * pauses the streaming service when it starts. The transport bar shows the active service instead
 * of the own player until the profile goes back to its own music.
 */
export const useStreamingStore = defineStore('streaming', () => {
    const services = shallowRef<StreamingServices | null>(null)
    const status = ref<StreamingLoadStatus>('idle')
    const spotifyConnection = computed<SpotifyConnection | null>(
        () => services.value?.spotify ?? null,
    )
    const spotifyState = computed(() => spotifyConnectionState(spotifyConnection.value))
    const appleMusicAvailable = computed(() => services.value?.appleMusic?.available === true)
    /** Whether the profile set up a streaming service, so the navigation offers them. */
    const available = computed(
        () => spotifyState.value !== 'not-configured' || appleMusicAvailable.value,
    )

    /** The service the transport bar shows in place of the own player. */
    const active = ref<StreamingServiceId | null>(null)

    // Spotify
    const spotifyPlayer = shallowRef<SpotifyPlayer | null>(null)
    const spotifyDevices = ref<SpotifyDevice[]>([])
    const spotifyStatus = ref<StreamingLoadStatus>('idle')
    /** Key of the message of the last failed request; null after a successful one. */
    const spotifyError = ref<string | null>(null)
    const spotifyBusy = ref(false)
    /** Device the lists play on; the active device of the account unless the user chose one. */
    const chosenDevice = ref<string | null>(null)
    const receivedAt = ref(0)
    const clock = ref(0)
    let viewers = 0
    let retryUntil = 0
    let ticker: ReturnType<typeof setInterval> | undefined

    const spotifyNow = computed(() =>
        spotifyNowPlaying(spotifyPlayer.value, Math.max(0, clock.value - receivedAt.value)),
    )
    const spotifyDevice = computed(
        () =>
            chosenDevice.value ??
            spotifyPlayer.value?.device?.id ??
            spotifyDevices.value.find((device) => device.isActive)?.id ??
            spotifyDevices.value[0]?.id ??
            null,
    )

    // Apple Music
    const appleMusic = shallowRef<AppleMusicPlayer | null>(null)
    const appleMusicStatus = ref<StreamingLoadStatus>('idle')
    const appleMusicAuthorized = ref(false)
    const appleMusicNow = shallowRef<StreamingNowPlaying>(nothingPlaying)
    const appleMusicError = ref<string | null>(null)
    let appleMusicLoading: Promise<AppleMusicPlayer | null> | null = null

    const nowPlaying = computed<StreamingNowPlaying>(() => {
        switch (active.value) {
            case 'spotify':
                return spotifyNow.value
            case 'apple-music':
                return appleMusicNow.value
            default:
                return nothingPlaying
        }
    })

    async function load(): Promise<void> {
        status.value = services.value ? 'ready' : 'loading'
        try {
            services.value = (await getStreamingServices()) ?? null
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    function replaceSpotify(connection: SpotifyConnection | undefined): void {
        if (connection) {
            services.value = {
                appleMusic: services.value?.appleMusic ?? { available: false },
                spotify: connection,
            }
        }
    }

    function updateTicker(): void {
        const playing = spotifyPlayer.value?.isPlaying === true
        if (playing && !ticker) {
            ticker = setInterval(() => (clock.value = Date.now()), 1000)
        } else if (!playing && ticker) {
            clearInterval(ticker)
            ticker = undefined
        }
    }

    function fail(error: unknown): void {
        spotifyError.value = streamingErrorKey(error)
        const wait = streamingRetryAfter(error)
        if (wait !== undefined) {
            retryUntil = Date.now() + wait * 1000
        }
    }

    /** Asks Spotify what plays and on which devices. */
    async function refreshSpotify(): Promise<void> {
        if (spotifyState.value !== 'connected' || Date.now() < retryUntil) {
            return
        }

        spotifyStatus.value = spotifyPlayer.value ? 'ready' : 'loading'
        try {
            const [playback, devices] = await Promise.all([getSpotifyPlayer(), getSpotifyDevices()])
            spotifyPlayer.value = playback ?? null
            spotifyDevices.value = devices?.devices ?? []
            receivedAt.value = Date.now()
            clock.value = receivedAt.value
            spotifyStatus.value = 'ready'
            spotifyError.value = null
        } catch (error) {
            spotifyStatus.value = spotifyPlayer.value ? 'ready' : 'error'
            fail(error)
            if (spotifyError.value === 'streaming.errors.authorizationFailed') {
                await load()
            }
        } finally {
            updateTicker()
        }
    }

    const polling = usePolling(refreshSpotify, spotifyPollingMilliseconds)

    function updatePolling(): void {
        if (viewers > 0 || active.value === 'spotify') {
            polling.start()
        } else {
            polling.stop()
        }
    }

    /** A page shows the Spotify playback: the app asks Spotify while at least one does. */
    function watchSpotify(): () => void {
        viewers++
        updatePolling()
        void refreshSpotify()
        let released = false
        return () => {
            if (!released) {
                released = true
                viewers--
                updatePolling()
            }
        }
    }

    function pauseOtherSources(service: StreamingServiceId): void {
        // Taken only here, so pages that only show the services do not start the player.
        const player = usePlayerStore()
        if (player.playback === 'playing') {
            player.pause()
        }

        if (service !== 'apple-music' && appleMusicNow.value.playback === 'playing') {
            appleMusic.value?.pause()
        }

        if (service !== 'spotify' && spotifyNow.value.playback === 'playing') {
            void sendSpotifyCommand({ type: 'Pause' }).catch(() => undefined)
        }
    }

    /** Shows a service in the transport bar and pauses the other sources. */
    function activate(service: StreamingServiceId): void {
        pauseOtherSources(service)
        active.value = service
        updatePolling()
    }

    /** Back to the own player in the transport bar; the service keeps what it does. */
    function deactivate(): void {
        active.value = null
        updatePolling()
    }

    /** Sends a command to Spotify, then asks what plays. */
    async function commandSpotify(command: SpotifyCommand): Promise<boolean> {
        if (spotifyBusy.value) {
            return false
        }

        spotifyBusy.value = true
        spotifyError.value = null
        if (command.type === 'Play') {
            activate('spotify')
        }

        try {
            await sendSpotifyCommand(command)
            if (spotifyPlayer.value && (command.type === 'Pause' || command.type === 'Play')) {
                spotifyPlayer.value = {
                    ...spotifyPlayer.value,
                    isPlaying: command.type === 'Play',
                    positionMilliseconds: Math.round(spotifyNow.value.position * 1000),
                }
                receivedAt.value = Date.now()
                clock.value = receivedAt.value
                updateTicker()
            }
            setTimeout(() => void refreshSpotify(), settleMilliseconds)
            return true
        } catch (error) {
            fail(error)
            return false
        } finally {
            spotifyBusy.value = false
        }
    }

    /** Plays a playlist or album (optionally from a song of it), or songs, on the chosen device. */
    function playSpotify(target: {
        contextUri?: string
        offsetUri?: string
        trackUris?: string[]
    }): Promise<boolean> {
        return commandSpotify({
            type: 'Play',
            deviceId: spotifyDevice.value,
            ...target,
        })
    }

    /** Moves the playback to another device of the account. */
    async function chooseSpotifyDevice(deviceId: string): Promise<void> {
        chosenDevice.value = deviceId
        if (spotifyPlayer.value?.isActive && spotifyPlayer.value.device?.id !== deviceId) {
            await commandSpotify({
                type: 'Transfer',
                deviceId,
                play: spotifyPlayer.value.isPlaying === true,
            })
        }
    }

    async function connect(code: string, state: string): Promise<void> {
        replaceSpotify(await connectSpotify(code, state))
    }

    async function disconnect(): Promise<void> {
        await disconnectSpotify()
        spotifyPlayer.value = null
        spotifyDevices.value = []
        if (active.value === 'spotify') {
            deactivate()
        }
        await load()
    }

    async function test(): Promise<SpotifyConnection | undefined> {
        const connection = await testSpotify()
        replaceSpotify(connection)
        return connection
    }

    /** Loads MusicKit with a developer token of the server, once. */
    function startAppleMusic(): Promise<AppleMusicPlayer | null> {
        appleMusicLoading ??= (async () => {
            appleMusicStatus.value = 'loading'
            appleMusicError.value = null
            try {
                const token = await getAppleMusicDeveloperToken()
                if (!token?.token) {
                    throw new Error('No developer token')
                }

                const music = await createAppleMusicPlayer(token.token, appVersion)
                const update = (): void => {
                    appleMusicAuthorized.value = music.authorized
                    appleMusicNow.value = music.nowPlaying()
                }
                music.subscribe(update)
                update()
                appleMusic.value = music
                appleMusicStatus.value = 'ready'
                return music
            } catch (error) {
                appleMusicStatus.value = 'error'
                appleMusicError.value = problemCodeOf(error)
                    ? streamingErrorKey(error)
                    : 'streaming.errors.musicKitUnavailable'
                appleMusicLoading = null
                return null
            }
        })()
        return appleMusicLoading
    }

    async function authorizeAppleMusic(): Promise<void> {
        const music = appleMusic.value ?? (await startAppleMusic())
        if (!music) {
            return
        }

        try {
            appleMusicAuthorized.value = await music.authorize()
            appleMusicError.value = null
        } catch {
            appleMusicError.value = 'streaming.errors.appleMusicSignIn'
        }
    }

    /**
     * The Music User Token for an import of the playlists of the library: loads MusicKit and signs
     * the user in first if needed. Null if Apple Music cannot be loaded or the sign-in failed.
     */
    async function appleMusicUserToken(): Promise<string | null> {
        const music = appleMusic.value ?? (await startAppleMusic())
        if (!music) {
            return null
        }

        if (!music.authorized) {
            await authorizeAppleMusic()
        }

        return music.userToken() ?? null
    }

    async function signOutAppleMusic(): Promise<void> {
        await appleMusic.value?.unauthorize()
        appleMusicAuthorized.value = false
        if (active.value === 'apple-music') {
            deactivate()
        }
    }

    async function playAppleMusicPlaylist(id: string): Promise<void> {
        const music = appleMusic.value
        if (!music) {
            return
        }

        activate('apple-music')
        try {
            await music.playPlaylist(id)
            appleMusicError.value = null
        } catch {
            appleMusicError.value = 'streaming.errors.unavailable'
        }
    }

    // The controls of the transport bar act on the active service.
    function play(): void {
        if (active.value === 'spotify') {
            void commandSpotify({
                type: 'Play',
                deviceId: spotifyDevice.value,
            })
        } else if (active.value === 'apple-music') {
            pauseOtherSources('apple-music')
            void appleMusic.value?.play()
        }
    }

    function pause(): void {
        if (active.value === 'spotify') {
            void commandSpotify({ type: 'Pause' })
        } else {
            appleMusic.value?.pause()
        }
    }

    function next(): void {
        if (active.value === 'spotify') {
            void commandSpotify({ type: 'Next' })
        } else {
            void appleMusic.value?.next()
        }
    }

    function previous(): void {
        if (active.value === 'spotify') {
            void commandSpotify({ type: 'Previous' })
        } else {
            void appleMusic.value?.previous()
        }
    }

    function seek(seconds: number): void {
        if (active.value === 'spotify') {
            void commandSpotify({
                type: 'Seek',
                positionMilliseconds: Math.round(Math.max(0, seconds) * 1000),
            })
        } else {
            void appleMusic.value?.seek(Math.max(0, seconds))
        }
    }

    function setVolume(volume: number): void {
        if (active.value === 'spotify') {
            void commandSpotify({
                type: 'Volume',
                volumePercent: Math.round(Math.min(1, Math.max(0, volume)) * 100),
            })
        } else {
            appleMusic.value?.setVolume(volume)
        }
    }

    /**
     * The own player started (the shell calls this): the active streaming service pauses and
     * leaves the transport bar.
     */
    function yieldToOwnPlayer(): void {
        if (!active.value) {
            return
        }

        if (active.value === 'spotify' && spotifyNow.value.playback === 'playing') {
            void sendSpotifyCommand({ type: 'Pause' }).catch(() => undefined)
        } else if (active.value === 'apple-music') {
            appleMusic.value?.pause()
        }
        deactivate()
    }

    /** Forgets everything of the profile, e.g. when the profile changes. */
    function clear(): void {
        services.value = null
        status.value = 'idle'
        active.value = null
        spotifyPlayer.value = null
        spotifyDevices.value = []
        spotifyStatus.value = 'idle'
        spotifyError.value = null
        chosenDevice.value = null
        retryUntil = 0
        updatePolling()
        updateTicker()
        // MusicKit keeps the sign-in in this browser; another profile must not use it.
        if (appleMusic.value?.authorized) {
            void appleMusic.value.unauthorize().catch(() => undefined)
        }
        appleMusic.value?.pause()
        appleMusicAuthorized.value = false
        appleMusicNow.value = nothingPlaying
        appleMusicError.value = null
    }

    watch(
        () => useSessionStore().token,
        () => clear(),
    )

    onScopeDispose(() => clearInterval(ticker))

    return {
        services,
        status,
        available,
        spotifyConnection,
        spotifyState,
        appleMusicAvailable,
        active,
        nowPlaying,
        spotifyPlayer,
        spotifyDevices,
        spotifyDevice,
        spotifyStatus,
        spotifyError,
        spotifyBusy,
        spotifyNow,
        appleMusic,
        appleMusicStatus,
        appleMusicAuthorized,
        appleMusicNow,
        appleMusicError,
        load,
        refreshSpotify,
        watchSpotify,
        activate,
        deactivate,
        commandSpotify,
        playSpotify,
        chooseSpotifyDevice,
        connect,
        disconnect,
        test,
        startAppleMusic,
        authorizeAppleMusic,
        appleMusicUserToken,
        signOutAppleMusic,
        playAppleMusicPlaylist,
        play,
        pause,
        next,
        previous,
        seek,
        setVolume,
        yieldToOwnPlayer,
        clear,
    }
})
