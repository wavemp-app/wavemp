import { useI18n } from 'vue-i18n'
import type { LocationQueryRaw } from 'vue-router'
import type {
    Album,
    Artist,
    Genre,
    Playlist,
    SmartPlaylist,
    Track,
    Year,
} from '@/api/generated/schema'
import type { Tile } from '@/components/library/TileList.vue'
import { useFormat } from '@/composables/useFormat'
import { artistLabelKey } from '@/library/presentation'

/** The part of the library a tile belongs to. */
export interface TileScope {
    /** The tile belongs to the "my music" of the profile. */
    myMusic?: boolean
}

function scopeQuery(scope: TileScope): LocationQueryRaw | undefined {
    return scope.myMusic ? { myMusic: 'true' } : undefined
}

/**
 * Tiles of the library lists: albums with cover and album artist, artists with their picture,
 * songs with cover and artist, genres, years, playlists and smart playlists. Albums, artists, songs and playlists bring
 * their context menu. Album and artist tiles of the "my music" open the page of the album or artist in the "my
 * music" (?myMusic=true), which shows only its songs of the "my music".
 */
export function useLibraryTiles() {
    const { t } = useI18n()
    const format = useFormat()

    function songs(count: number | null | undefined): string {
        return t('library.songCount', { count: format.number(count ?? 0) })
    }

    function album(item: Album, scope: TileScope = {}): Tile {
        const key = artistLabelKey(item.artist, item.isCompilation ?? false)
        return {
            id: item.id ?? '',
            kind: 'album',
            title: item.title ?? '',
            subtitle: key ? t(key) : (item.artist?.name ?? ''),
            to: { name: 'library-album', params: { id: item.id ?? '' }, query: scopeQuery(scope) },
            cover: { id: item.id ?? '', available: item.hasCover ?? false },
            menu: item.id ? { type: 'album', album: item } : undefined,
        }
    }

    function artist(item: Artist, scope: TileScope = {}): Tile {
        return {
            id: item.id ?? '',
            kind: 'artist',
            title: item.name ?? '',
            subtitle: songs(item.trackCount),
            to: { name: 'library-artist', params: { id: item.id ?? '' }, query: scopeQuery(scope) },
            artistPicture: { id: item.id ?? '', picture: item.picture },
            menu: item.id ? { type: 'artist', artist: item } : undefined,
        }
    }

    function track(item: Track): Tile {
        const key = artistLabelKey(item.artist)
        return {
            id: item.id ?? '',
            kind: 'track',
            title: item.title ?? '',
            subtitle: key ? t(key) : (item.artist?.name ?? ''),
            to: { name: 'library-track', params: { id: item.id ?? '' } },
            cover: { kind: 'track', id: item.id ?? '', available: item.hasCover ?? false },
            menu: item.id ? { type: 'song', place: 'tile', tracks: [item] } : undefined,
        }
    }

    function playlist(item: Playlist): Tile {
        return {
            id: item.id ?? '',
            kind: 'playlist',
            title: item.name ?? '',
            subtitle: songs(item.trackCount),
            to: { name: 'playlist', params: { id: item.id ?? '' } },
            playlistCover: { id: item.id ?? '', cover: item.cover },
            menu: item.id ? { type: 'playlist', playlist: item } : undefined,
        }
    }

    /** A smart playlist, with a badge that tells it apart from the normal playlists. */
    function smartPlaylist(item: SmartPlaylist): Tile {
        return {
            id: `smart:${item.id ?? ''}`,
            kind: 'smart-playlist',
            title: item.name ?? '',
            subtitle: songs(item.trackCount),
            to: { name: 'smart-playlist', params: { id: item.id ?? '' } },
            playlistCover: { id: item.id ?? '', cover: item.cover },
            menu: item.id ? { type: 'smart-playlist', smartPlaylist: item } : undefined,
            badge: 'smart-playlist',
        }
    }

    function genre(item: Genre): Tile {
        return {
            id: item.name ?? '',
            kind: 'genre',
            title: item.name ?? '',
            subtitle: songs(item.trackCount),
            to: { name: 'library-genre', params: { genre: item.name ?? '' } },
        }
    }

    function year(item: Year): Tile {
        const value = item.year ?? 0
        return {
            id: String(value),
            kind: 'year',
            title: format.year(value),
            subtitle: songs(item.trackCount),
            to: { name: 'library-year', params: { year: String(value) } },
        }
    }

    return { album, artist, track, genre, year, playlist, smartPlaylist }
}
