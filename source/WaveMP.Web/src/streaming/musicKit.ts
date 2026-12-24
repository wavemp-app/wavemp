// MusicKit on the web: the official script of Apple that signs the user in to Apple Music and
// plays the music of the subscription in this browser. The script is loaded from the servers of
// Apple only when the profile opens Apple Music, and configured with a developer token the server
// signs. The rest of the app only sees the small interface below, so tests can replace it.

import { musicKitScriptUrl, type StreamingNowPlaying } from './presentation'

/** A playlist of the library of the user at Apple Music. */
export interface AppleMusicPlaylist {
    readonly id: string
    readonly name: string
    readonly artworkUrl?: string
}

/** The part of MusicKit the app uses. */
export interface AppleMusicPlayer {
    readonly authorized: boolean
    authorize(): Promise<boolean>
    /**
     * The Music User Token of the sign-in, which the server needs to read the playlists of the
     * library for an import; undefined before the sign-in.
     */
    userToken(): string | undefined
    unauthorize(): Promise<void>
    playlists(
        offset: number,
        limit: number,
    ): Promise<{ items: AppleMusicPlaylist[]; total: number }>
    playPlaylist(id: string): Promise<void>
    play(): Promise<void>
    pause(): void
    next(): Promise<void>
    previous(): Promise<void>
    seek(seconds: number): Promise<void>
    setVolume(volume: number): void
    nowPlaying(): StreamingNowPlaying
    /** Calls back whenever the playback, the song, the position or the sign-in change. */
    subscribe(listener: () => void): () => void
}

interface MusicKitArtwork {
    url?: string
}

interface MusicKitItem {
    title?: string
    artistName?: string
    albumName?: string
    artwork?: MusicKitArtwork
}

interface MusicKitInstance {
    isAuthorized: boolean
    musicUserToken?: string
    isPlaying: boolean
    currentPlaybackTime: number
    currentPlaybackDuration: number
    volume: number
    nowPlayingItem?: MusicKitItem | null
    authorize(): Promise<string | undefined>
    unauthorize(): Promise<void>
    setQueue(options: { playlist: string; startPlaying?: boolean }): Promise<unknown>
    play(): Promise<void>
    pause(): void
    skipToNextItem(): Promise<void>
    skipToPreviousItem(): Promise<void>
    seekToTime(seconds: number): Promise<void>
    addEventListener(name: string, listener: () => void): void
    removeEventListener(name: string, listener: () => void): void
    api: {
        music(
            path: string,
            parameters?: Record<string, string | number>,
        ): Promise<{ data?: { data?: MusicKitResource[]; meta?: { total?: number } } }>
    }
}

interface MusicKitResource {
    id?: string
    attributes?: { name?: string; artwork?: MusicKitArtwork }
}

interface MusicKitGlobal {
    configure(options: {
        developerToken: string
        app: { name: string; build: string }
    }): Promise<MusicKitInstance>
}

declare global {
    interface Window {
        MusicKit?: MusicKitGlobal
    }
}

/** Events of MusicKit after which the app reads the state again. */
const events = [
    'authorizationStatusDidChange',
    'playbackStateDidChange',
    'nowPlayingItemDidChange',
    'playbackTimeDidChange',
    'playbackVolumeDidChange',
]

/** Size of the artwork the app asks for, in pixels. */
const artworkSize = 600
const thumbnailSize = 120

/** The address of an artwork of Apple Music in a size (the template has {w} and {h}). */
export function artworkUrl(artwork: MusicKitArtwork | undefined, size: number): string | undefined {
    return artwork?.url
        ? artwork.url.replace('{w}', String(size)).replace('{h}', String(size))
        : undefined
}

let loading: Promise<MusicKitGlobal> | null = null

/** Loads the script of MusicKit once; it announces itself with the event "musickitloaded". */
function loadScript(): Promise<MusicKitGlobal> {
    if (window.MusicKit) {
        return Promise.resolve(window.MusicKit)
    }

    loading ??= new Promise<MusicKitGlobal>((resolve, reject) => {
        const script = document.createElement('script')
        script.src = musicKitScriptUrl
        script.async = true
        document.addEventListener(
            'musickitloaded',
            () => (window.MusicKit ? resolve(window.MusicKit) : reject(new Error('MusicKit'))),
            { once: true },
        )
        script.addEventListener('error', () => {
            loading = null
            script.remove()
            reject(new Error('MusicKit could not be loaded'))
        })
        document.head.append(script)
    })
    return loading
}

function wrap(music: MusicKitInstance): AppleMusicPlayer {
    let signedIn: string | undefined
    return {
        get authorized() {
            return music.isAuthorized
        },
        async authorize() {
            signedIn = (await music.authorize()) || undefined
            return music.isAuthorized
        },
        userToken() {
            return music.isAuthorized ? music.musicUserToken || signedIn : undefined
        },
        unauthorize: () => music.unauthorize(),
        async playlists(offset, limit) {
            const response = await music.api.music('/v1/me/library/playlists', { offset, limit })
            const items = (response.data?.data ?? [])
                .filter((resource): resource is MusicKitResource & { id: string } => !!resource.id)
                .map((resource) => ({
                    id: resource.id,
                    name: resource.attributes?.name ?? '',
                    artworkUrl: artworkUrl(resource.attributes?.artwork, thumbnailSize),
                }))
            return { items, total: response.data?.meta?.total ?? offset + items.length }
        },
        async playPlaylist(id) {
            await music.setQueue({ playlist: id, startPlaying: true })
        },
        play: () => music.play(),
        pause: () => music.pause(),
        next: () => music.skipToNextItem(),
        previous: () => music.skipToPreviousItem(),
        seek: (seconds) => music.seekToTime(seconds),
        setVolume(volume) {
            music.volume = Math.min(1, Math.max(0, volume))
        },
        nowPlaying() {
            const item = music.nowPlayingItem
            if (!item) {
                return { playback: 'idle', position: 0, duration: 0 }
            }

            return {
                playback: music.isPlaying ? 'playing' : 'paused',
                title: item.title,
                artist: item.artistName,
                album: item.albumName,
                artworkUrl: artworkUrl(item.artwork, artworkSize),
                thumbnailUrl: artworkUrl(item.artwork, thumbnailSize),
                position: Math.max(0, music.currentPlaybackTime || 0),
                duration: Math.max(0, music.currentPlaybackDuration || 0),
                volume: music.volume,
            }
        },
        subscribe(listener) {
            for (const name of events) {
                music.addEventListener(name, listener)
            }
            return () => {
                for (const name of events) {
                    music.removeEventListener(name, listener)
                }
            }
        },
    }
}

/**
 * Loads and configures MusicKit with the developer token of the server. MusicKit keeps the sign-in
 * of the user in this browser; WaveMP stores nothing of the account.
 */
export async function createAppleMusicPlayer(
    developerToken: string,
    build: string,
): Promise<AppleMusicPlayer> {
    const musicKit = await loadScript()
    const music = await musicKit.configure({ developerToken, app: { name: 'WaveMP', build } })
    return wrap(music)
}
