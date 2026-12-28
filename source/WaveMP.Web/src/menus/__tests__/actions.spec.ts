import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { type SearchLink, type Track } from '@/api/generated/schema'
import { registerDefaultMenuActions, resetDefaultMenuActions } from '../actions'
import {
    clearMenuActions,
    registerMenuActions,
    resolveMenu,
    runMenuAction,
    type ResolvedMenuEntry,
} from '../registry'
import type { MenuServices, MenuTarget, NowPlayingContext, SongTarget } from '../targets'
import { fixture } from '@/api/__tests__/fixtures'
import type { SearchLinksState } from '@/searchLinks/presentation'

const album = { id: 'album-1', title: 'First Album' }
const artist = { id: 'artist-1', name: 'Alpha Band' }
const song: Track = fixture({
    id: 'song',
    title: 'Song',
    album: fixture(album),
    artist,
    hasAudio: true,
    hasVideo: true,
    rating: 3,
})
const plain: Track = fixture({
    id: 'plain',
    title: 'Plain',
    album: fixture(album),
    artist,
    hasAudio: true,
    rating: 3,
})
const clip: Track = fixture({ id: 'clip', title: 'Clip', hasAudio: false, hasVideo: true })

function fakeServices(overrides: Partial<MenuServices> = {}): MenuServices {
    const favorites = new Set<string>()
    const ratings = new Map<string, number>()
    const dislikes = new Set<string>()
    return {
        can: () => false,
        playTracks: vi.fn(),
        playNext: vi.fn(),
        addToQueue: vi.fn(),
        startRadio: vi.fn(),
        isFavorite: (type, id, fallback) => favorites.has(`${type}:${id}`) || !!fallback,
        setFavorite: vi.fn((type, id, value) => {
            if (value) {
                favorites.add(`${type}:${id}`)
            } else {
                favorites.delete(`${type}:${id}`)
            }
        }),
        isDisliked: (id, fallback) => dislikes.has(id) || !!fallback,
        setDisliked: vi.fn((id, value) => {
            if (value) {
                dislikes.add(id)
            } else {
                dislikes.delete(id)
            }
        }),
        ratingOf: (id, fallback) => ratings.get(id) ?? fallback ?? 0,
        rate: vi.fn((id, rating) => ratings.set(id, rating)),
        navigate: vi.fn(),
        addToPlaylist: vi.fn(),
        addToOwnAlbum: vi.fn(),
        deleteSong: vi.fn(),
        watchVideo: vi.fn(),
        tracksOf: vi.fn(() => Promise.resolve([plain, clip, song])),
        renamePlaylist: vi.fn(),
        changePlaylistCover: vi.fn(),
        deletePlaylist: vi.fn(),
        convertSmartPlaylist: vi.fn(),
        deleteSmartPlaylist: vi.fn(),
        searchLinks: () => ({ status: 'loading' }),
        queue: { play: vi.fn(), playNext: vi.fn(), move: vi.fn(), remove: vi.fn() },
        ...overrides,
    }
}

/** Services of a profile the server allows everything (an admin). */
function adminServices(overrides: Partial<MenuServices> = {}): MenuServices {
    return fakeServices({ can: () => true, ...overrides })
}

/** The base entries of the menu of one song of an album with an artist, audio and a video. */
const baseOfSong = [
    'play-next',
    'add-to-queue',
    '|',
    'add-to-playlist',
    '|',
    'album',
    'artist',
    'details',
    'watch-video',
    'search-on',
    '|',
    'favorite',
    'dislike',
    'rate',
    '|',
    'start-radio',
]

/** Ids of the entries, disabled ones with a minus, checked ones with a star, separators as |. */
function summary(entries: readonly ResolvedMenuEntry[]): string[] {
    return entries.map((entry) =>
        entry.separator
            ? '|'
            : `${entry.disabled ? '-' : ''}${entry.id}${entry.checked ? '*' : ''}`,
    )
}

beforeEach(() => {
    clearMenuActions()
    resetDefaultMenuActions()
    registerDefaultMenuActions()
})

afterEach(() => {
    clearMenuActions()
    resetDefaultMenuActions()
})

describe('registry', () => {
    it('adds actions per type after the registered ones, divided by group', () => {
        registerMenuActions('artist', [
            { id: 'extra', group: 'more', label: 'contextMenu.details', run: vi.fn() },
        ])

        const entries = resolveMenu(
            { type: 'artist', artist: fixture({ ...artist, trackCount: 2 }) },
            fakeServices(),
        )
        expect(summary(entries)).toEqual([
            'play',
            'shuffle',
            'start-radio',
            '|',
            'favorite',
            '|',
            'extra',
        ])
    })

    it('runs no action that is hidden or disabled', async () => {
        const services = fakeServices()
        const target: SongTarget = { type: 'song', tracks: [clip] }

        expect(await runMenuAction(target, 'play', services)).toBe(false)
        expect(await runMenuAction(target, 'edit-metadata', services)).toBe(false)
        expect(await runMenuAction(target, 'unknown', services)).toBe(false)
        expect(services.playTracks).not.toHaveBeenCalled()
        expect(services.navigate).not.toHaveBeenCalled()
    })
})

describe('menu of songs', () => {
    it('lists play and the base entries of one song and leaves those of admins out', () => {
        const entries = resolveMenu({ type: 'song', tracks: [song] }, fakeServices())

        expect(summary(entries)).toEqual(['play', '|', ...baseOfSong])
        expect(entries.find((entry) => entry.id === 'favorite')?.labelKey).toBe(
            'contextMenu.addFavorite',
        )
        expect(entries.find((entry) => entry.id === 'play-next')?.group).toBe('queue')
        expect(summary(entries.find((entry) => entry.id === 'rate')?.children ?? [])).toEqual([
            'rate-0',
            'rate-1',
            'rate-2',
            'rate-3*',
            'rate-4',
            'rate-5',
        ])
    })

    it('shows the base entries in the same order in every place', () => {
        const services = fakeServices()
        const places: SongTarget[] = [
            { type: 'song', place: 'list', tracks: [song], playFrom: vi.fn() },
            { type: 'song', place: 'tile', tracks: [song] },
            { type: 'song', place: 'recap', tracks: [song] },
            {
                type: 'song',
                place: 'queue',
                tracks: [song],
                queueEntry: { key: 'q', index: 0, count: 2, currentIndex: 1 },
            },
            {
                type: 'song',
                place: 'autoplay',
                tracks: [song],
                autoplayEntry: { radio: false, remove: vi.fn() },
            },
            { type: 'song', place: 'transport', tracks: [song] },
            { type: 'song', place: 'compact-player', tracks: [song] },
            { type: 'song', place: 'now-playing', tracks: [song], nowPlaying: stage() },
        ]

        for (const target of places) {
            const ids = summary(resolveMenu(target, services))
            const start = ids.indexOf('play-next')
            expect(ids.slice(start, start + baseOfSong.length), target.place).toEqual(baseOfSong)
        }
    })

    it('leaves "Play" out where the song plays already', () => {
        const services = fakeServices()

        for (const place of ['now-playing', 'transport', 'compact-player'] as const) {
            expect(summary(resolveMenu({ type: 'song', place, tracks: [song] }, services))).toEqual(
                baseOfSong,
            )
        }
    })

    it('shows the entries the server allows and greys out what a song without audio cannot do', () => {
        const entries = resolveMenu({ type: 'song', tracks: [clip] }, adminServices())

        expect(summary(entries)).toEqual([
            '-play',
            '|',
            '-play-next',
            '-add-to-queue',
            '|',
            'add-to-playlist',
            '|',
            '-album',
            '-artist',
            'details',
            '-watch-video',
            'search-on',
            '|',
            'favorite',
            'dislike',
            'rate',
            '|',
            'start-radio',
            '|',
            'edit-metadata',
            'show-files',
            '-add-to-own-album',
            'delete-song',
        ])
    })

    it('shows each entry of the administration only with its permission', () => {
        const allowed = (permission: string) => permission === 'ManageFiles'
        const entries = resolveMenu(
            { type: 'song', tracks: [song] },
            fakeServices({ can: allowed }),
        )

        expect(summary(entries).slice(-2)).toEqual(['|', 'show-files'])
    })

    it('asks to delete one song where the server allows it', async () => {
        const services = adminServices()
        const target: SongTarget = { type: 'song', tracks: [song] }

        await runMenuAction(target, 'delete-song', services)

        expect(services.deleteSong).toHaveBeenCalledWith(song)
        const listener = resolveMenu(target, fakeServices({ can: () => false }))
        expect(listener.some((entry) => entry.id === 'delete-song')).toBe(false)
    })

    it('applies to all selected songs where it makes sense', async () => {
        const services = adminServices()
        const target: SongTarget = { type: 'song', tracks: [song, clip, plain] }

        expect(summary(resolveMenu(target, services))).toEqual([
            'play',
            '|',
            'play-next',
            'add-to-queue',
            '|',
            'add-to-playlist',
            '|',
            '-album',
            '-artist',
            '-details',
            '-watch-video',
            '-search-on',
            '|',
            'favorite',
            'dislike',
            'rate',
            '|',
            '-start-radio',
            '|',
            '-edit-metadata',
            '-show-files',
            'add-to-own-album',
            '-delete-song',
        ])

        await runMenuAction(target, 'play', services)
        expect(services.playTracks).toHaveBeenCalledWith([song, plain], 0)
        await runMenuAction(target, 'play-next', services)
        expect(services.playNext).toHaveBeenCalledWith([song, plain])
        await runMenuAction(target, 'add-to-playlist', services)
        expect(services.addToPlaylist).toHaveBeenCalledWith(['song', 'clip', 'plain'])
        await runMenuAction(target, 'add-to-own-album', services)
        expect(services.addToOwnAlbum).toHaveBeenCalledWith(['song', 'plain'])
        await runMenuAction(target, 'rate-5', services)
        expect(vi.mocked(services.rate).mock.calls).toEqual([
            ['song', 5],
            ['clip', 5],
            ['plain', 5],
        ])
        const rate = resolveMenu(target, services).find((entry) => entry.id === 'rate')
        expect(rate?.children?.find((entry) => entry.checked)?.id).toBe('rate-5')
        expect(await runMenuAction(target, 'start-radio', services)).toBe(false)
    })

    it('has one entry per artist of a song with several artists', async () => {
        const services = fakeServices()
        const duet: Track = fixture({
            ...song,
            artists: [
                { id: 'artist-1', name: 'Alpha Band', role: 'Main' },
                { id: 'artist-2', name: 'Beta', role: 'Featured' },
            ],
        })
        const entries = resolveMenu({ type: 'song', tracks: [duet] }, services)

        expect(summary(entries).slice(6, 12)).toEqual([
            '|',
            'album',
            'artist',
            'artist-2',
            'details',
            'watch-video',
        ])
        expect(entries.find((entry) => entry.id === 'artist-2')).toMatchObject({
            labelKey: 'contextMenu.artistNamed',
            labelParams: { name: 'Beta' },
            icon: 'go-to-artist',
        })
        await runMenuAction({ type: 'song', tracks: [duet] }, 'artist-2', services)
        expect(services.navigate).toHaveBeenCalledWith({
            name: 'library-artist',
            params: { id: 'artist-2' },
        })
        expect(
            resolveMenu({ type: 'song', tracks: [song] }, services).find(
                (entry) => entry.id === 'artist',
            ),
        ).toMatchObject({ labelKey: 'contextMenu.artist' })
    })

    it('marks all songs as favorites, and removes them once all of them are', async () => {
        const services = fakeServices()
        const target: SongTarget = { type: 'song', tracks: [song, { ...plain, isFavorite: true }] }

        await runMenuAction(target, 'favorite', services)
        expect(vi.mocked(services.setFavorite).mock.calls).toEqual([
            ['Track', 'song', true],
            ['Track', 'plain', true],
        ])
        expect(
            resolveMenu(target, services).find((entry) => entry.id === 'favorite'),
        ).toMatchObject({ labelKey: 'contextMenu.removeFavorite', icon: 'remove-favorite' })

        vi.mocked(services.setFavorite).mockClear()
        await runMenuAction({ type: 'song', tracks: [song] }, 'favorite', services)
        expect(services.setFavorite).toHaveBeenCalledWith('Track', 'song', false)
    })

    it('gives all songs the thumbs down, and takes it back once all of them have it', async () => {
        const services = fakeServices()
        const target: SongTarget = { type: 'song', tracks: [song, { ...plain, isDisliked: true }] }

        expect(resolveMenu(target, services).find((entry) => entry.id === 'dislike')).toMatchObject(
            { labelKey: 'contextMenu.addDislike', icon: 'add-dislike' },
        )
        await runMenuAction(target, 'dislike', services)
        expect(vi.mocked(services.setDisliked).mock.calls).toEqual([
            ['song', true],
            ['plain', true],
        ])
        expect(resolveMenu(target, services).find((entry) => entry.id === 'dislike')).toMatchObject(
            { labelKey: 'contextMenu.removeDislike', icon: 'remove-dislike' },
        )

        vi.mocked(services.setDisliked).mockClear()
        await runMenuAction({ type: 'song', tracks: [song] }, 'dislike', services)
        expect(services.setDisliked).toHaveBeenCalledWith('song', false)
    })

    it('plays the list from the song where the list offers it', async () => {
        const services = fakeServices()
        const playFrom = vi.fn()

        await runMenuAction({ type: 'song', tracks: [song], playFrom }, 'play', services)

        expect(playFrom).toHaveBeenCalledOnce()
        expect(services.playTracks).not.toHaveBeenCalled()
    })

    it('leads to album, artist, video, metadata and files of one song', async () => {
        const services = adminServices()
        const target: SongTarget = { type: 'song', tracks: [song] }

        for (const id of ['details', 'album', 'artist', 'edit-metadata', 'show-files']) {
            await runMenuAction(target, id, services)
        }
        await runMenuAction(target, 'watch-video', services)

        expect(vi.mocked(services.navigate).mock.calls.map(([to]) => to)).toEqual([
            { name: 'library-track', params: { id: 'song' } },
            { name: 'library-album', params: { id: 'album-1' } },
            { name: 'library-artist', params: { id: 'artist-1' } },
            { name: 'library-track', params: { id: 'song' }, query: { edit: 'metadata' } },
            { name: 'admin-track-files', params: { id: 'song' } },
        ])
        expect(services.watchVideo).toHaveBeenCalledWith(song)
    })

    it('moves and removes entries on the page of a playlist', async () => {
        const services = fakeServices()
        const entry = {
            count: 1,
            canMoveUp: false,
            canMoveDown: true,
            canRemove: true,
            busy: false,
            moveUp: vi.fn(),
            moveDown: vi.fn(),
            remove: vi.fn(),
        }
        const one: SongTarget = {
            type: 'song',
            place: 'playlist',
            tracks: [song],
            playlistEntry: entry,
        }

        expect(summary(resolveMenu(one, services)).slice(-4)).toEqual([
            '|',
            '-move-up',
            'move-down',
            'remove-from-playlist',
        ])
        await runMenuAction(one, 'move-down', services)
        expect(entry.moveDown).toHaveBeenCalledOnce()

        const several: SongTarget = {
            type: 'song',
            tracks: [song, plain],
            playlistEntry: { ...entry, count: 2 },
        }
        expect(summary(resolveMenu(several, services)).slice(-3)).toEqual([
            '-move-up',
            '-move-down',
            'remove-from-playlist',
        ])
        await runMenuAction(several, 'remove-from-playlist', services)
        expect(entry.remove).toHaveBeenCalledOnce()

        const busy: SongTarget = { ...one, playlistEntry: { ...entry, busy: true } }
        expect(summary(resolveMenu(busy, services)).slice(-3)).toEqual([
            '-move-up',
            '-move-down',
            '-remove-from-playlist',
        ])

        const gone: SongTarget = {
            ...one,
            playlistEntry: { ...entry, canMoveDown: false, canRemove: false },
        }
        expect(summary(resolveMenu(gone, services)).slice(-3)).toEqual([
            '-move-up',
            '-move-down',
            '-remove-from-playlist',
        ])
        entry.remove.mockClear()
        expect(await runMenuAction(gone, 'remove-from-playlist', services)).toBe(false)
        expect(entry.remove).not.toHaveBeenCalled()
    })
})

describe('menus of albums, artists, playlists and smart playlists', () => {
    it('plays, shuffles and queues the songs with audio of an album', async () => {
        const services = fakeServices()
        const target: MenuTarget = {
            type: 'album',
            album: fixture({ ...album, artist, trackCount: 3 }),
        }

        expect(summary(resolveMenu(target, services))).toEqual([
            'play',
            'shuffle',
            'start-radio',
            'add-to-queue',
            '|',
            'add-to-playlist',
            'favorite',
            '|',
            'artist',
            'search-on',
        ])

        await runMenuAction(target, 'play', services)
        await runMenuAction(target, 'shuffle', services)
        await runMenuAction(target, 'add-to-queue', services)
        await runMenuAction(target, 'add-to-playlist', services)
        await runMenuAction(target, 'favorite', services)
        await runMenuAction(target, 'artist', services)

        expect(services.tracksOf).toHaveBeenCalledWith({ kind: 'album', id: 'album-1' })
        expect(vi.mocked(services.playTracks).mock.calls).toEqual([
            [[plain, song], 0, { shuffle: false, source: { kind: 'album', id: 'album-1' } }],
            [[plain, song], -1, { shuffle: true, source: { kind: 'album', id: 'album-1' } }],
        ])
        expect(services.addToQueue).toHaveBeenCalledWith([plain, song])
        expect(services.addToPlaylist).toHaveBeenCalledWith(['plain', 'clip', 'song'])
        expect(services.setFavorite).toHaveBeenCalledWith('Album', 'album-1', true)
        expect(services.navigate).toHaveBeenCalledWith({
            name: 'library-artist',
            params: { id: 'artist-1' },
        })
    })

    it('greys out playing an empty album and the artist of an album without one', () => {
        const entries = resolveMenu(
            { type: 'album', album: fixture({ id: 'empty', trackCount: 0 }) },
            fakeServices(),
        )

        expect(summary(entries)).toEqual([
            '-play',
            '-shuffle',
            '-start-radio',
            '-add-to-queue',
            '|',
            '-add-to-playlist',
            'favorite',
            '|',
            '-artist',
            'search-on',
        ])
    })

    it('starts the radio of a song, an album or an artist', async () => {
        const services = fakeServices()

        await runMenuAction({ type: 'song', tracks: [song] }, 'start-radio', services)
        await runMenuAction({ type: 'song', tracks: [clip] }, 'start-radio', services)
        await runMenuAction(
            { type: 'album', album: fixture({ ...album, trackCount: 3 }) },
            'start-radio',
            services,
        )
        await runMenuAction(
            { type: 'artist', artist: fixture({ ...artist, trackCount: 3 }) },
            'start-radio',
            services,
        )

        expect(vi.mocked(services.startRadio).mock.calls).toEqual([
            [{ station: { kind: 'Track', seedId: 'song' }, name: 'Song' }, [song]],
            [{ station: { kind: 'Track', seedId: 'clip' }, name: 'Clip' }, []],
            [{ station: { kind: 'Album', seedId: 'album-1' }, name: 'First Album' }],
            [{ station: { kind: 'Artist', seedId: 'artist-1' }, name: 'Alpha Band' }],
        ])
        expect(summary(resolveMenu({ type: 'song', tracks: [song, plain] }, services))).toContain(
            '-start-radio',
        )
    })

    it('plays and marks an artist', async () => {
        const services = fakeServices()
        const target: MenuTarget = { type: 'artist', artist: fixture({ ...artist, trackCount: 3 }) }

        await runMenuAction(target, 'shuffle', services)
        await runMenuAction(target, 'favorite', services)

        expect(services.tracksOf).toHaveBeenCalledWith({ kind: 'artist', id: 'artist-1' })
        expect(services.playTracks).toHaveBeenCalledWith([plain, song], -1, {
            shuffle: true,
            source: { kind: 'artist', id: 'artist-1' },
        })
        expect(services.setFavorite).toHaveBeenCalledWith('Artist', 'artist-1', true)
    })

    it('plays, renames, changes the cover of and deletes a playlist', async () => {
        const services = fakeServices()
        const playlist = { id: 'list', name: 'Mix', trackCount: 2 }
        const target: MenuTarget = { type: 'playlist', playlist: fixture(playlist) }

        expect(summary(resolveMenu(target, services))).toEqual([
            'play',
            'shuffle',
            '|',
            'rename',
            'change-cover',
            '|',
            'delete',
        ])

        await runMenuAction(target, 'play', services)
        await runMenuAction(target, 'rename', services)
        await runMenuAction(target, 'change-cover', services)
        await runMenuAction(target, 'delete', services)

        expect(services.tracksOf).toHaveBeenCalledWith({ kind: 'playlist', id: 'list' })
        expect(services.renamePlaylist).toHaveBeenCalledWith(playlist)
        expect(services.changePlaylistCover).toHaveBeenCalledWith(playlist)
        expect(services.deletePlaylist).toHaveBeenCalledWith(playlist)
    })

    it('greys out playing an empty playlist', () => {
        const entries = resolveMenu(
            { type: 'playlist', playlist: fixture({ id: 'list', trackCount: 0 }) },
            fakeServices(),
        )

        expect(summary(entries).slice(0, 2)).toEqual(['-play', '-shuffle'])
    })

    it('plays, edits, converts and deletes a smart playlist', async () => {
        const services = fakeServices()
        const smartPlaylist = { id: 'smart', name: 'Good', trackCount: 3 }
        const target: MenuTarget = { type: 'smart-playlist', smartPlaylist: fixture(smartPlaylist) }

        expect(summary(resolveMenu(target, services))).toEqual([
            'play',
            'shuffle',
            '|',
            'edit-rules',
            'convert',
            '|',
            'delete',
        ])

        await runMenuAction(target, 'shuffle', services)
        await runMenuAction(target, 'edit-rules', services)
        await runMenuAction(target, 'convert', services)
        await runMenuAction(target, 'delete', services)

        expect(services.tracksOf).toHaveBeenCalledWith({ kind: 'smart-playlist', id: 'smart' })
        expect(services.playTracks).toHaveBeenCalledWith([plain, song], -1, {
            shuffle: true,
            source: { kind: 'smart-playlist', id: 'smart' },
        })
        expect(services.navigate).toHaveBeenCalledWith({
            name: 'smart-playlist-edit',
            params: { id: 'smart' },
        })
        expect(services.convertSmartPlaylist).toHaveBeenCalledWith(smartPlaylist)
        expect(services.deleteSmartPlaylist).toHaveBeenCalledWith(smartPlaylist)
    })

    it('greys out playing a smart playlist without songs', () => {
        const entries = resolveMenu(
            { type: 'smart-playlist', smartPlaylist: fixture({ id: 'smart', trackCount: 0 }) },
            fakeServices(),
        )

        expect(summary(entries).slice(0, 2)).toEqual(['-play', '-shuffle'])
    })
})

describe('entries of the places of a song', () => {
    const entry = (index: number): SongTarget => ({
        type: 'song',
        place: 'queue',
        tracks: [song],
        queueEntry: { key: `q${index}`, index, count: 4, currentIndex: 1 },
    })

    it('greys out what does not apply to the position of a queue entry', () => {
        const services = fakeServices()
        const place = (index: number) => {
            const ids = summary(resolveMenu(entry(index), services))
            return [ids[0], ...ids.slice(ids.lastIndexOf('|') + 1)]
        }

        expect(place(0)).toEqual([
            'play',
            'move-next',
            '-move-up',
            'move-down',
            'remove-from-queue',
        ])
        expect(place(1)).toEqual([
            '-play',
            '-move-next',
            'move-up',
            'move-down',
            '-remove-from-queue',
        ])
        expect(place(2)[1]).toBe('-move-next')
        expect(place(3)).toEqual([
            'play',
            'move-next',
            'move-up',
            '-move-down',
            'remove-from-queue',
        ])
        expect(resolveMenu(entry(0), services)[0]?.labelKey).toBe('contextMenu.playFromHere')
    })

    it('plays from a queue entry, moves and removes it, and queues the song again', async () => {
        const services = fakeServices()

        await runMenuAction(entry(3), 'play', services)
        await runMenuAction(entry(3), 'move-next', services)
        await runMenuAction(entry(3), 'move-up', services)
        await runMenuAction(entry(0), 'move-down', services)
        await runMenuAction(entry(3), 'remove-from-queue', services)
        await runMenuAction(entry(3), 'play-next', services)

        expect(services.queue.play).toHaveBeenCalledWith('q3')
        expect(services.queue.playNext).toHaveBeenCalledWith('q3')
        expect(services.queue.move).toHaveBeenNthCalledWith(1, 'q3', -1)
        expect(services.queue.move).toHaveBeenNthCalledWith(2, 'q0', 1)
        expect(services.queue.remove).toHaveBeenCalledWith('q3')
        expect(services.playNext).toHaveBeenCalledWith([song])
    })

    it('removes a song autoplay or a radio keeps waiting', async () => {
        const services = fakeServices()
        const remove = vi.fn()
        const target: SongTarget = {
            type: 'song',
            place: 'autoplay',
            tracks: [song],
            playFrom: vi.fn(),
            autoplayEntry: { radio: true, remove },
        }
        const entries = resolveMenu(target, services)

        expect(summary(entries).slice(-2)).toEqual(['|', 'remove-from-autoplay'])
        expect(entries.at(-1)?.labelKey).toBe('contextMenu.removeFromRadio')
        await runMenuAction(target, 'remove-from-autoplay', services)
        expect(remove).toHaveBeenCalledOnce()
    })

    it('takes a song out of an own album for admins', async () => {
        const remove = vi.fn()
        const target = (busy: boolean): SongTarget => ({
            type: 'song',
            place: 'own-album',
            tracks: [song],
            ownAlbumEntry: { busy, remove },
        })

        expect(summary(resolveMenu(target(false), fakeServices()))).not.toContain(
            'remove-from-own-album',
        )
        expect(summary(resolveMenu(target(false), adminServices())).slice(-2)).toEqual([
            '|',
            'remove-from-own-album',
        ])
        expect(summary(resolveMenu(target(true), adminServices())).at(-1)).toBe(
            '-remove-from-own-album',
        )
        await runMenuAction(target(false), 'remove-from-own-album', adminServices())
        expect(remove).toHaveBeenCalledOnce()
    })

    it('edits the songs selected in the review inbox together for admins', async () => {
        const editTogether = vi.fn()
        const target: SongTarget = {
            type: 'song',
            place: 'review',
            tracks: [song, { ...song, id: 'other' }],
            reviewEntry: { editTogether },
        }
        const entries = resolveMenu(target, adminServices())

        expect(summary(resolveMenu(target, fakeServices()))).not.toContain('edit-together')
        expect(summary(entries).slice(-2)).toEqual(['|', 'edit-together'])
        expect(entries.at(-1)?.labelKey).toBe('contextMenu.editTogether')
        expect(
            summary(resolveMenu({ ...target, reviewEntry: undefined }, adminServices())),
        ).not.toContain('edit-together')
        await runMenuAction(target, 'edit-together', adminServices())
        expect(editTogether).toHaveBeenCalledOnce()
    })
})

function stage(overrides: Partial<NowPlayingContext> = {}): NowPlayingContext {
    return {
        views: [
            { mode: 'Cover', available: true },
            { mode: 'Video', available: false },
            { mode: 'Visualization', available: true },
            { mode: 'Lyrics', available: false },
        ],
        selected: 'Visualization',
        selectView: vi.fn(),
        fullscreen: { available: true, active: false, toggle: vi.fn() },
        ...overrides,
    }
}

describe('menu of the song on Now Playing', () => {
    function current(nowPlaying: NowPlayingContext, track: Track = song): SongTarget {
        return { type: 'song', place: 'now-playing', tracks: [track], nowPlaying }
    }

    it('chooses the view and greys out views the song lacks', async () => {
        const target = current(stage())
        const services = fakeServices()

        expect(summary(resolveMenu(target, services))).toEqual([
            ...baseOfSong,
            '|',
            'view-cover',
            '-view-video',
            'view-visualization*',
            '-view-lyrics',
            '|',
            'fullscreen',
        ])
        await runMenuAction(target, 'view-cover', services)
        expect(target.nowPlaying?.selectView).toHaveBeenCalledWith('Cover')
        expect(await runMenuAction(target, 'view-video', services)).toBe(false)
    })

    it('enters and leaves the full screen of the view shown', async () => {
        const services = fakeServices()
        const toggle = vi.fn()
        const active = current(stage({ fullscreen: { available: true, active: true, toggle } }))

        expect(resolveMenu(active, services).at(-1)).toMatchObject({
            id: 'fullscreen',
            labelKey: 'contextMenu.exitFullscreen',
            icon: 'exit-fullscreen',
        })
        await runMenuAction(active, 'fullscreen', services)
        expect(toggle).toHaveBeenCalledOnce()

        const cover = current(stage({ fullscreen: { available: false, active: false, toggle } }))
        expect(summary(resolveMenu(cover, services)).at(-1)).toBe('-fullscreen')
    })

    it('leads admins to the start and end of the song in its video', async () => {
        const services = adminServices()

        expect(summary(resolveMenu(current(stage()), services)).slice(-3)).toEqual([
            '|',
            'fullscreen',
            'edit-song-segments',
        ])
        expect(summary(resolveMenu(current(stage(), plain), services)).at(-1)).toBe(
            '-edit-song-segments',
        )
        await runMenuAction(current(stage()), 'edit-song-segments', services)
        expect(services.navigate).toHaveBeenCalledWith({
            name: 'library-track',
            params: { id: 'song' },
            query: { edit: 'metadata', section: 'song-segments' },
        })
    })
})

describe('search on services', () => {
    const serverLinks: SearchLink[] = [
        { service: 'Bandcamp', name: null, url: 'https://bandcamp.com/search?q=Alpha%20Song' },
        { service: 'Custom', name: 'Record Shop', url: 'https://shop.example/?q=Alpha%20Song' },
        { service: 'MusicBrainz', name: null, url: 'https://musicbrainz.org/search?q=x' },
    ]
    const links: SearchLinksState = { status: 'ready', links: serverLinks }

    function searchEntry(target: MenuTarget, services: MenuServices) {
        return resolveMenu(target, services).find((entry) => entry.id === 'search-on')
    }

    it('lists the links of the server in its order, each opening its address', () => {
        const searchLinks = vi.fn(() => links)
        const entry = searchEntry({ type: 'song', tracks: [song] }, fakeServices({ searchLinks }))

        expect(searchLinks).toHaveBeenCalledWith({ kind: 'track', id: 'song' })
        expect(entry).toMatchObject({ labelKey: 'contextMenu.searchOn', icon: 'search-on' })
        expect(entry?.disabled).toBeUndefined()
        expect(entry?.children).toEqual([
            {
                id: 'search-bandcamp',
                labelKey: 'searchServices.names.bandcamp',
                icon: 'search-service',
                href: 'https://bandcamp.com/search?q=Alpha%20Song',
            },
            {
                id: 'search-custom-1',
                labelKey: 'searchServices.customName',
                labelParams: { name: 'Record Shop' },
                icon: 'search-service',
                href: 'https://shop.example/?q=Alpha%20Song',
            },
            {
                id: 'search-musicbrainz',
                labelKey: 'searchServices.names.musicBrainz',
                icon: 'search-service',
                href: 'https://musicbrainz.org/search?q=x',
            },
        ])
    })

    it('says so while the links load and after a failure', () => {
        const loading = searchEntry({ type: 'song', tracks: [song] }, fakeServices())
        const failed = searchEntry(
            { type: 'song', tracks: [song] },
            fakeServices({ searchLinks: () => ({ status: 'error' }) }),
        )

        expect(summary(loading?.children ?? [])).toEqual(['-search-loading'])
        expect(summary(failed?.children ?? [])).toEqual(['-search-failed'])
        expect(loading?.disabled).toBeUndefined()
    })

    it('is left out when the admin hides every service', () => {
        const services = fakeServices({ searchLinks: () => ({ status: 'ready', links: [] }) })

        expect(searchEntry({ type: 'song', tracks: [song] }, services)).toBeUndefined()
        expect(searchEntry({ type: 'album', album: fixture(album) }, services)).toBeUndefined()
    })

    it('is disabled for several songs and asks for no links', () => {
        const searchLinks = vi.fn(() => links)
        const entry = searchEntry(
            { type: 'song', tracks: [song, plain] },
            fakeServices({ searchLinks }),
        )

        expect(entry?.disabled).toBe(true)
        expect(searchLinks).not.toHaveBeenCalled()
    })

    it('searches albums and wanted songs', () => {
        const searchLinks = vi.fn(() => links)
        const services = fakeServices({ searchLinks })

        const albumEntry = searchEntry({ type: 'album', album: fixture(album) }, services)
        const wantedMenu = resolveMenu(
            { type: 'wanted-track', wantedTrack: fixture({ id: 'wanted-1', title: 'Wish' }) },
            services,
        )

        expect(searchLinks.mock.calls).toEqual([
            [{ kind: 'album', id: 'album-1' }],
            [{ kind: 'wanted-track', id: 'wanted-1' }],
        ])
        expect(albumEntry?.children).toHaveLength(3)
        expect(summary(wantedMenu)).toEqual(['search-on'])
        expect(wantedMenu[0]?.children?.map((child) => child.href)).toEqual(
            serverLinks.map((link) => link.url),
        )
    })

    it('runs nothing for a link, which the browser opens', async () => {
        const services = fakeServices({ searchLinks: () => links })

        expect(
            await runMenuAction({ type: 'song', tracks: [song] }, 'search-bandcamp', services),
        ).toBe(false)
        expect(services.navigate).not.toHaveBeenCalled()
    })
})
