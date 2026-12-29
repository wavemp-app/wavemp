// The entries of the context menus of songs, albums, artists, playlists, smart playlists and wanted
// songs. Songs have one menu wherever they are shown, with the same base entries; a place (the
// queue, a playlist, Now Playing, ...) adds its entries in a group of its own.
// registerDefaultMenuActions adds them to the registry once; further entries can be registered
// after them (registerMenuActions).

import {
    type ArtistCredit,
    type FavoriteType,
    type PlayerViewMode,
    type Track,
} from '@/api/generated/schema'
import { artistsOf } from '@/library/artists'
import { stationOf } from '@/player/radio'
import {
    serviceLabelOf,
    serviceTokensOf,
    type SearchLinksState,
    type SearchSubject,
} from '@/searchLinks/presentation'
import type { IconSlotName } from '@/themes/iconSlots'
import { registerMenuActions, type MenuAction } from './registry'
import type {
    AlbumTarget,
    ArtistTarget,
    FullscreenContext,
    MenuServices,
    MenuTarget,
    PlaylistTarget,
    SmartPlaylistTarget,
    SongPlace,
    SongTarget,
    TrackSource,
    WantedTrackTarget,
} from './targets'

/** i18n keys of the ratings, from no rating (0) to five stars. */
const ratingLabels = ['none', 'one', 'two', 'three', 'four', 'five'] as const

function withAudio(tracks: readonly Track[]): Track[] {
    return tracks.filter((track) => track.hasAudio)
}

function idsOf(tracks: readonly Track[]): string[] {
    return tracks.flatMap((track) => (track.id ? [track.id] : []))
}

/** The song, if the menu is that of exactly one song. */
function single(target: SongTarget): Track | undefined {
    return target.tracks.length === 1 ? target.tracks[0] : undefined
}

function allFavorite(
    type: FavoriteType,
    items: readonly { id?: string | null; isFavorite?: boolean | null }[],
    services: MenuServices,
): boolean {
    const withId = items.filter((item) => item.id)
    return (
        withId.length > 0 &&
        withId.every((item) => services.isFavorite(type, item.id!, item.isFavorite))
    )
}

/** The favorite entry: adds all items, or removes them when all of them are favorites already. */
function favoriteAction<Target extends SongTarget | AlbumTarget | ArtistTarget>(
    type: FavoriteType,
    group: string,
    itemsOf: (target: Target) => readonly { id?: string | null; isFavorite?: boolean | null }[],
): MenuAction<Target> {
    return {
        id: 'favorite',
        group,
        label: (target, services) =>
            allFavorite(type, itemsOf(target), services)
                ? 'contextMenu.removeFavorite'
                : 'contextMenu.addFavorite',
        icon: (target, services) =>
            allFavorite(type, itemsOf(target), services) ? 'remove-favorite' : 'add-favorite',
        enabled: (target) => itemsOf(target).some((item) => item.id),
        run: (target, services) => {
            const value = !allFavorite(type, itemsOf(target), services)
            for (const item of itemsOf(target)) {
                if (item.id) {
                    services.setFavorite(type, item.id, value)
                }
            }
        },
    }
}

function allDisliked(tracks: readonly Track[], services: MenuServices): boolean {
    const withId = tracks.filter((track) => track.id)
    return (
        withId.length > 0 &&
        withId.every((track) => services.isDisliked(track.id!, track.isDisliked))
    )
}

/**
 * The thumbs down entry: gives it to all songs (which takes back their hearts), or takes it back
 * when all of them have it already.
 */
const dislikeAction: MenuAction<SongTarget> = {
    id: 'dislike',
    group: 'opinion',
    label: (target, services) =>
        allDisliked(target.tracks, services)
            ? 'contextMenu.removeDislike'
            : 'contextMenu.addDislike',
    icon: (target, services) =>
        allDisliked(target.tracks, services) ? 'remove-dislike' : 'add-dislike',
    enabled: (target) => idsOf(target.tracks).length > 0,
    run: (target, services) => {
        const value = !allDisliked(target.tracks, services)
        for (const id of idsOf(target.tracks)) {
            services.setDisliked(id, value)
        }
    },
}

/** Entries of the submenu "Rate": no rating and one to five stars, for all songs at once. */
function ratingActions(): MenuAction<SongTarget>[] {
    return ratingLabels.map((name, rating) => ({
        id: `rate-${rating}`,
        group: 'rate',
        label: `contextMenu.rating.${name}`,
        checked: (target: SongTarget, services: MenuServices) =>
            target.tracks.length > 0 &&
            target.tracks.every(
                (track) => !!track.id && services.ratingOf(track.id, track.rating) === rating,
            ),
        run: (target: SongTarget, services: MenuServices) => {
            for (const id of idsOf(target.tracks)) {
                services.rate(id, rating)
            }
        },
    }))
}

/**
 * What "Search on ..." searches for the target: one song of the library, an album or a wanted
 * song; nothing for several songs.
 */
export function searchSubjectOf(target: MenuTarget): SearchSubject | undefined {
    switch (target.type) {
        case 'song': {
            const id = target.tracks.length === 1 ? target.tracks[0]?.id : undefined
            return id ? { kind: 'track', id } : undefined
        }
        case 'album':
            return target.album.id ? { kind: 'album', id: target.album.id } : undefined
        case 'wanted-track':
            return target.wantedTrack.id
                ? { kind: 'wanted-track', id: target.wantedTrack.id }
                : undefined
        default:
            return undefined
    }
}

/**
 * The entries of the submenu "Search on ...": one link per service the server returned, in its
 * order, each opening the search page in a new tab; while they load or after a failure one
 * disabled entry that says so.
 */
function searchLinkActions<Target extends MenuTarget>(
    state: SearchLinksState,
): MenuAction<Target>[] {
    if (state.status !== 'ready') {
        return [
            {
                id: state.status === 'loading' ? 'search-loading' : 'search-failed',
                group: 'search',
                label:
                    state.status === 'loading'
                        ? 'contextMenu.searchLoading'
                        : 'contextMenu.searchFailed',
                enabled: () => false,
            },
        ]
    }

    const tokens = serviceTokensOf(state.links)
    return state.links.map((link, index) => {
        const label = serviceLabelOf(link)
        return {
            id: `search-${tokens[index]}`,
            group: 'search',
            label: label.key,
            ...(label.params ? { labelParams: label.params } : {}),
            icon: 'search-service',
            href: link.url ?? '',
        }
    })
}

/**
 * The entry "Search on ..." with a submenu of the services the admin shows (the server builds the
 * addresses); left out when the admin hides every service, disabled for several songs.
 */
function searchOnAction<Target extends SongTarget | AlbumTarget | WantedTrackTarget>(
    group: string,
): MenuAction<Target> {
    const entry = {
        id: 'search-on',
        group,
        label: 'contextMenu.searchOn',
        icon: 'search-on',
    } as const
    return {
        ...entry,
        enabled: () => false,
        children: [],
        expand: (target, services) => {
            const subject = searchSubjectOf(target)
            if (!subject) {
                return undefined
            }

            const state = services.searchLinks(subject)
            return [
                {
                    ...entry,
                    visible: () => state.status !== 'ready' || state.links.length > 0,
                    children: searchLinkActions<Target>(state),
                },
            ]
        },
    }
}

/** Places where the song plays already: "Play" has nothing to do there. */
const currentPlaces = new Set<SongPlace>(['now-playing', 'transport', 'compact-player'])

/** The artists of the song with an id to go to, if the menu is that of exactly one song. */
function artistsToVisit(target: SongTarget): ArtistCredit[] {
    const track = single(target)
    return track ? artistsOf(track).filter((artist) => !!artist.id) : []
}

function goToArtist(id: string, services: MenuServices): void {
    services.navigate({ name: 'library-artist', params: { id } })
}

/**
 * The entry that leads the menu where a song can be started: plays the list from the song on (in
 * the queue from its entry on), otherwise the songs alone.
 */
const playAction: MenuAction<SongTarget> = {
    id: 'play',
    group: 'lead',
    label: (target) => (target.queueEntry ? 'contextMenu.playFromHere' : 'contextMenu.play'),
    icon: 'play-now',
    visible: (target) => !target.place || !currentPlaces.has(target.place),
    enabled: (target) =>
        target.queueEntry
            ? target.queueEntry.index !== target.queueEntry.currentIndex
            : withAudio(target.tracks).length > 0,
    run: (target, services) => {
        if (target.queueEntry) {
            services.queue.play(target.queueEntry.key)
        } else if (target.playFrom && single(target)) {
            target.playFrom()
        } else {
            services.playTracks(withAudio(target.tracks), 0)
        }
    },
}

/**
 * The base entries of every song menu, in this order wherever a song is shown: play next and add to
 * the queue; add to a playlist; go to the album, to each artist and to the song, watch the video and
 * search the song on other services; heart, thumbs down and rating; a radio from the song; for
 * profiles the server allows it, edit the metadata, show the files, add to an own album and delete
 * the song. Entries that do not apply to the songs stay, disabled.
 */
export const baseSongActions: readonly MenuAction<SongTarget>[] = [
    {
        id: 'play-next',
        group: 'queue',
        label: 'contextMenu.playNext',
        icon: 'play-next',
        enabled: (target) => withAudio(target.tracks).length > 0,
        run: (target, services) => services.playNext(withAudio(target.tracks)),
    },
    {
        id: 'add-to-queue',
        group: 'queue',
        label: 'contextMenu.addToQueue',
        icon: 'add-to-queue',
        enabled: (target) => withAudio(target.tracks).length > 0,
        run: (target, services) => services.addToQueue(withAudio(target.tracks)),
    },
    {
        id: 'add-to-playlist',
        group: 'add',
        label: 'contextMenu.addToPlaylist',
        icon: 'add-to-playlist',
        enabled: (target) => idsOf(target.tracks).length > 0,
        run: (target, services) => services.addToPlaylist(idsOf(target.tracks)),
    },
    {
        id: 'album',
        group: 'go',
        label: 'contextMenu.album',
        icon: 'go-to-album',
        enabled: (target) => !!single(target)?.album?.id,
        run: (target, services) =>
            services.navigate({
                name: 'library-album',
                params: { id: single(target)!.album!.id! },
            }),
    },
    {
        id: 'artist',
        group: 'go',
        label: 'contextMenu.artist',
        icon: 'go-to-artist',
        enabled: (target) => artistsToVisit(target).length > 0,
        run: (target, services) => goToArtist(artistsToVisit(target)[0]!.id!, services),
        // A song of several artists has one entry per artist, each with the name of the artist.
        expand: (target) => {
            const artists = artistsToVisit(target)
            return artists.length < 2
                ? undefined
                : artists.map((artist, index) => ({
                      id: index === 0 ? 'artist' : `artist-${index + 1}`,
                      group: 'go',
                      label: 'contextMenu.artistNamed',
                      labelParams: { name: artist.name ?? '' },
                      icon: 'go-to-artist',
                      run: (_: SongTarget, services: MenuServices) =>
                          goToArtist(artist.id!, services),
                  }))
        },
    },
    {
        id: 'details',
        group: 'go',
        label: 'contextMenu.details',
        icon: 'info',
        enabled: (target) => !!single(target)?.id,
        run: (target, services) =>
            services.navigate({ name: 'library-track', params: { id: single(target)!.id! } }),
    },
    {
        id: 'watch-video',
        group: 'go',
        label: 'contextMenu.watchVideo',
        icon: 'watch-video',
        // The player plays the music and shows the video with it; songs without audio cannot play.
        enabled: (target) => {
            const track = single(target)
            return !!track?.id && !!track.hasVideo && !!track.hasAudio
        },
        run: (target, services) => services.watchVideo(single(target)!),
    },
    searchOnAction<SongTarget>('go'),
    favoriteAction<SongTarget>('Track', 'opinion', (target) => target.tracks),
    dislikeAction,
    {
        id: 'rate',
        group: 'opinion',
        label: 'contextMenu.rate',
        icon: 'rate',
        enabled: (target) => idsOf(target.tracks).length > 0,
        children: ratingActions(),
    },
    {
        id: 'start-radio',
        group: 'radio',
        label: 'contextMenu.startRadio',
        icon: 'start-radio',
        // A radio starts from one song.
        enabled: (target) => !!single(target)?.id,
        run: (target, services) => {
            const track = single(target)!
            // The song plays first (if it has an audio file), then the radio goes on from it.
            services.startRadio(
                { station: stationOf('Track', track.id!), name: track.title ?? undefined },
                withAudio([track]),
            )
        },
    },
    {
        id: 'edit-metadata',
        group: 'admin',
        label: 'contextMenu.editMetadata',
        icon: 'edit',
        visible: (_, services) => services.can('EditMetadata'),
        enabled: (target) => !!single(target)?.id,
        run: (target, services) =>
            services.navigate({
                name: 'library-track',
                params: { id: single(target)!.id! },
                query: { edit: 'metadata' },
            }),
    },
    {
        id: 'show-files',
        group: 'admin',
        label: 'contextMenu.showFiles',
        icon: 'show-files',
        visible: (_, services) => services.can('ManageFiles'),
        enabled: (target) => !!single(target)?.id,
        run: (target, services) =>
            services.navigate({
                name: 'admin-track-files',
                params: { id: single(target)!.id! },
            }),
    },
    {
        id: 'add-to-own-album',
        group: 'admin',
        label: 'contextMenu.addToOwnAlbum',
        icon: 'add-to-own-album',
        visible: (_, services) => services.can('ManageOwnAlbums'),
        // Own albums write tags, so only songs with an audio file can join one.
        enabled: (target) => idsOf(withAudio(target.tracks)).length > 0,
        run: (target, services) => services.addToOwnAlbum(idsOf(withAudio(target.tracks))),
    },
    {
        id: 'delete-song',
        group: 'admin',
        label: 'contextMenu.deleteSong',
        icon: 'delete',
        visible: (_, services) => services.can('DeleteSongs'),
        // The dialog shows what goes with one song; songs are deleted one at a time.
        enabled: (target) => !!single(target)?.id,
        run: (target, services) => services.deleteSong(single(target)!),
    },
]

/** The entries of an entry of the play queue (also of a radio), after the base entries. */
const queueEntryActions: readonly MenuAction<SongTarget>[] = [
    {
        id: 'move-next',
        group: 'queue-entry',
        label: 'contextMenu.moveNext',
        icon: 'play-next',
        visible: (target) => !!target.queueEntry,
        enabled: (target) => {
            const entry = target.queueEntry!
            return entry.index !== entry.currentIndex && entry.index !== entry.currentIndex + 1
        },
        run: (target, services) => services.queue.playNext(target.queueEntry!.key),
    },
    {
        id: 'move-up',
        group: 'queue-entry',
        label: 'contextMenu.moveUp',
        icon: 'move-up',
        visible: (target) => !!target.queueEntry,
        enabled: (target) => target.queueEntry!.index > 0,
        run: (target, services) => services.queue.move(target.queueEntry!.key, -1),
    },
    {
        id: 'move-down',
        group: 'queue-entry',
        label: 'contextMenu.moveDown',
        icon: 'move-down',
        visible: (target) => !!target.queueEntry,
        enabled: (target) => target.queueEntry!.index < target.queueEntry!.count - 1,
        run: (target, services) => services.queue.move(target.queueEntry!.key, 1),
    },
    {
        id: 'remove-from-queue',
        group: 'queue-entry',
        label: 'contextMenu.removeFromQueue',
        icon: 'remove-from-queue',
        visible: (target) => !!target.queueEntry,
        // The current entry stays; stopping ends it.
        enabled: (target) => target.queueEntry!.index !== target.queueEntry!.currentIndex,
        run: (target, services) => services.queue.remove(target.queueEntry!.key),
    },
]

/** The entry of a song autoplay or a radio keeps waiting after the queue. */
const autoplayEntryActions: readonly MenuAction<SongTarget>[] = [
    {
        id: 'remove-from-autoplay',
        group: 'autoplay',
        label: (target) =>
            target.autoplayEntry?.radio
                ? 'contextMenu.removeFromRadio'
                : 'contextMenu.removeFromAutoplay',
        icon: 'remove-from-queue',
        visible: (target) => !!target.autoplayEntry,
        run: (target) => target.autoplayEntry?.remove(),
    },
]

/** The entries of songs of a playlist on its page. */
const playlistEntryActions: readonly MenuAction<SongTarget>[] = [
    {
        id: 'move-up',
        group: 'playlist',
        label: 'contextMenu.moveUp',
        icon: 'move-up',
        visible: (target) => !!target.playlistEntry,
        enabled: (target) =>
            !!target.playlistEntry?.canMoveUp &&
            !target.playlistEntry.busy &&
            target.playlistEntry.count === 1,
        run: (target) => target.playlistEntry?.moveUp(),
    },
    {
        id: 'move-down',
        group: 'playlist',
        label: 'contextMenu.moveDown',
        icon: 'move-down',
        visible: (target) => !!target.playlistEntry,
        enabled: (target) =>
            !!target.playlistEntry?.canMoveDown &&
            !target.playlistEntry.busy &&
            target.playlistEntry.count === 1,
        run: (target) => target.playlistEntry?.moveDown(),
    },
    {
        id: 'remove-from-playlist',
        group: 'playlist',
        label: 'contextMenu.removeFromPlaylist',
        icon: 'remove-from-playlist',
        visible: (target) => !!target.playlistEntry,
        enabled: (target) => !!target.playlistEntry?.canRemove && !target.playlistEntry.busy,
        run: (target) => target.playlistEntry?.remove(),
    },
]

/** The entry of a song on the page of its own album (admins). */
const ownAlbumEntryActions: readonly MenuAction<SongTarget>[] = [
    {
        id: 'remove-from-own-album',
        group: 'own-album',
        label: 'contextMenu.removeFromOwnAlbum',
        icon: 'remove-from-playlist',
        visible: (target, services) => !!target.ownAlbumEntry && services.can('ManageOwnAlbums'),
        enabled: (target) => !target.ownAlbumEntry?.busy,
        run: (target) => target.ownAlbumEntry?.remove(),
    },
]

/** Songs selected in the review inbox (admins): they can be edited together there. */
const reviewEntryActions: readonly MenuAction<SongTarget>[] = [
    {
        id: 'edit-together',
        group: 'review',
        label: 'contextMenu.editTogether',
        icon: 'edit',
        visible: (target, services) => !!target.reviewEntry && services.can('EditMetadata'),
        run: (target) => target.reviewEntry?.editTogether(),
    },
]

const stageViews: readonly {
    mode: PlayerViewMode
    id: string
    label: string
    icon: IconSlotName
}[] = [
    {
        mode: 'Cover',
        id: 'view-cover',
        label: 'contextMenu.viewCover',
        icon: 'view-cover',
    },
    {
        mode: 'Video',
        id: 'view-video',
        label: 'contextMenu.viewVideo',
        icon: 'view-video',
    },
    {
        mode: 'Visualization',
        id: 'view-visualization',
        label: 'contextMenu.viewVisualization',
        icon: 'view-visualization',
    },
    {
        mode: 'Lyrics',
        id: 'view-lyrics',
        label: 'contextMenu.viewLyrics',
        icon: 'view-lyrics',
    },
]

/** The full screen of the current song: of the stage of Now Playing or of the full-screen player. */
function fullscreenOf(target: SongTarget): FullscreenContext | undefined {
    return target.fullscreen ?? target.nowPlaying?.fullscreen
}

/** The entries of the current song on the stage of Now Playing: its views, full screen, ... */
const nowPlayingActions: readonly MenuAction<SongTarget>[] = [
    ...stageViews.map(({ mode, id, label, icon }): MenuAction<SongTarget> => ({
        id,
        group: 'now-playing-view',
        label,
        icon,
        visible: (target) => !!target.nowPlaying?.views.some((view) => view.mode === mode),
        enabled: (target) =>
            !!target.nowPlaying?.views.some((view) => view.mode === mode && view.available),
        checked: (target) => target.nowPlaying?.selected === mode,
        run: (target) => target.nowPlaying?.selectView(mode),
    })),
    {
        id: 'fullscreen',
        group: 'now-playing',
        label: (target) =>
            fullscreenOf(target)?.active ? 'contextMenu.exitFullscreen' : 'contextMenu.fullscreen',
        icon: (target) => (fullscreenOf(target)?.active ? 'exit-fullscreen' : 'fullscreen'),
        visible: (target) => !!fullscreenOf(target),
        enabled: (target) => !!fullscreenOf(target)?.available,
        run: (target) => fullscreenOf(target)?.toggle(),
    },
    {
        id: 'edit-song-segments',
        group: 'now-playing',
        label: 'contextMenu.editSongSegments',
        icon: 'edit',
        visible: (target, services) => !!target.nowPlaying && services.can('EditMetadata'),
        // Where the song starts and ends in its video.
        enabled: (target) => !!single(target)?.id && !!single(target)?.hasVideo,
        run: (target, services) =>
            services.navigate({
                name: 'library-track',
                params: { id: single(target)!.id! },
                query: { edit: 'metadata', section: 'song-segments' },
            }),
    },
]

/**
 * The menu of one or more songs: "Play" where a song can be started, the base entries, then the
 * entries of the place in a group of their own.
 */
export const songActions: readonly MenuAction<SongTarget>[] = [
    playAction,
    ...baseSongActions,
    ...queueEntryActions,
    ...autoplayEntryActions,
    ...playlistEntryActions,
    ...ownAlbumEntryActions,
    ...reviewEntryActions,
    ...nowPlayingActions,
]

/** Plays all songs with audio of an album, an artist or a playlist, optionally shuffled. */
async function playSource(source: TrackSource, services: MenuServices, shuffle: boolean) {
    const tracks = withAudio(await services.tracksOf(source))
    if (tracks.length > 0) {
        services.playTracks(tracks, shuffle ? -1 : 0, { shuffle, source })
    }
}

function playActions<
    Target extends AlbumTarget | ArtistTarget | PlaylistTarget | SmartPlaylistTarget,
>(
    sourceOf: (target: Target) => TrackSource | undefined,
    hasTracks: (target: Target) => boolean,
): MenuAction<Target>[] {
    return [false, true].map((shuffle) => ({
        id: shuffle ? 'shuffle' : 'play',
        group: 'play',
        label: shuffle ? 'contextMenu.shuffle' : 'contextMenu.play',
        icon: shuffle ? 'shuffle-play' : 'play-now',
        enabled: (target: Target) => !!sourceOf(target) && hasTracks(target),
        run: (target: Target, services: MenuServices) =>
            playSource(sourceOf(target)!, services, shuffle),
    }))
}

function albumSource(target: AlbumTarget): TrackSource | undefined {
    return target.album.id ? { kind: 'album', id: target.album.id } : undefined
}

export const albumActions: readonly MenuAction<AlbumTarget>[] = [
    ...playActions<AlbumTarget>(albumSource, (target) => (target.album.trackCount ?? 0) > 0),
    {
        id: 'start-radio',
        group: 'play',
        label: 'contextMenu.startRadio',
        icon: 'start-radio',
        enabled: (target) => !!albumSource(target) && (target.album.trackCount ?? 0) > 0,
        run: (target, services) =>
            services.startRadio({
                station: stationOf('Album', target.album.id!),
                name: target.album.title ?? undefined,
            }),
    },
    {
        id: 'add-to-queue',
        group: 'play',
        label: 'contextMenu.addToQueue',
        icon: 'add-to-queue',
        enabled: (target) => !!albumSource(target) && (target.album.trackCount ?? 0) > 0,
        run: async (target, services) =>
            services.addToQueue(withAudio(await services.tracksOf(albumSource(target)!))),
    },
    {
        id: 'add-to-playlist',
        group: 'collection',
        label: 'contextMenu.addToPlaylist',
        icon: 'add-to-playlist',
        enabled: (target) => !!albumSource(target) && (target.album.trackCount ?? 0) > 0,
        run: async (target, services) =>
            services.addToPlaylist(idsOf(await services.tracksOf(albumSource(target)!))),
    },
    favoriteAction<AlbumTarget>('Album', 'collection', (target) => [target.album]),
    {
        id: 'add-to-own-album',
        group: 'admin',
        label: 'contextMenu.addToOwnAlbum',
        icon: 'add-to-own-album',
        visible: (_, services) => services.can('ManageOwnAlbums'),
        enabled: (target) => !!albumSource(target) && (target.album.trackCount ?? 0) > 0,
        run: async (target, services) =>
            services.addToOwnAlbum(idsOf(withAudio(await services.tracksOf(albumSource(target)!)))),
    },
    {
        id: 'artist',
        group: 'navigation',
        label: 'contextMenu.artist',
        icon: 'go-to-artist',
        enabled: (target) => !!target.album.artist?.id,
        run: (target, services) =>
            services.navigate({
                name: 'library-artist',
                params: { id: target.album.artist!.id! },
            }),
    },
    searchOnAction<AlbumTarget>('navigation'),
]

/** The menu of a wanted song (admins): search it on the services to buy or watch it. */
export const wantedTrackActions: readonly MenuAction<WantedTrackTarget>[] = [
    searchOnAction<WantedTrackTarget>('search'),
]

export const artistActions: readonly MenuAction<ArtistTarget>[] = [
    ...playActions<ArtistTarget>(
        (target) => (target.artist.id ? { kind: 'artist', id: target.artist.id } : undefined),
        (target) => (target.artist.trackCount ?? 0) > 0,
    ),
    {
        id: 'start-radio',
        group: 'play',
        label: 'contextMenu.startRadio',
        icon: 'start-radio',
        enabled: (target) => !!target.artist.id && (target.artist.trackCount ?? 0) > 0,
        run: (target, services) =>
            services.startRadio({
                station: stationOf('Artist', target.artist.id!),
                name: target.artist.name ?? undefined,
            }),
    },
    favoriteAction<ArtistTarget>('Artist', 'collection', (target) => [target.artist]),
]

export const playlistActions: readonly MenuAction<PlaylistTarget>[] = [
    ...playActions<PlaylistTarget>(
        (target) => (target.playlist.id ? { kind: 'playlist', id: target.playlist.id } : undefined),
        (target) => (target.playlist.trackCount ?? 0) > 0,
    ),
    {
        id: 'rename',
        group: 'edit',
        label: 'contextMenu.rename',
        icon: 'edit',
        enabled: (target) => !!target.playlist.id,
        run: (target, services) => services.renamePlaylist(target.playlist),
    },
    {
        id: 'change-cover',
        group: 'edit',
        label: 'contextMenu.changeCover',
        icon: 'change-cover',
        enabled: (target) => !!target.playlist.id,
        run: (target, services) => services.changePlaylistCover(target.playlist),
    },
    {
        id: 'delete',
        group: 'delete',
        label: 'contextMenu.deletePlaylist',
        icon: 'delete',
        enabled: (target) => !!target.playlist.id,
        run: (target, services) => services.deletePlaylist(target.playlist),
    },
]

export const smartPlaylistActions: readonly MenuAction<SmartPlaylistTarget>[] = [
    ...playActions<SmartPlaylistTarget>(
        (target) =>
            target.smartPlaylist.id
                ? { kind: 'smart-playlist', id: target.smartPlaylist.id }
                : undefined,
        (target) => (target.smartPlaylist.trackCount ?? 0) > 0,
    ),
    {
        id: 'edit-rules',
        group: 'edit',
        label: 'contextMenu.editRules',
        icon: 'edit',
        enabled: (target) => !!target.smartPlaylist.id,
        run: (target, services) =>
            services.navigate({
                name: 'smart-playlist-edit',
                params: { id: target.smartPlaylist.id! },
            }),
    },
    {
        id: 'convert',
        group: 'edit',
        label: 'contextMenu.convertToPlaylist',
        icon: 'convert-playlist',
        enabled: (target) => !!target.smartPlaylist.id,
        run: (target, services) => services.convertSmartPlaylist(target.smartPlaylist),
    },
    {
        id: 'delete',
        group: 'delete',
        label: 'contextMenu.deleteSmartPlaylist',
        icon: 'delete',
        enabled: (target) => !!target.smartPlaylist.id,
        run: (target, services) => services.deleteSmartPlaylist(target.smartPlaylist),
    },
]

let registered = false

/** Registers the entries above once. */
export function registerDefaultMenuActions(): void {
    if (registered) {
        return
    }

    registered = true
    registerMenuActions('song', songActions)
    registerMenuActions('album', albumActions)
    registerMenuActions('artist', artistActions)
    registerMenuActions('playlist', playlistActions)
    registerMenuActions('smart-playlist', smartPlaylistActions)
    registerMenuActions('wanted-track', wantedTrackActions)
}

/** Allows registerDefaultMenuActions to register again, after clearMenuActions (tests). */
export function resetDefaultMenuActions(): void {
    registered = false
}
