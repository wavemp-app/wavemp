import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { PlaylistImportPreview, ServicePlaylist } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import type { ImportService } from '@/playlists/serviceImports'

const api = vi.hoisted(() => ({
    listServicePlaylists: vi.fn(),
    previewServicePlaylists: vi.fn(),
}))
const imports = vi.hoisted(() => ({ importPlaylists: vi.fn() }))
const streaming = vi.hoisted(() => ({ appleMusicUserToken: vi.fn() }))
const mediaServers = vi.hoisted(() => ({ importMediaServerStatistics: vi.fn() }))

vi.mock('@/playlists/serviceImportApi', () => api)
vi.mock('@/playlists/importApi', () => imports)
vi.mock('@/mediaServers/api', () => mediaServers)
vi.mock('@/stores/streaming', () => ({ useStreamingStore: () => streaming }))

const ServicePlaylistImportDialog = (await import('../ServicePlaylistImportDialog.vue')).default

function playlist(overrides: Partial<ServicePlaylist>): ServicePlaylist {
    return {
        id: 'p1',
        kind: 'Playlist',
        name: 'Road Trip',
        owner: 'ana',
        songCount: 2,
        imageUrl: null,
        canImport: true,
        importedPlaylistId: null,
        importedPlaylistName: null,
        ...overrides,
    }
}

const liked = playlist({
    id: 'liked-songs',
    kind: 'LikedSongs',
    name: '',
    owner: null,
    songCount: 3,
})
const roadTrip = playlist({
    id: 'p1',
    importedPlaylistId: 'w1',
    importedPlaylistName: 'Roadtrip 2026',
})
const foreign = playlist({ id: 'p2', name: 'Top Hits', owner: 'Spotify', canImport: false })
const later = playlist({ id: 'p3', name: 'Winter' })

const preview: PlaylistImportPreview = {
    format: 'Spotify',
    playlists: [
        {
            name: '',
            source: { service: 'Spotify', id: 'liked-songs' },
            sourceKind: 'LikedSongs',
            existingPlaylistId: null,
            songs: [
                {
                    title: 'Opening',
                    artists: ['Band'],
                    isrc: 'USAB12600001',
                    status: 'InLibrary',
                    possibleMatchCount: 0,
                },
            ],
            songCount: 1,
            inLibraryCount: 1,
            wantedCount: 0,
            possibleMatchCount: 0,
        },
        {
            name: 'Roadtrip 2026',
            source: { service: 'Spotify', id: 'p1' },
            sourceKind: 'Playlist',
            existingPlaylistId: 'w1',
            songs: [
                { title: 'Nowhere', artists: ['Band'], status: 'Missing', possibleMatchCount: 0 },
            ],
            songCount: 1,
            inLibraryCount: 0,
            wantedCount: 1,
            possibleMatchCount: 0,
        },
    ],
}

async function mountDialog(service: ImportService = 'spotify') {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/playlists')
    const wrapper = mount(ServicePlaylistImportDialog, {
        props: { open: false, service },
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountDialog>>

function stateOf(wrapper: Wrapper): string | undefined {
    return wrapper.get('[data-part="playlist-import"]').attributes('data-state')
}

function footerButton(wrapper: Wrapper, item: string) {
    return wrapper.get(`[data-part="dialog-footer"] [data-item="${item}"]`)
}

function rows(wrapper: Wrapper) {
    return wrapper.findAll('[data-part="service-playlist"]')
}

describe('ServicePlaylistImportDialog', () => {
    beforeEach(() => {
        for (const mock of [
            ...Object.values(api),
            ...Object.values(imports),
            ...Object.values(mediaServers),
        ]) {
            mock.mockReset()
        }
        streaming.appleMusicUserToken.mockReset()
    })

    it('imports the saved songs and updates a playlist imported before', async () => {
        api.listServicePlaylists
            .mockResolvedValueOnce({ items: [liked, roadTrip, foreign], nextOffset: 51 })
            .mockResolvedValueOnce({ items: [later], nextOffset: null })
        api.previewServicePlaylists.mockResolvedValue(preview)
        imports.importPlaylists.mockResolvedValue({
            playlists: [
                { playlist: { id: 'w2', name: 'Liked Songs' }, inLibraryCount: 1, wantedCount: 0 },
                {
                    playlist: { id: 'w1', name: 'Roadtrip 2026' },
                    inLibraryCount: 0,
                    wantedCount: 1,
                    updated: true,
                },
            ],
        })
        const wrapper = await mountDialog()

        expect(stateOf(wrapper)).toBe('choose')
        expect(api.listServicePlaylists).toHaveBeenCalledWith(
            'spotify',
            { offset: 0, limit: 50 },
            undefined,
        )
        expect(rows(wrapper).map((row) => row.attributes('data-state'))).toEqual([
            'available',
            'available',
            'unavailable',
        ])
        expect(rows(wrapper)[0]!.attributes('data-kind')).toBe('liked-songs')
        expect(rows(wrapper)[0]!.get('[data-part="label"]').text()).toBe('Liked Songs')
        expect(rows(wrapper)[1]!.get('[data-part="badge"]').text()).toBe(
            'Imported as "Roadtrip 2026"',
        )
        expect(rows(wrapper)[2]!.get('input').attributes('disabled')).toBeDefined()
        expect(footerButton(wrapper, 'continue-import').attributes('disabled')).toBeDefined()

        await wrapper.get('[data-item="more-service-playlists"]').trigger('click')
        await flushPromises()
        expect(api.listServicePlaylists).toHaveBeenLastCalledWith(
            'spotify',
            { offset: 51, limit: 50 },
            undefined,
        )
        expect(rows(wrapper)).toHaveLength(4)
        expect(wrapper.find('[data-item="more-service-playlists"]').exists()).toBe(false)

        await rows(wrapper)[1]!.get('input').setValue(true)
        await rows(wrapper)[0]!.get('input').setValue(true)
        expect(rows(wrapper)[0]!.attributes('data-state')).toBe('chosen')
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        expect(api.previewServicePlaylists).toHaveBeenCalledWith(
            'spotify',
            ['liked-songs', 'p1'],
            undefined,
        )
        expect(stateOf(wrapper)).toBe('preview')
        const names = wrapper.findAll('[data-field="import-playlist-name"] input')
        expect(names.map((input) => (input.element as HTMLInputElement).value)).toEqual([
            'Liked Songs',
            'Roadtrip 2026',
        ])
        expect(wrapper.findAll('[data-item="updates-playlist"]')).toHaveLength(1)

        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()

        const body = imports.importPlaylists.mock.calls[0]![0]
        expect(body.playlists.map((item: { name: string }) => item.name)).toEqual([
            'Liked Songs',
            'Roadtrip 2026',
        ])
        expect(body.playlists[1].source).toEqual({ service: 'Spotify', id: 'p1' })
        expect(body.playlists[0].songs[0].isrc).toBe('USAB12600001')
        expect(stateOf(wrapper)).toBe('done')
        const results = wrapper.findAll('[data-part="import-result"]')
        expect(results.map((item) => item.attributes('data-state'))).toEqual(['created', 'updated'])
        expect(wrapper.emitted('imported')![0]![0]).toHaveLength(2)
        wrapper.unmount()
    })

    it('signs in to Apple Music once and passes its token', async () => {
        streaming.appleMusicUserToken.mockResolvedValue('user-token')
        api.listServicePlaylists.mockResolvedValue({
            items: [playlist({ id: 'p.1', name: 'Mix', owner: null })],
            nextOffset: null,
        })
        api.previewServicePlaylists.mockResolvedValue({ ...preview, format: 'AppleMusic' })
        const wrapper = await mountDialog('apple-music')

        expect(api.listServicePlaylists).toHaveBeenCalledWith(
            'apple-music',
            { offset: 0, limit: 100 },
            'user-token',
        )
        await rows(wrapper)[0]!.get('input').setValue(true)
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        expect(api.previewServicePlaylists).toHaveBeenCalledWith(
            'apple-music',
            ['p.1'],
            'user-token',
        )
        expect(streaming.appleMusicUserToken).toHaveBeenCalledOnce()
        wrapper.unmount()
    })

    it('pages YouTube Music by token and names its liked music', async () => {
        api.listServicePlaylists
            .mockResolvedValueOnce({
                items: [liked, playlist({ id: 'PLroad', name: 'Road Trip', songCount: null })],
                nextOffset: null,
                nextPageToken: 'page1',
            })
            .mockResolvedValueOnce({ items: [later], nextOffset: null, nextPageToken: null })
        api.previewServicePlaylists.mockResolvedValue({
            ...preview,
            format: 'YouTube',
            playlists: [
                { ...preview.playlists[0]!, source: { service: 'YouTube', id: 'liked-songs' } },
            ],
        })
        const wrapper = await mountDialog('youtube')

        expect(api.listServicePlaylists).toHaveBeenCalledWith(
            'youtube',
            { offset: 0, limit: 50 },
            undefined,
        )
        expect(rows(wrapper)[0]!.get('[data-part="label"]').text()).toBe('Liked music')
        expect(rows(wrapper)[1]!.find('[data-field="song-count"]').exists()).toBe(false)
        await wrapper.get('[data-item="more-service-playlists"]').trigger('click')
        await flushPromises()
        expect(api.listServicePlaylists).toHaveBeenLastCalledWith(
            'youtube',
            { pageToken: 'page1', limit: 50 },
            undefined,
        )
        expect(rows(wrapper)).toHaveLength(3)
        expect(wrapper.find('[data-item="more-service-playlists"]').exists()).toBe(false)

        await rows(wrapper)[0]!.get('input').setValue(true)
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        expect(api.previewServicePlaylists).toHaveBeenCalledWith(
            'youtube',
            ['liked-songs'],
            undefined,
        )
        expect(streaming.appleMusicUserToken).not.toHaveBeenCalled()
        const names = wrapper.findAll('[data-field="import-playlist-name"] input')
        expect(names.map((input) => (input.element as HTMLInputElement).value)).toEqual([
            'Liked music',
        ])
        wrapper.unmount()
    })

    it('says when the sign-in to Apple Music did not finish', async () => {
        streaming.appleMusicUserToken.mockResolvedValue(null)
        const wrapper = await mountDialog('apple-music')

        expect(api.listServicePlaylists).not.toHaveBeenCalled()
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'Sign in to Apple Music to import its playlists, then try again.',
        )
        expect(wrapper.find('[data-item="retry-service-playlists"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('takes over the ratings and plays of a media server after the playlists', async () => {
        const mix = playlist({ id: '7', name: 'Mix', owner: null })
        const calm = playlist({ id: '8', name: 'Calm', owner: null })
        api.listServicePlaylists.mockResolvedValue({ items: [mix, calm], nextOffset: null })
        const fromPlex = (name: string, id: string) => ({
            ...preview.playlists[1]!,
            name,
            existingPlaylistId: null,
            source: { service: 'Plex' as const, id: `0123456789abcdef:${id}` },
        })
        api.previewServicePlaylists.mockResolvedValue({
            format: 'Plex',
            playlists: [fromPlex('Mix', '7'), fromPlex('Calm', '8')],
            statistics: {
                offersRatings: true,
                offersPlayCounts: true,
                ratingCount: 3,
                newRatingCount: 2,
                playedSongCount: 4,
                playCount: 12,
            },
        } satisfies PlaylistImportPreview)
        imports.importPlaylists.mockResolvedValue({ playlists: [] })
        mediaServers.importMediaServerStatistics.mockResolvedValue({
            offersRatings: true,
            offersPlayCounts: true,
            ratingCount: 0,
            newRatingCount: 0,
            playedSongCount: 4,
            playCount: 12,
        })
        const wrapper = await mountDialog('plex')

        expect(api.listServicePlaylists).toHaveBeenCalledWith(
            'plex',
            { offset: 0, limit: 100 },
            undefined,
        )
        await rows(wrapper)[0]!.get('input').setValue(true)
        await rows(wrapper)[1]!.get('input').setValue(true)
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        const statistics = wrapper.get('[data-part="import-statistics"]')
        expect(statistics.attributes('data-state')).toBe('available')
        expect(statistics.get('[data-field="take-ratings"]').text()).toContain('new: 2')
        expect(statistics.get('[data-field="take-plays"]').text()).toContain('12 plays of 4 songs')
        await statistics.get('[data-field="take-plays"] input').setValue(true)
        await wrapper.findAll('[data-field="import-playlist"] input')[1]!.setValue(false)
        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()

        expect(mediaServers.importMediaServerStatistics).toHaveBeenCalledExactlyOnceWith(
            'Plex',
            ['7'],
            { ratings: false, playCounts: true },
        )
        expect(stateOf(wrapper)).toBe('done')
        expect(wrapper.get('[data-field="statistics-result"]').text()).toBe(
            'Taken over: ratings of 0 songs, 12 plays of 4 songs.',
        )
        wrapper.unmount()
    })

    it('imports from a media server without taking over statistics unless asked', async () => {
        api.listServicePlaylists.mockResolvedValue({ items: [roadTrip], nextOffset: null })
        api.previewServicePlaylists.mockResolvedValue({
            ...preview,
            format: 'Jellyfin',
            statistics: {
                offersRatings: false,
                offersPlayCounts: true,
                ratingCount: 0,
                newRatingCount: 0,
                playedSongCount: 0,
                playCount: 0,
            },
        } satisfies PlaylistImportPreview)
        imports.importPlaylists.mockResolvedValue({ playlists: [] })
        const wrapper = await mountDialog('jellyfin')

        await rows(wrapper)[0]!.get('input').setValue(true)
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        const statistics = wrapper.get('[data-part="import-statistics"]')
        expect(statistics.attributes('data-state')).toBe('none')
        expect(statistics.get('[data-field="no-statistics"]').text()).toContain('no ratings')
        expect(statistics.find('[data-field="take-plays"]').exists()).toBe(false)
        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()

        expect(stateOf(wrapper)).toBe('done')
        expect(mediaServers.importMediaServerStatistics).not.toHaveBeenCalled()
        wrapper.unmount()
    })

    it('shows no statistics for a streaming service', async () => {
        api.listServicePlaylists.mockResolvedValue({ items: [roadTrip], nextOffset: null })
        api.previewServicePlaylists.mockResolvedValue(preview)
        const wrapper = await mountDialog()

        await rows(wrapper)[0]!.get('input').setValue(true)
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        expect(wrapper.find('[data-part="import-statistics"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('keeps the choice when the service refuses a playlist', async () => {
        api.listServicePlaylists.mockResolvedValue({ items: [roadTrip], nextOffset: null })
        api.previewServicePlaylists.mockRejectedValue(
            Object.assign(new Error('restricted'), { code: 'streaming.restricted', status: 403 }),
        )
        const wrapper = await mountDialog()

        await rows(wrapper)[0]!.get('input').setValue(true)
        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        expect(stateOf(wrapper)).toBe('choose')
        expect(rows(wrapper)[0]!.attributes('data-state')).toBe('chosen')
        expect(wrapper.get('[data-part="alert"]').text()).toContain(
            'Spotify does not share the songs of one of these playlists.',
        )
        wrapper.unmount()
    })
})
