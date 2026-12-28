import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import type { WantedTrack } from '@/api/generated/schema'

const api = vi.hoisted(() => ({
    listWantedTracks: vi.fn(),
    setWantedTrackDeclined: vi.fn(),
    attachWantedTrack: vi.fn(),
    dismissWantedTrackMatch: vi.fn(),
    getWantedTrack: vi.fn(),
}))

vi.mock('@/wanted/api', () => api)

const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')

const since = new Date(Date.UTC(2026, 11, 1, 18, 0)).toISOString()

function wanted(id: string, extra: Partial<WantedTrack> = {}): WantedTrack {
    return {
        id,
        title: `Song ${id}`,
        artist: 'K.Flay',
        album: 'Solutions',
        durationMilliseconds: 215_000,
        createdAt: since,
        declinedAt: null,
        wishes: [
            {
                userId: 'u1',
                userName: 'Anna',
                playlistId: 'p1',
                playlistName: 'Road Trip',
                addedAt: since,
            },
            {
                userId: 'u1',
                userName: 'Anna',
                playlistId: 'p2',
                playlistName: 'Car',
                addedAt: since,
            },
            {
                userId: 'u2',
                userName: 'Ben',
                playlistId: 'p3',
                playlistName: 'Mix',
                addedAt: since,
            },
        ],
        profiles: [
            {
                userId: 'u1',
                userName: 'Anna',
                playlists: [
                    { id: 'p1', name: 'Road Trip' },
                    { id: 'p2', name: 'Car' },
                ],
            },
            { userId: 'u2', userName: 'Ben', playlists: [{ id: 'p3', name: 'Mix' }] },
        ],
        possibleMatches: [],
        ...extra,
    }
}

const withMatch = wanted('a', {
    possibleMatches: [
        {
            score: 82,
            foundAt: since,
            track: {
                id: 'track-1',
                title: 'Song a (Live)',
                artists: ['K.Flay'],
                album: null,
                durationMilliseconds: 216_000,
                hasAudio: true,
            },
            comparison: {
                title: 'Different',
                artist: 'Same',
                album: 'Unknown',
                duration: 'Same',
            },
        },
    ],
})

function problem(code: string, status: number): Error {
    return Object.assign(new Error(code), { code, status: status })
}

async function mountView(path = '/admin/wanted') {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push(path)
    const wrapper = mount(RouterView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, router }
}

describe('AdminWantedView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.listWantedTracks.mockResolvedValue({
            items: [withMatch, wanted('b')],
            offset: 0,
            limit: 100,
            total: 2,
        })
    })

    it('lists who wants which song since when, with its possible match beside it', async () => {
        const { wrapper } = await mountView()

        expect(api.listWantedTracks).toHaveBeenCalledWith({
            state: 'Wanted',
            sort: 'CreatedAt',
            offset: 0,
            limit: 100,
        })
        const items = wrapper.findAll('[data-part="wanted-item"]')
        expect(items.map((item) => item.attributes('data-state'))).toEqual([
            'wanted possible-match',
            'wanted',
        ])
        expect(items[0]!.get('[data-part="wanted-title"]').text()).toBe('Song a')
        expect(items[0]!.get('[data-field="context"]').text()).toBe('K.Flay · Solutions')
        expect(items[0]!.get('[data-field="created-at"]').text()).toContain('Wanted since')
        const wishes = items[0]!.findAll('[data-part="wanted-wish"]')
        expect(wishes.map((wish) => wish.text())).toEqual(['Anna:Road Trip, Car', 'Ben:Mix'])

        const rows = items[0]!.findAll('[data-part="wanted-compare-row"]')
        expect(
            rows.map((row) => [row.attributes('data-field'), row.attributes('data-state')]),
        ).toEqual([
            ['title', 'different'],
            ['artist', 'same'],
            ['album', 'unknown'],
            ['duration', 'same'],
        ])
        expect(rows[0]!.get('td[data-side="library"]').text()).toBe('Song a (Live)')
        expect(items[0]!.get('[data-part="wanted-compare-caption"]').text()).toBe(
            'Possible match, similarity 82 %',
        )
        expect(items[0]!.get('[data-item="edit-metadata"]').attributes('href')).toBe(
            '/library/tracks/track-1?edit=metadata',
        )
        wrapper.unmount()
    })

    it('confirms a possible match, after which the song is no longer wanted', async () => {
        api.attachWantedTrack.mockResolvedValue(undefined)
        const { wrapper } = await mountView()

        await wrapper.get('[data-item="confirm-match"]').trigger('click')
        await flushPromises()

        expect(api.attachWantedTrack).toHaveBeenCalledWith('a', 'track-1')
        expect(wrapper.findAll('[data-part="wanted-item"]')).toHaveLength(1)
        wrapper.unmount()
    })

    it('dismisses a possible match and shows the song as the server has it then', async () => {
        api.dismissWantedTrackMatch.mockResolvedValue(undefined)
        api.getWantedTrack.mockResolvedValue(wanted('a'))
        const { wrapper } = await mountView()

        await wrapper.get('[data-item="dismiss-match"]').trigger('click')
        await flushPromises()

        expect(api.dismissWantedTrackMatch).toHaveBeenCalledWith('a', 'track-1')
        expect(api.getWantedTrack).toHaveBeenCalledWith('a')
        expect(wrapper.findAll('[data-part="wanted-item"]')).toHaveLength(2)
        expect(wrapper.find('[data-part="wanted-match"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('marks a song as "will not be added" and wanted again', async () => {
        api.setWantedTrackDeclined.mockImplementation(async (id: string, declined: boolean) =>
            wanted(id, { declinedAt: declined ? new Date().toISOString() : null }),
        )
        const { wrapper } = await mountView()
        const second = () => wrapper.findAll('[data-part="wanted-item"]')[1]!

        await second().get('[data-item="decline-wanted"]').trigger('click')
        await flushPromises()

        expect(api.setWantedTrackDeclined).toHaveBeenCalledWith('b', true)
        expect(second().attributes('data-state')).toBe('declined')
        expect(second().get('[data-part="badge"][data-state="declined"]').text()).toBe(
            'Will not be added',
        )

        await second().get('[data-item="restore-wanted"]').trigger('click')
        await flushPromises()
        expect(api.setWantedTrackDeclined).toHaveBeenLastCalledWith('b', false)
        expect(second().attributes('data-state')).toBe('wanted')
        wrapper.unmount()
    })

    it('drops a song found meanwhile and explains other failures', async () => {
        api.attachWantedTrack.mockRejectedValueOnce(problem('wanted.not_found', 404))
        api.setWantedTrackDeclined.mockRejectedValueOnce(problem('server.error', 500))
        const { wrapper } = await mountView()

        await wrapper
            .findAll('[data-part="wanted-item"]')[1]!
            .get('[data-item="decline-wanted"]')
            .trigger('click')
        await flushPromises()
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The song could not be changed. Try again.',
        )

        await wrapper.get('[data-item="confirm-match"]').trigger('click')
        await flushPromises()
        expect(wrapper.findAll('[data-part="wanted-item"]')).toHaveLength(1)
        wrapper.unmount()
    })

    it('lists only the possible matches of a song of the review inbox', async () => {
        api.listWantedTracks.mockResolvedValue({ items: [], offset: 0, limit: 100, total: 0 })
        const { wrapper, router } = await mountView('/admin/wanted?trackId=track-1')

        expect(api.listWantedTracks).toHaveBeenCalledWith(
            expect.objectContaining({ state: 'PossibleMatches', trackId: 'track-1' }),
        )
        expect(wrapper.get('[data-part="empty-state-title"]').text()).toBe('No wanted songs match.')
        await wrapper.get('[data-item="all-wanted"]').trigger('click')
        await flushPromises()
        expect(router.currentRoute.value.query).toEqual({})
        expect(api.listWantedTracks).toHaveBeenLastCalledWith(
            expect.not.objectContaining({ trackId: expect.anything() }),
        )
        wrapper.unmount()
    })

    it('opens the menu of a wanted song outside its possible matches', async () => {
        const { wrapper } = await mountView()
        const { useContextMenuStore } = await import('@/stores/contextMenu')
        const menu = useContextMenuStore()
        const item = wrapper.findAll('[data-part="wanted-item"]')[0]!

        await item.get('[data-part="wanted-title"]').trigger('contextmenu', {
            clientX: 30,
            clientY: 40,
        })
        expect(menu.request).toMatchObject({
            target: { type: 'wanted-track', wantedTrack: { id: 'a' } },
            x: 30,
            y: 40,
        })

        const sequence = menu.request!.sequence
        // The possible match has the menu of its song of the library, not that of the wanted song.
        await item.get('[data-part="wanted-compare"]').trigger('contextmenu')
        await flushPromises()
        expect(menu.request!.sequence).toBe(sequence)

        await item.get('[data-part="wanted-actions"] [data-part="btn-item-menu"]').trigger('click')
        expect(menu.request?.target).toMatchObject({ type: 'wanted-track' })
        expect(menu.request!.sequence).toBeGreaterThan(sequence)
        wrapper.unmount()
    })
})
