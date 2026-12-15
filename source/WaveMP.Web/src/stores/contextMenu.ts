import { defineStore } from 'pinia'
import { ref, shallowRef } from 'vue'
import { getTrack } from '@/library/api'
import type { Track } from '@/api/generated/schema'
import type { MenuTarget, SongTarget } from '@/menus/targets'

/** Songs the menu of several songs loads at the same time. */
const loadBatchSize = 8

export interface ContextMenuRequest {
    readonly target: MenuTarget
    readonly x: number
    readonly y: number
    /** Increases with every request, so the same target opens again. */
    readonly sequence: number
}

/** What a place tells about a song it knows only by its id (see openTrack). */
export type SongMenuPlace = Omit<SongTarget, 'type' | 'tracks'>

/**
 * The one context menu of the app: elements ask it to open for a target at a point, the menu host
 * of the shell shows it. Failures of an action (e.g. the songs of an album could not be loaded)
 * are kept as i18n key until the next page.
 */
export const useContextMenuStore = defineStore('contextMenu', () => {
    const request = shallowRef<ContextMenuRequest | null>(null)
    const error = ref<string | null>(null)
    let sequence = 0

    function open(target: MenuTarget, x: number, y: number): void {
        request.value = { target, x, y, sequence: ++sequence }
    }

    /**
     * Opens the menu of a song that the place knows only by its id (e.g. a list of the
     * administration): the song is loaded first, so the menu has all it needs. A request made
     * while it loads wins.
     */
    async function openTrack(
        trackId: string,
        x: number,
        y: number,
        place: SongMenuPlace = {},
    ): Promise<void> {
        const requested = ++sequence
        let track
        try {
            track = await getTrack(trackId)
        } catch {
            track = undefined
        }

        if (requested !== sequence) {
            return
        }

        if (!track) {
            fail('contextMenu.errors.songFailed')
            return
        }

        open({ ...place, type: 'song', tracks: [track] }, x, y)
    }

    /**
     * Opens the menu of several songs that the place knows only by their ids (e.g. the songs
     * selected in the review inbox), in their order; the songs are loaded first, a few at a time.
     * Songs that are gone are left out. A request made while they load wins.
     */
    async function openTracks(
        trackIds: readonly string[],
        x: number,
        y: number,
        place: SongMenuPlace = {},
    ): Promise<void> {
        const requested = ++sequence
        const tracks: Track[] = []
        for (let start = 0; start < trackIds.length; start += loadBatchSize) {
            const loaded = await Promise.all(
                trackIds
                    .slice(start, start + loadBatchSize)
                    .map((id) => getTrack(id).catch(() => undefined)),
            )
            if (requested !== sequence) {
                return
            }
            tracks.push(...loaded.filter((track): track is Track => !!track))
        }

        if (tracks.length === 0) {
            fail('contextMenu.errors.songFailed')
            return
        }

        open({ ...place, type: 'song', tracks }, x, y)
    }

    function fail(key: string): void {
        error.value = key
    }

    function clearError(): void {
        error.value = null
    }

    return { request, error, open, openTrack, openTracks, fail, clearError }
})
