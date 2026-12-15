import { beforeEach, describe, expect, it, vi } from 'vitest'
import { createPinia, setActivePinia } from 'pinia'
import type { Track } from '@/api/generated/schema'

const api = vi.hoisted(() => ({ getTrack: vi.fn() }))
vi.mock('@/library/api', () => ({ getTrack: api.getTrack }))

const { useContextMenuStore } = await import('../contextMenu')

function track(id: string): Track {
    return {
        id,
        title: `Song ${id}`,
        artists: [],
        hasAudio: true,
        hasVideo: false,
    } as unknown as Track
}

/** A promise with its resolve function, to finish loads in a chosen order. */
function deferred<T>(): { promise: Promise<T>; resolve: (value: T) => void } {
    let resolve!: (value: T) => void
    const promise = new Promise<T>((done) => {
        resolve = done
    })
    return { promise, resolve }
}

describe('context menu store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.getTrack.mockReset()
    })

    it('opens the menu of a song known by its id once it is loaded, with its place', async () => {
        api.getTrack.mockResolvedValue(track('a'))
        const menu = useContextMenuStore()

        await menu.openTrack('a', 3, 4, { place: 'review' })

        expect(api.getTrack).toHaveBeenCalledWith('a')
        expect(menu.request).toMatchObject({
            target: { type: 'song', place: 'review', tracks: [{ id: 'a' }] },
            x: 3,
            y: 4,
        })
        expect(menu.error).toBeNull()
    })

    it('reports a song that could not be loaded and opens no menu', async () => {
        api.getTrack.mockRejectedValueOnce(new TypeError('Failed to fetch'))
        api.getTrack.mockResolvedValueOnce(undefined)
        const menu = useContextMenuStore()

        await menu.openTrack('a', 1, 1)
        expect(menu.error).toBe('contextMenu.errors.songFailed')
        menu.clearError()

        await menu.openTrack('gone', 1, 1)
        expect(menu.error).toBe('contextMenu.errors.songFailed')
        expect(menu.request).toBeNull()
    })

    it('opens the menu of several songs known by their ids in their order', async () => {
        api.getTrack.mockImplementation(async (id: string) =>
            id === 'gone' ? undefined : track(id),
        )
        const menu = useContextMenuStore()
        const ids = ['c', 'gone', 'a', ...Array.from({ length: 10 }, (_, index) => `n${index}`)]

        await menu.openTracks(ids, 3, 4, { place: 'review' })

        expect(api.getTrack).toHaveBeenCalledTimes(13)
        expect(menu.request?.target).toMatchObject({ type: 'song', place: 'review' })
        const target = menu.request?.target as unknown as { tracks: Track[] }
        expect(target.tracks.map((loaded) => loaded.id)).toEqual(ids.filter((id) => id !== 'gone'))
        expect(menu.error).toBeNull()
    })

    it('reports songs that could not be loaded at all and opens no menu', async () => {
        api.getTrack.mockRejectedValue(new TypeError('Failed to fetch'))
        const menu = useContextMenuStore()

        await menu.openTracks(['a', 'b'], 1, 1)

        expect(menu.error).toBe('contextMenu.errors.songFailed')
        expect(menu.request).toBeNull()
    })

    it('lets a later request win over a song still loading', async () => {
        const slow = deferred<Track>()
        api.getTrack.mockReturnValueOnce(slow.promise).mockResolvedValueOnce(track('b'))
        const menu = useContextMenuStore()

        const first = menu.openTrack('a', 1, 1)
        await menu.openTrack('b', 2, 2)
        slow.resolve(track('a'))
        await first

        expect(menu.request?.target).toMatchObject({ tracks: [{ id: 'b' }] })

        const later = deferred<Track>()
        api.getTrack.mockReturnValueOnce(later.promise)
        const loading = menu.openTrack('c', 1, 1)
        menu.open({ type: 'song', tracks: [track('d')] }, 5, 5)
        later.resolve(track('c'))
        await loading

        expect(menu.request?.target).toMatchObject({ tracks: [{ id: 'd' }] })
    })
})
