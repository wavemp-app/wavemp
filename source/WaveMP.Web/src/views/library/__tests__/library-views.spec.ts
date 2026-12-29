import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Track } from '@/api/generated/schema'
import BaseDialog from '@/components/base/BaseDialog.vue'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import { useMediaSourcesStore } from '@/stores/mediaSources'
import { usePageTitleStore } from '@/stores/pageTitle'
import { usePlayerStore } from '@/stores/player'
import { useSessionStore } from '@/stores/session'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    listTracks: vi.fn(),
    listAlbums: vi.fn(),
    listArtists: vi.fn(),
    listGenres: vi.fn(),
    listYears: vi.fn(),
    getAlbum: vi.fn(),
    listAlbumTracks: vi.fn(),
    getArtist: vi.fn(),
    listArtistAlbums: vi.fn(),
    getTrack: vi.fn(),
    listTrackFiles: vi.fn(),
    getTrackMetadata: vi.fn(),
    updateTrackMetadata: vi.fn(),
    getTrackSongSegments: vi.fn(),
    setTrackSongSegment: vi.fn(),
    resetTrackSongSegment: vi.fn(),
    analyzeTrackSong: vi.fn(),
    searchLibrary: vi.fn(),
    fetchAlbumCover: vi.fn(),
    fetchTrackCover: vi.fn(),
}))

vi.mock('@/library/api', () => api)

const online = vi.hoisted(() => ({ searchTrackOnline: vi.fn() }))

vi.mock('@/library/onlineMetadata', async (importOriginal) => ({
    ...(await importOriginal<typeof import('@/library/onlineMetadata')>()),
    ...online,
}))

const artistPictureApi = vi.hoisted(() => ({
    fetchArtistPicture: vi.fn(),
    fetchUploadedArtistPicture: vi.fn(),
    fetchOnlineArtistPicture: vi.fn(),
    fetchCandidatePreview: vi.fn(),
}))

vi.mock('@/library/artistPictureApi', () => artistPictureApi)

const LibraryView = (await import('../LibraryView.vue')).default
const ArtistView = (await import('../ArtistView.vue')).default
const AlbumView = (await import('../AlbumView.vue')).default
const SearchView = (await import('../SearchView.vue')).default
const TrackView = (await import('../TrackView.vue')).default
const MoodView = (await import('../MoodView.vue')).default

const alpha = { id: 'alpha', name: 'Alpha Band' }
const album = {
    id: 'first',
    title: 'First Album',
    artist: alpha,
    artists: [],
    isCompilation: false,
}

function track(id: string, values: Partial<Track> = {}): Track {
    return fixture({
        id,
        title: id,
        artist: alpha,
        album,
        hasAudio: true,
        hasVideo: false,
        ...values,
    })
}

async function mountView(component: unknown, path: string, props: Record<string, unknown> = {}) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push(path)
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    const wrapper = mount(component as any, {
        props,
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, router }
}

describe('LibraryView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('shows the songs under the groups of the server with the sort order of the route', async () => {
        const group = { key: 'O', kind: 'Letter' as const, letter: 'O', hasCover: false }
        api.listTracks.mockResolvedValue({
            items: [
                track('Opening', { trackNumber: 1, group }),
                track('\ud83c\udfb5 Overture', { trackNumber: 2, group }),
            ],
            total: 2,
        })

        const { wrapper } = await mountView(
            LibraryView,
            '/library/songs?sort=Title&direction=Desc',
            { section: 'songs' },
        )

        expect(api.listTracks).toHaveBeenCalledWith(
            expect.objectContaining({ offset: 0, limit: 100, sort: 'Title', direction: 'Desc' }),
        )
        expect(
            wrapper.findAll('[data-part="list-group-title"]').map((title) => title.text()),
        ).toEqual(['O'])
        expect(wrapper.get('[data-part="list-group"]').attributes('data-kind')).toBe('letter')
        expect(wrapper.get('[data-part="list"]').attributes('data-state')).toContain(
            'no-group-info',
        )
        expect(wrapper.find('[data-part="list-group-info"]').exists()).toBe(false)
        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(2)
        expect(wrapper.find('[data-part="placeholder-notice"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('shows the recently added songs newest first', async () => {
        api.listTracks.mockResolvedValue({ items: [track('New')], total: 1 })

        const { wrapper } = await mountView(LibraryView, '/library/recently-added', {
            section: 'recently-added',
        })

        expect(api.listTracks).toHaveBeenCalledWith(
            expect.objectContaining({ sort: 'FirstSeenAt', direction: 'Desc' }),
        )
        wrapper.unmount()
    })

    it('shows albums, artists, genres and years as tiles', async () => {
        api.listAlbums.mockResolvedValue({
            items: [{ id: 'first', title: 'First Album', artist: alpha, hasCover: false }],
            total: 1,
        })
        api.listGenres.mockResolvedValue({ items: [{ name: 'Rock', trackCount: 2 }], total: 1 })

        const albums = await mountView(LibraryView, '/library/albums', { section: 'albums' })
        const genres = await mountView(LibraryView, '/library/genres', { section: 'genres' })

        const albumTile = albums.wrapper.get('[data-part="tile"]')
        expect(albumTile.attributes('href')).toBe('/library/albums/first')
        expect(albumTile.get('[data-part="tile-subtitle"]').text()).toBe('Alpha Band')
        const genreTile = genres.wrapper.get('[data-part="tile"]')
        expect(genreTile.attributes('href')).toBe('/library/genres/Rock')
        expect(genreTile.get('[data-part="tile-subtitle"]').text()).toBe('Songs: 2')
        albums.wrapper.unmount()
        genres.wrapper.unmount()
    })

    it('opens albums and artists of the "my music" in the "my music"', async () => {
        api.listAlbums.mockResolvedValue({
            items: [{ id: 'first', title: 'First Album', artist: alpha, hasCover: false }],
            total: 1,
        })
        api.listArtists.mockResolvedValue({
            items: [{ ...alpha, trackCount: 1, picture: { kind: 'None' } }],
            total: 1,
        })

        const albums = await mountView(LibraryView, '/library/albums?myMusic=true', {
            section: 'albums',
        })
        const artists = await mountView(LibraryView, '/library/artists?myMusic=true', {
            section: 'artists',
        })
        const all = await mountView(LibraryView, '/library/albums', { section: 'albums' })

        expect(albums.wrapper.get('[data-part="tile"]').attributes('href')).toBe(
            '/library/albums/first?myMusic=true',
        )
        const artistTile = artists.wrapper.get('[data-part="tile"]')
        expect(artistTile.attributes('href')).toBe('/library/artists/alpha?myMusic=true')
        expect(artistTile.get('[data-part="tile-subtitle"]').text()).toBe('Songs: 1')
        expect(all.wrapper.get('[data-part="tile"]').attributes('href')).toBe(
            '/library/albums/first',
        )
        albums.wrapper.unmount()
        artists.wrapper.unmount()
        all.wrapper.unmount()
    })

    it('tells admins how to fill an empty library', async () => {
        api.listTracks.mockResolvedValue({ items: [], total: 0 })
        const session = useSessionStore()
        session.$patch({
            token: 'token',
            expiresAt: new Date(Date.now() + 60_000).toISOString(),
            profile: {
                id: 'admin',
                name: 'Admin',
                initials: 'A',
                color: '#1f6fd6',
                role: 'Admin',
                isBuiltIn: true,
            },
        })

        const { wrapper } = await mountView(LibraryView, '/library/songs', { section: 'songs' })

        expect(wrapper.get('[data-part="empty-state-title"]').text()).toBe('Your library is empty')
        expect(wrapper.get('[data-part="empty-state"] [data-part="link"]').attributes('href')).toBe(
            '/admin/library',
        )
        wrapper.unmount()
    })

    it('shows the search text of a filtered list and offers all entries', async () => {
        api.listArtists.mockResolvedValue({ items: [], total: 0 })

        const { wrapper } = await mountView(LibraryView, '/library/artists?q=gust', {
            section: 'artists',
        })

        expect(api.listArtists).toHaveBeenCalledWith(expect.objectContaining({ q: 'gust' }))
        expect(wrapper.get('[data-part="alert"]').text()).toContain('“gust”')
        expect(wrapper.get('[data-part="view"] > [data-part="link"]').attributes('href')).toBe(
            '/library/artists',
        )
        expect(wrapper.get('[data-part="empty-state-text"]').text()).toBe(
            'Nothing in this list matches “gust”.',
        )
        wrapper.unmount()
    })

    describe('filter by media folder', () => {
        // A loaded store: the filter loads the folders only once.
        function twoSources(): void {
            useMediaSourcesStore().$patch({
                sources: [
                    { id: 'media', name: 'Media' },
                    { id: 'videos', name: 'Videos' },
                ],
                status: 'ready',
            })
        }

        it('is hidden while the library has one media folder', async () => {
            useMediaSourcesStore().$patch({
                sources: [{ id: 'media', name: 'Media' }],
                status: 'ready',
            })
            api.listTracks.mockResolvedValue({ items: [], total: 0 })

            const { wrapper } = await mountView(LibraryView, '/library/songs', { section: 'songs' })

            expect(wrapper.find('[data-part="source-filter"]').exists()).toBe(false)
            wrapper.unmount()
        })

        it('filters songs and albums by the media folder of the route', async () => {
            twoSources()
            api.listTracks.mockResolvedValue({ items: [track('Opening')], total: 1 })
            api.listAlbums.mockResolvedValue({ items: [], total: 0 })

            const songs = await mountView(LibraryView, '/library/songs?source=videos', {
                section: 'songs',
            })
            const albums = await mountView(LibraryView, '/library/albums?source=videos', {
                section: 'albums',
            })

            expect(api.listTracks).toHaveBeenCalledWith(
                expect.objectContaining({ sourceId: 'videos' }),
            )
            expect(api.listAlbums).toHaveBeenCalledWith(
                expect.objectContaining({ sourceId: 'videos' }),
            )
            const select = songs.wrapper.get('[data-part="source-filter"] select')
            expect((select.element as HTMLSelectElement).value).toBe('videos')
            expect(albums.wrapper.get('[data-part="empty-state-text"]').text()).toBe(
                'There is nothing in the library for this filter.',
            )
            songs.wrapper.unmount()
            albums.wrapper.unmount()
        })

        it('puts the chosen media folder into the query and removes it for all folders', async () => {
            twoSources()
            api.listArtists.mockResolvedValue({ items: [], total: 0 })

            const { wrapper, router } = await mountView(LibraryView, '/library/artists?q=a', {
                section: 'artists',
            })
            const select = wrapper.get('[data-part="source-filter"] select')

            await select.setValue('media')
            await flushPromises()
            expect(router.currentRoute.value.query).toEqual({ q: 'a', source: 'media' })
            expect(api.listArtists).toHaveBeenLastCalledWith(
                expect.objectContaining({ sourceId: 'media' }),
            )

            await select.setValue('')
            await flushPromises()
            expect(router.currentRoute.value.query).toEqual({ q: 'a' })
            wrapper.unmount()
        })

        it('filters genres and years by the media folder of the route', async () => {
            twoSources()
            api.listGenres.mockResolvedValue({ items: [], total: 0 })
            api.listYears.mockResolvedValue({ items: [], total: 0 })

            const genres = await mountView(LibraryView, '/library/genres?source=videos', {
                section: 'genres',
            })
            const years = await mountView(LibraryView, '/library/years?source=videos', {
                section: 'years',
            })

            expect(api.listGenres).toHaveBeenCalledWith(
                expect.objectContaining({ sourceId: 'videos' }),
            )
            expect(api.listYears).toHaveBeenCalledWith(
                expect.objectContaining({ sourceId: 'videos' }),
            )
            for (const { wrapper } of [genres, years]) {
                const select = wrapper.get('[data-part="source-filter"] select')
                expect((select.element as HTMLSelectElement).value).toBe('videos')
                expect(wrapper.get('[data-part="empty-state-text"]').text()).toBe(
                    'There is nothing in the library for this filter.',
                )
                wrapper.unmount()
            }
        })

        it('is not offered for the favorites', async () => {
            twoSources()

            const { wrapper } = await mountView(LibraryView, '/library/favorites?source=videos', {
                section: 'favorites',
            })

            expect(wrapper.find('[data-part="source-filter"]').exists()).toBe(false)
            wrapper.unmount()
        })
    })

    it('ignores a search text in the years, which cannot be filtered', async () => {
        api.listYears.mockResolvedValue({
            items: [{ year: 1999, trackCount: 3, albumCount: 1 }],
            total: 1,
        })

        const { wrapper } = await mountView(LibraryView, '/library/years?q=gust', {
            section: 'years',
        })

        expect(api.listYears).toHaveBeenCalledWith(expect.not.objectContaining({ q: 'gust' }))
        expect(wrapper.find('[data-part="alert"]').exists()).toBe(false)
        expect(wrapper.find('[data-part="view"] > [data-part="link"]').exists()).toBe(false)
        expect(wrapper.findAll('[data-part="tile"]')).toHaveLength(1)
        wrapper.unmount()
    })

    it('offers to try again after an error', async () => {
        api.listTracks.mockRejectedValueOnce(new Error('offline'))
        api.listTracks.mockResolvedValueOnce({ items: [track('Back')], total: 1 })

        const { wrapper } = await mountView(LibraryView, '/library/songs', { section: 'songs' })
        expect(wrapper.get('[data-part="empty-state-title"]').text()).toBe(
            'The library could not be loaded.',
        )

        await wrapper.get('[data-part="empty-state"] [data-part="button"]').trigger('click')
        await flushPromises()

        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(1)
        wrapper.unmount()
    })
})

describe('MoodView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('shows the songs of the mood grouped by album with the sort order of the route', async () => {
        api.listTracks.mockResolvedValue({
            items: [track('One', { mood: 'Feel-Good' }), track('Two', { mood: 'Feel-Good' })],
            total: 2,
        })

        const { wrapper } = await mountView(MoodView, '/library/moods/Feel-Good?sort=Title', {
            mood: 'Feel-Good',
        })

        expect(wrapper.get('[data-part="view"]').attributes('data-view')).toBe('library-mood')
        expect(wrapper.get('[data-part="detail-title"]').text()).toBe('Feel-Good')
        expect(wrapper.find('[data-part="detail-header"] [data-icon="mood"]').exists()).toBe(true)
        expect(api.listTracks).toHaveBeenCalledWith(
            expect.objectContaining({ mood: 'Feel-Good', sort: 'Title' }),
        )
        expect(wrapper.findAll('[data-part="list-row"]')).toHaveLength(2)
        expect(usePageTitleStore().title).toBe('Feel-Good')
        wrapper.unmount()
    })
})

describe('AlbumView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('shows the album with its details and its tracks by disc', async () => {
        api.getAlbum.mockResolvedValue({
            id: 'first',
            title: 'First Album',
            artist: alpha,
            year: 2001,
            genre: 'Rock',
            trackCount: 2,
            durationMilliseconds: 125_000,
            hasCover: false,
        })
        api.listAlbumTracks.mockResolvedValue({
            items: [track('One', { discNumber: 1 }), track('Two', { discNumber: 2 })],
            total: 2,
        })

        const { wrapper } = await mountView(AlbumView, '/library/albums/first', { id: 'first' })

        expect(wrapper.get('[data-part="view"]').attributes('data-view')).toBe('library-album')
        expect(wrapper.get('[data-part="detail-title"]').text()).toBe('First Album')
        expect(wrapper.get('[data-field="artist"] [data-part="link"]').attributes('href')).toBe(
            '/library/artists/alpha',
        )
        expect(wrapper.get('[data-field="duration"] [data-part="meta-value"]').text()).toBe('2:05')
        expect(
            wrapper.findAll('[data-part="list-group-title"]').map((title) => title.text()),
        ).toEqual(['Disc 1', 'Disc 2'])
        expect(wrapper.find('[data-part="list-group-info"]').exists()).toBe(false)
        expect(usePageTitleStore().title).toBe('First Album')

        wrapper.unmount()
        expect(usePageTitleStore().title).toBeNull()
    })

    it('offers the jump between the discs of an album with several discs', async () => {
        api.getAlbum.mockResolvedValue({ id: 'first', title: 'First Album', artist: alpha })
        api.listAlbumTracks.mockResolvedValue({
            items: [
                track('One', { discNumber: 1 }),
                track('Two', { discNumber: 1 }),
                track('Three', { discNumber: 2 }),
            ],
            total: 3,
        })

        const { wrapper } = await mountView(AlbumView, '/library/albums/first', { id: 'first' })
        const buttons = wrapper.findAll(
            '[data-part="list-group-title"] [data-part="btn-group-jump"]',
        )
        expect(buttons.map((button) => button.text())).toEqual(['Disc 1', 'Disc 2'])

        await buttons[1]!.trigger('click')
        await flushPromises()
        const tiles = wrapper.findAll('[data-part="group-overview"] [data-part="group-tile"]')
        expect(tiles.map((tile) => tile.attributes('data-kind'))).toEqual(['disc', 'disc'])
        expect(tiles.map((tile) => tile.get('[data-part="group-tile-count"]').text())).toEqual([
            'Songs: 2',
            'Songs: 1',
        ])
        expect(tiles[1]!.attributes('aria-current')).toBe('true')
        wrapper.unmount()
    })

    it('keeps the heading of an album with one disc plain', async () => {
        api.getAlbum.mockResolvedValue({ id: 'first', title: 'First Album', artist: alpha })
        api.listAlbumTracks.mockResolvedValue({ items: [track('One'), track('Two')], total: 2 })

        const { wrapper } = await mountView(AlbumView, '/library/albums/first', { id: 'first' })
        expect(wrapper.find('[data-part="btn-group-jump"]').exists()).toBe(false)
        expect(wrapper.find('[data-part="group-overview"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('leads from an album opened directly back to the albums', async () => {
        api.getAlbum.mockResolvedValue({ id: 'first', title: 'First Album', artist: alpha })
        api.listAlbumTracks.mockResolvedValue({ items: [track('One')], total: 1 })
        window.history.replaceState(null, '')

        const { wrapper, router } = await mountView(AlbumView, '/library/albums/first', {
            id: 'first',
        })
        await wrapper.get('[data-part="view"] > [data-part="btn-detail-back"]').trigger('click')
        await flushPromises()

        expect(router.currentRoute.value.fullPath).toBe('/library/albums')
        wrapper.unmount()
    })

    it('plays the album in order or shuffled', async () => {
        api.getAlbum.mockResolvedValue({ id: 'first', title: 'First Album', artist: alpha })
        api.listAlbumTracks.mockResolvedValue({
            items: [track('One'), track('Clip', { hasAudio: false }), track('Two')],
            total: 3,
        })
        const player = usePlayerStore()
        const playTracks = vi.spyOn(player, 'playTracks').mockImplementation(() => undefined)

        const { wrapper } = await mountView(AlbumView, '/library/albums/first', { id: 'first' })
        await wrapper.get('[data-part="detail-actions"] [data-item="play"]').trigger('click')
        await wrapper.get('[data-part="detail-actions"] [data-item="shuffle"]').trigger('click')

        const ids = (call: unknown[]) => (call[0] as Track[]).map((item) => item.id)
        expect(ids(playTracks.mock.calls[0]!)).toEqual(['One', 'Two'])
        expect(playTracks.mock.calls[0]!.slice(1)).toEqual([
            0,
            { shuffle: false, source: { kind: 'album', id: 'first' } },
        ])
        expect(playTracks.mock.calls[1]!.slice(1)).toEqual([
            -1,
            { shuffle: true, source: { kind: 'album', id: 'first' } },
        ])
        wrapper.unmount()
    })

    it('shows only the songs of the "my music" when opened from the "my music"', async () => {
        api.getAlbum.mockResolvedValue({
            id: 'first',
            title: 'First Album',
            artist: alpha,
            trackCount: 1,
            durationMilliseconds: 60_000,
        })
        api.listAlbumTracks.mockResolvedValue({ items: [track('One')], total: 1 })

        const { wrapper } = await mountView(AlbumView, '/library/albums/first?myMusic=true', {
            id: 'first',
        })

        expect(api.getAlbum).toHaveBeenCalledWith('first', { myMusic: true })
        expect(api.listAlbumTracks).toHaveBeenCalledWith('first', {
            offset: 0,
            limit: expect.any(Number),
            myMusic: true,
        })
        expect(wrapper.get('[data-field="tracks"] [data-part="meta-value"]').text()).toBe('1')
        const note = wrapper.get('[data-part="scope-note"]')
        expect(note.attributes('data-scope')).toBe('my-music')
        expect(note.get('[data-part="alert"]').text()).toBe(
            'Only your songs of this album from My music.',
        )
        expect(note.get('[data-item="show-all"]').attributes('href')).toBe('/library/albums/first')
        expect(note.get('[data-item="show-all"]').text()).toBe('Show the whole album')
        wrapper.unmount()
    })

    it('shows the whole album without the "my music"', async () => {
        api.getAlbum.mockResolvedValue({ id: 'first', title: 'First Album', artist: alpha })
        api.listAlbumTracks.mockResolvedValue({ items: [track('One')], total: 1 })

        const { wrapper } = await mountView(AlbumView, '/library/albums/first', { id: 'first' })

        expect(api.getAlbum).toHaveBeenCalledWith('first', {})
        expect(api.listAlbumTracks.mock.calls[0]![1]).not.toHaveProperty('myMusic')
        expect(wrapper.find('[data-part="scope-note"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('tells when the album no longer exists', async () => {
        api.getAlbum.mockRejectedValue({ status: 404, code: 'album.not_found' })
        api.listAlbumTracks.mockRejectedValue({ status: 404 })

        const { wrapper } = await mountView(AlbumView, '/library/albums/gone', { id: 'gone' })

        expect(wrapper.get('[data-part="empty-state-text"]').text()).toBe(
            'This album no longer exists.',
        )
        wrapper.unmount()
    })
})

describe('ArtistView', () => {
    const onlineArtist = {
        id: 'alpha',
        name: 'Alpha Band',
        albumCount: 0,
        trackCount: 0,
        picture: {
            kind: 'Online' as const,
            version: 'o-1',
            hasOnlinePicture: true,
            onlineCredit: {
                provider: 'Wikimedia' as const,
                author: 'Jane Doe',
                license: 'CC BY-SA 4.0',
                licenseUrl: 'https://creativecommons.org/licenses/by-sa/4.0/',
                sourceUrl: 'https://commons.wikimedia.org/wiki/File:Alpha.jpg',
            },
        },
    }

    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        for (const mock of Object.values(artistPictureApi)) {
            mock.mockReset()
        }
        api.listTracks.mockResolvedValue({ items: [], total: 0 })
        api.listArtistAlbums.mockResolvedValue({ items: [], total: 0 })
        artistPictureApi.fetchArtistPicture.mockResolvedValue(undefined)
    })

    it('shows only the albums and songs of the "my music" when opened from the "my music"', async () => {
        api.getArtist.mockResolvedValue({ ...onlineArtist, albumCount: 1, trackCount: 1 })
        api.listArtistAlbums.mockResolvedValue({
            items: [{ id: 'first', title: 'First Album', artist: alpha, hasCover: false }],
            total: 1,
        })
        api.listTracks.mockResolvedValue({ items: [track('One')], total: 1 })

        const { wrapper } = await mountView(ArtistView, '/library/artists/alpha?myMusic=true', {
            id: 'alpha',
        })

        expect(api.getArtist).toHaveBeenCalledWith('alpha', { myMusic: true })
        expect(api.listArtistAlbums.mock.calls[0]![1]).toMatchObject({ myMusic: true })
        expect(api.listTracks.mock.calls[0]![0]).toMatchObject({ artistId: 'alpha', myMusic: true })
        const note = wrapper.get('[data-part="scope-note"]')
        expect(note.get('[data-part="alert"]').text()).toBe(
            'Only your songs of this artist from My music.',
        )
        expect(note.get('[data-item="show-all"]').attributes('href')).toBe('/library/artists/alpha')
        expect(wrapper.get('[data-item="albums"] [data-part="tile"]').attributes('href')).toBe(
            '/library/albums/first?myMusic=true',
        )
        wrapper.unmount()
    })

    it('shows the picture of the artist with the credit of an online picture', async () => {
        api.getArtist.mockResolvedValue(onlineArtist)

        const { wrapper } = await mountView(ArtistView, '/library/artists/alpha', { id: 'alpha' })

        const header = wrapper.get('[data-part="detail-header"]')
        expect(header.get('[data-part="cover"]').attributes('data-kind')).toBe('artist')
        expect(artistPictureApi.fetchArtistPicture).toHaveBeenCalledWith('alpha', 300)
        expect(header.get('[data-part="detail-info"] > [data-part="artist-credit"]').text()).toBe(
            'Photo: Jane Doe, CC BY-SA 4.0, Wikimedia Commons',
        )
        expect(wrapper.find('[data-item="artist-picture"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('shows the placeholder of artists without a picture and no credit', async () => {
        api.getArtist.mockResolvedValue({ ...onlineArtist, picture: { kind: 'None' as const } })

        const { wrapper } = await mountView(ArtistView, '/library/artists/alpha', { id: 'alpha' })

        const cover = wrapper.get('[data-part="detail-header"] > [data-part="cover"]')
        expect(cover.attributes('data-kind')).toBe('artist')
        expect(cover.find('[data-part="cover-image"]').exists()).toBe(false)
        expect(wrapper.find('[data-part="artist-credit"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('lets admins change the picture and shows the new one', async () => {
        api.getArtist.mockResolvedValue({ ...onlineArtist, picture: { kind: 'None' as const } })
        useSessionStore().$patch({
            token: 'token',
            expiresAt: new Date(Date.now() + 60_000).toISOString(),
            profile: {
                id: 'admin',
                name: 'Admin',
                initials: 'A',
                color: '#1f6fd6',
                role: 'Admin',
                isBuiltIn: true,
            },
        })

        const { wrapper } = await mountView(ArtistView, '/library/artists/alpha', { id: 'alpha' })
        const change = wrapper.get(
            '[data-part="detail-actions"] button[data-item="artist-picture"]',
        )
        expect(change.text()).toBe('Change picture')
        await change.trigger('click')
        await flushPromises()
        expect(wrapper.find('[data-part="artist-picture-editor"]').exists()).toBe(true)

        wrapper
            .findComponent({ name: 'ArtistPictureDialog' })
            .vm.$emit('changed', { ...onlineArtist, picture: { kind: 'Uploaded', version: 'u-9' } })
        await flushPromises()
        expect(artistPictureApi.fetchArtistPicture).toHaveBeenCalledWith('alpha', 300)
        expect(api.getArtist).toHaveBeenCalledTimes(1)

        api.getArtist.mockResolvedValue(onlineArtist)
        wrapper.findComponent({ name: 'ArtistPictureDialog' }).vm.$emit('changed', undefined)
        await flushPromises()
        expect(api.getArtist).toHaveBeenCalledTimes(2)
        expect(wrapper.find('[data-part="artist-credit"]').exists()).toBe(true)
        wrapper.unmount()
    })
})

describe('SearchView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('asks for a text without search text', async () => {
        const { wrapper } = await mountView(SearchView, '/library/search')

        expect(wrapper.get('[data-part="empty-state-title"]').text()).toBe('Search your library')
        expect(api.searchLibrary).not.toHaveBeenCalled()
        wrapper.unmount()
    })

    it('shows the artists, albums and songs found with links to the filtered lists', async () => {
        api.searchLibrary.mockResolvedValue({
            artists: { items: [{ id: 'alpha', name: 'Alpha Band', trackCount: 2 }], total: 1 },
            albums: { items: [], total: 0 },
            tracks: { items: [track('Ballad')], total: 1 },
        })

        const { wrapper } = await mountView(SearchView, '/library/search?q=alpa')

        expect(api.searchLibrary).toHaveBeenCalledWith('alpa', 10)
        const sections = wrapper.findAll('[data-part="section"]')
        expect(sections.map((section) => section.attributes('data-item'))).toEqual([
            'artists',
            'tracks',
        ])
        expect(sections[0]!.get('[data-part="tile-title"]').text()).toBe('Alpha Band')
        expect(sections[0]!.get('section > [data-part="link"]').attributes('href')).toBe(
            '/library/artists?q=alpa',
        )
        expect(sections[1]!.get('[data-part="list-row"]').text()).toContain('Ballad')
        wrapper.unmount()
    })

    it('tells when nothing matches', async () => {
        api.searchLibrary.mockResolvedValue({
            artists: { items: [], total: 0 },
            albums: { items: [], total: 0 },
            tracks: { items: [], total: 0 },
        })

        const { wrapper } = await mountView(SearchView, '/library/search?q=xyz')

        expect(wrapper.get('[data-part="empty-state-text"]').text()).toBe('Nothing matches “xyz”.')
        wrapper.unmount()
    })
})

describe('TrackView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.getTrack.mockResolvedValue(
            track('Closing', {
                trackNumber: 2,
                year: 2001,
                hasVideo: true,
                durationMilliseconds: 61_000,
            }),
        )
        api.listTrackFiles.mockResolvedValue({
            items: [
                { id: 'f', kind: 'Audio', relativePath: 'Band/Album/02 - Closing.flac', size: 10 },
            ],
            total: 1,
        })
    })

    function signIn(role: 'Admin' | 'User') {
        useSessionStore().$patch({
            token: 'token',
            expiresAt: new Date(Date.now() + 60_000).toISOString(),
            profile: {
                id: 'p',
                name: 'Profile',
                initials: 'P',
                color: '#1f6fd6',
                role,
                isBuiltIn: false,
            },
        })
    }

    it('shows the details of the song and its files to admins', async () => {
        signIn('Admin')

        const { wrapper } = await mountView(TrackView, '/library/tracks/Closing', { id: 'Closing' })

        expect(wrapper.get('[data-part="detail-title"]').text()).toBe('Closing')
        expect(wrapper.get('[data-field="media"] [data-part="meta-value"]').text()).toBe(
            'Audio and video',
        )
        expect(wrapper.get('[data-field="album"] [data-part="link"]').attributes('href')).toBe(
            '/library/albums/first',
        )
        expect(api.listTrackFiles).toHaveBeenCalledWith('Closing', { offset: 0, limit: 100 })
        expect(wrapper.get('[data-part="section"][data-item="files"]').text()).toContain(
            '02 - Closing.flac',
        )
        wrapper.unmount()
    })

    it('links the mood of the song to the page of its mood', async () => {
        signIn('User')
        api.getTrack.mockResolvedValue(track('Closing', { genre: 'Rock', mood: 'Feel-Good' }))

        const { wrapper } = await mountView(TrackView, '/library/tracks/Closing', { id: 'Closing' })

        const mood = wrapper.get('[data-part="meta-item"][data-field="mood"]')
        expect(mood.get('[data-part="label"]').text()).toBe('Mood')
        expect(mood.get('[data-part="link"]').attributes('href')).toBe('/library/moods/Feel-Good')
        wrapper.unmount()
    })

    it('shows no mood for a song without one', async () => {
        signIn('User')

        const { wrapper } = await mountView(TrackView, '/library/tracks/Closing', { id: 'Closing' })

        expect(wrapper.find('[data-field="mood"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('hides the files from other profiles', async () => {
        signIn('User')

        const { wrapper } = await mountView(TrackView, '/library/tracks/Closing', { id: 'Closing' })

        expect(wrapper.find('[data-item="files"]').exists()).toBe(false)
        expect(api.listTrackFiles).not.toHaveBeenCalled()
        wrapper.unmount()
    })

    describe('metadata editor', () => {
        const metadata = {
            trackId: 'Closing',
            status: 'Editable',
            audioFilePath: 'Band/Album/02 - Closing.flac',
            title: 'Closing',
            artist: 'Alpha Band',
        }

        beforeEach(() => {
            api.getTrackMetadata.mockResolvedValue(metadata)
            api.updateTrackMetadata.mockResolvedValue({ ...metadata, title: 'Renamed' })
        })

        it('is offered to admins only', async () => {
            signIn('User')
            const user = await mountView(TrackView, '/library/tracks/Closing', { id: 'Closing' })

            expect(user.wrapper.find('[data-item="edit-metadata"]').exists()).toBe(false)
            expect(
                user.wrapper.find('[data-part="detail-actions"] [data-item="play"]').exists(),
            ).toBe(true)
            expect(user.wrapper.find('[data-part="dialog"]').exists()).toBe(false)
            user.wrapper.unmount()

            signIn('Admin')
            const admin = await mountView(TrackView, '/library/tracks/Closing', { id: 'Closing' })

            const button = admin.wrapper.get(
                '[data-part="detail-actions"] [data-item="edit-metadata"]',
            )
            expect(button.text()).toBe('Edit metadata')
            expect(api.getTrackMetadata).not.toHaveBeenCalled()
            admin.wrapper.unmount()
        })

        it('opens with the button and loads the song again after saving', async () => {
            signIn('Admin')
            const { wrapper } = await mountView(TrackView, '/library/tracks/Closing', {
                id: 'Closing',
            })

            await wrapper.get('[data-item="edit-metadata"]').trigger('click')
            await flushPromises()
            expect(api.getTrackMetadata).toHaveBeenCalledWith('Closing')

            await wrapper.get('[data-part="field"][data-field="title"] input').setValue('Renamed')
            await wrapper.get('[data-part="dialog"] form').trigger('submit')
            await flushPromises()

            expect(api.updateTrackMetadata).toHaveBeenCalledWith('Closing', { title: 'Renamed' })
            expect(api.getTrack).toHaveBeenCalledTimes(2)
            expect(api.listTrackFiles).toHaveBeenCalledTimes(2)
            wrapper.unmount()
        })

        it('sets where the song starts and applies it to the player at once', async () => {
            const whole = { method: 'WholeFile', confident: true, pieces: [] }
            const corrected = {
                trackId: 'Closing',
                audio: {
                    durationMilliseconds: 200_000,
                    manualStartMilliseconds: 2_000,
                    detected: whole,
                    effective: { ...whole, manual: true, startMilliseconds: 2_000 },
                },
            }
            api.getTrackSongSegments.mockResolvedValue({
                trackId: 'Closing',
                audio: { durationMilliseconds: 200_000, detected: whole, effective: whole },
            })
            api.setTrackSongSegment.mockResolvedValue(corrected)
            api.updateTrackMetadata.mockResolvedValue(metadata)
            signIn('Admin')
            const apply = vi.spyOn(usePlayerStore(), 'applySongSegments')
            const { wrapper } = await mountView(TrackView, '/library/tracks/Closing', {
                id: 'Closing',
            })

            await wrapper.get('[data-item="edit-metadata"]').trigger('click')
            await flushPromises()
            expect(api.getTrackSongSegments).toHaveBeenCalledWith('Closing')
            await wrapper
                .get('[data-item="song-segments"] [data-field="song-start"] input')
                .setValue('2')
            await wrapper.get('[data-part="dialog"] form').trigger('submit')
            await flushPromises()

            expect(api.setTrackSongSegment).toHaveBeenCalledWith('Closing', 'audio', 2_000, null)
            expect(apply).toHaveBeenCalledWith('Closing', corrected)
            wrapper.unmount()
        })

        it('opens from the address and removes the request when it closes', async () => {
            signIn('Admin')
            const { wrapper, router } = await mountView(
                TrackView,
                '/library/tracks/Closing?edit=metadata',
                { id: 'Closing' },
            )

            expect(api.getTrackMetadata).toHaveBeenCalledWith('Closing')
            await wrapper.get('[data-part="dialog-footer"] button[type="button"]').trigger('click')
            await flushPromises()

            expect(router.currentRoute.value.query.edit).toBeUndefined()
            expect(router.currentRoute.value.path).toBe('/library/tracks/Closing')
            expect(api.getTrackMetadata).toHaveBeenCalledTimes(1)
            wrapper.unmount()
        })

        it('closes with its back button when it was opened on the page of the song', async () => {
            signIn('Admin')
            const { wrapper, router } = await mountView(TrackView, '/library/tracks/Closing', {
                id: 'Closing',
            })
            await wrapper.get('[data-item="edit-metadata"]').trigger('click')
            await flushPromises()
            expect(wrapper.findComponent(BaseDialog).props('open')).toBe(true)

            await wrapper
                .get('[data-part="dialog-header"] [data-part="btn-detail-back"]')
                .trigger('click')
            await flushPromises()

            expect(wrapper.findComponent(BaseDialog).props('open')).toBe(false)
            expect(router.currentRoute.value.fullPath).toBe('/library/tracks/Closing')
            wrapper.unmount()
        })

        it('returns with its back button to the list it was opened from', async () => {
            signIn('Admin')
            const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
            await router.push('/library/songs')
            await router.push('/library/tracks/Closing?edit=metadata')
            // The previous entry of the app, as Vue Router keeps it in the browser history.
            window.history.replaceState({ back: '/library/songs' }, '')
            const wrapper = mount(TrackView, {
                props: { id: 'Closing' },
                global: { plugins: [router, createWaveMpI18n('en')] },
                attachTo: document.body,
            })
            await flushPromises()

            await wrapper
                .get('[data-part="dialog-header"] [data-part="btn-detail-back"]')
                .trigger('click')

            await vi.waitFor(() =>
                expect(router.currentRoute.value.fullPath).toBe('/library/songs'),
            )
            window.history.replaceState(null, '')
            wrapper.unmount()
        })

        it('opens the online search from the address and removes the request when it closes', async () => {
            signIn('Admin')
            online.searchTrackOnline.mockResolvedValue({ current: {}, matches: [] })
            const { wrapper, router } = await mountView(
                TrackView,
                '/library/tracks/Closing?edit=online',
                { id: 'Closing' },
            )

            expect(online.searchTrackOnline).toHaveBeenCalledWith('Closing')
            expect(api.getTrackMetadata).not.toHaveBeenCalled()
            const dialog = wrapper
                .findAllComponents(BaseDialog)
                .find((each) => each.props('open') === true)
            expect(dialog?.attributes('data-item')).toBe('online-search')

            dialog?.vm.$emit('update:open', false)
            await flushPromises()

            expect(router.currentRoute.value.query.edit).toBeUndefined()
            expect(online.searchTrackOnline).toHaveBeenCalledTimes(1)
            wrapper.unmount()
        })

        it('ignores the request from the address for other profiles', async () => {
            signIn('User')
            const { wrapper } = await mountView(
                TrackView,
                '/library/tracks/Closing?edit=metadata',
                { id: 'Closing' },
            )

            expect(api.getTrackMetadata).not.toHaveBeenCalled()
            wrapper.unmount()
        })
    })
})
