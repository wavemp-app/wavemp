// The elements that have a context menu (targets) and the services their actions use. A target
// carries the element (one or more songs, an album, ...) and, where only the page knows how, what
// an action does there (e.g. play a list from a song on, move an entry of a playlist). Everything
// else the actions take from the services, so the actions stay plain functions that tests can run
// with fakes.

import type {
    Album,
    Artist,
    FavoriteType,
    Permission,
    PlayerViewMode,
    Playlist,
    SmartPlaylist,
    Track,
    WantedTrack,
} from '@/api/generated/schema'
import type { RouteLocationRaw } from 'vue-router'
import type { RadioChoice } from '@/player/radio'
import type { SearchLinksState, SearchSubject } from '@/searchLinks/presentation'

/**
 * An entry of a playlist on the page of the playlist: it can be moved and removed there. The values
 * follow the page while the menu is open, so they must never be copied (e.g. with a spread).
 */
export interface PlaylistEntryContext {
    readonly canMoveUp: boolean
    readonly canMoveDown: boolean
    /** At least one of the chosen entries is still in the list. */
    readonly canRemove: boolean
    /** A change of the playlist is running; the entries wait for it. */
    readonly busy: boolean
    /** Number of chosen entries, also those of wanted songs without file (which have no track). */
    readonly count: number
    moveUp(): void
    moveDown(): void
    /** Removes all chosen entries from the playlist. */
    remove(): void
}

/**
 * Where the menu of a song opens. The menu tells it themes as data-place; a few base entries follow
 * it (e.g. "Play" is left out where the song plays already).
 */
export type SongPlace =
    /**
     * A list of songs: the library, an album, artist, genre or mood, search, favorites, recently
     * played, a smart playlist or a playlist that cannot be changed here.
     */
    | 'list'
    /** A tile, e.g. a row of the home page. */
    | 'tile'
    /** The page of a playlist of the profile, whose songs can be moved and removed. */
    | 'playlist'
    | 'queue'
    /** The songs autoplay or a radio plays after the queue. */
    | 'autoplay'
    | 'now-playing'
    /** The transport bar and, on phones, the mini player and the full-screen player. */
    | 'transport'
    /** The mini player (compact mode) of the desktop. */
    | 'compact-player'
    | 'recap'
    | 'statistics'
    | 'own-album'
    | 'library-check'
    | 'review'
    | 'wanted'
    | 'files'

/** An entry of the play queue (also of a radio): it can be played, moved and removed there. */
export interface QueueEntryContext {
    readonly key: string
    readonly index: number
    readonly count: number
    /** Index of the current entry of the queue. */
    readonly currentIndex: number
}

/** A song that autoplay or a radio keeps waiting after the queue: it can be removed there. */
export interface AutoplayEntryContext {
    /** The song is one of a radio, not of autoplay. */
    readonly radio: boolean
    remove(): void
}

/** A song of an own album on its page (admins): it can be taken out of the album there. */
export interface OwnAlbumEntryContext {
    /** A change of the album is running; the song waits for it. */
    readonly busy: boolean
    remove(): void
}

/** Songs selected in the review inbox (admins): they can be edited together there. */
export interface ReviewEntryContext {
    /** Opens the editor of several songs of the review inbox with the selection. */
    editTogether(): void
}

/** A view of the stage of Now Playing and whether the current song offers it. */
export interface StageViewChoice {
    readonly mode: PlayerViewMode
    readonly available: boolean
}

/** The full screen of the video or the visualization the current song shows. */
export interface FullscreenContext {
    /** Whether the view shown has a full screen (the video or the visualization). */
    readonly available: boolean
    /** Whether it is shown in full screen. */
    readonly active: boolean
    toggle(): void
}

/** The stage of Now Playing: its views and the full screen of the view shown. */
export interface NowPlayingContext {
    readonly views: readonly StageViewChoice[]
    readonly selected: PlayerViewMode
    selectView(mode: PlayerViewMode): void
    readonly fullscreen: FullscreenContext
}

/**
 * One or more songs wherever songs are shown, e.g. the selected rows of a list, a tile of the home
 * page, an entry of the queue or the current song. Every song menu has the same base entries; the
 * contexts of a place add the entries of that place in a group of their own.
 */
export interface SongTarget {
    readonly type: 'song'
    readonly tracks: readonly Track[]
    readonly place?: SongPlace
    /** Plays the list the song belongs to from this song on (one song only). */
    readonly playFrom?: () => void
    /** The songs are entries of a playlist shown on its page. */
    readonly playlistEntry?: PlaylistEntryContext
    readonly queueEntry?: QueueEntryContext
    readonly autoplayEntry?: AutoplayEntryContext
    readonly ownAlbumEntry?: OwnAlbumEntryContext
    /** The songs are selected in the review inbox and can be edited together. */
    readonly reviewEntry?: ReviewEntryContext
    /** The song is the current song on the stage of Now Playing. */
    readonly nowPlaying?: NowPlayingContext
    /** The song is the current song of the full-screen player (phones), with its full screen. */
    readonly fullscreen?: FullscreenContext
}

export interface AlbumTarget {
    readonly type: 'album'
    readonly album: Album
}

export interface ArtistTarget {
    readonly type: 'artist'
    readonly artist: Artist
}

export interface PlaylistTarget {
    readonly type: 'playlist'
    readonly playlist: Playlist
}

export interface SmartPlaylistTarget {
    readonly type: 'smart-playlist'
    readonly smartPlaylist: SmartPlaylist
}

/** A wanted song in the list of the wanted songs (admins): a song of a playlist without a file. */
export interface WantedTrackTarget {
    readonly type: 'wanted-track'
    readonly wantedTrack: WantedTrack
}

export type MenuTarget =
    | SongTarget
    | AlbumTarget
    | ArtistTarget
    | PlaylistTarget
    | SmartPlaylistTarget
    | WantedTrackTarget

export type MenuTargetType = MenuTarget['type']

export type TargetOf<Type extends MenuTargetType> = Extract<MenuTarget, { type: Type }>

/** Where the songs of an album, an artist, a playlist or a smart playlist come from. */
export interface TrackSource {
    readonly kind: 'album' | 'artist' | 'playlist' | 'smart-playlist'
    readonly id: string
}

/** What the actions of the menus can do; the menu host provides it with the stores and the router. */
export interface MenuServices {
    /** Whether the server allows the profile to do this (e.g. edit metadata); see session.can. */
    can(permission: Permission): boolean
    playTracks(
        tracks: readonly Track[],
        start: number,
        options?: { shuffle?: boolean; source?: TrackSource },
    ): void
    playNext(tracks: readonly Track[]): void
    addToQueue(tracks: readonly Track[]): void
    /** Starts a radio in place of the queue; the first songs (of a song radio) play first. */
    startRadio(choice: RadioChoice, first?: readonly Track[]): void
    isFavorite(type: FavoriteType, id: string, fallback?: boolean | null): boolean
    setFavorite(type: FavoriteType, id: string, value: boolean): void
    isDisliked(id: string, fallback?: boolean | null): boolean
    /** Gives or takes back the thumbs down of a song; it takes back the heart of the song. */
    setDisliked(id: string, value: boolean): void
    ratingOf(id: string, fallback?: number | null): number
    rate(id: string, rating: number): void
    navigate(to: RouteLocationRaw): void
    /** Opens the dialog that adds the songs to a playlist. */
    addToPlaylist(trackIds: readonly string[]): void
    /** Opens the dialog that adds the songs to an own album (admins). */
    addToOwnAlbum(trackIds: readonly string[]): void
    /** Asks before the song is deleted, with what goes with it (admins). */
    deleteSong(track: Track): void
    /** Plays the song and shows its video on Now Playing. */
    watchVideo(track: Track): void
    /** All songs of an album, an artist, a playlist or a smart playlist, in the order they play. */
    tracksOf(source: TrackSource): Promise<Track[]>
    renamePlaylist(playlist: Playlist): void
    changePlaylistCover(playlist: Playlist): void
    /** Asks before the playlist is deleted. */
    deletePlaylist(playlist: Playlist): void
    /** Asks before the smart playlist becomes a normal playlist. */
    convertSmartPlaylist(smartPlaylist: SmartPlaylist): void
    /** Asks before the smart playlist is deleted. */
    deleteSmartPlaylist(smartPlaylist: SmartPlaylist): void
    /**
     * The search pages of a song, an album or a wanted song on the services of "Search on ...", as
     * the server built them; the menu host loads them when the menu opens.
     */
    searchLinks(subject: SearchSubject): SearchLinksState
    /** The entries of the play queue; on a remote they act on the device that plays. */
    readonly queue: {
        play(key: string): void
        playNext(key: string): void
        move(key: string, offset: -1 | 1): void
        remove(key: string): void
    }
}
