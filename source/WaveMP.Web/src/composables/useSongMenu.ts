import type { SongTarget } from '@/menus/targets'
import { useContextMenuStore, type SongMenuPlace } from '@/stores/contextMenu'
import { useContextMenuTrigger } from './useContextMenuTrigger'

/** A song a place knows only by its id; the menu loads it first. */
export interface SongById {
    readonly trackId: string
    readonly place: SongMenuPlace
}

/** Several songs a place knows only by their ids, in their order; the menu loads them first. */
export interface SongsByIds {
    readonly trackIds: readonly string[]
    readonly place: SongMenuPlace
}

/**
 * The context menu of the songs of a place: resolve turns the payload of an element (e.g. an entry
 * of a list) into the song target, or into the ids of songs the menu loads first. open opens it
 * at a point (e.g. from the button "More options"); trigger has the handlers of right click, long
 * press and keyboard (see useContextMenuTrigger).
 */
export function useSongMenu<T>(
    resolve: (payload: T) => SongTarget | SongById | SongsByIds | undefined,
) {
    function open(payload: T, x: number, y: number): void {
        const target = resolve(payload)
        if (!target) {
            return
        }

        // The store is taken when the menu opens, so places without a menu need no store.
        const store = useContextMenuStore()
        if ('trackIds' in target) {
            void store.openTracks(target.trackIds, x, y, target.place)
        } else if ('trackId' in target) {
            void store.openTrack(target.trackId, x, y, target.place)
        } else {
            store.open(target, x, y)
        }
    }

    return { open, trigger: useContextMenuTrigger(open) }
}
