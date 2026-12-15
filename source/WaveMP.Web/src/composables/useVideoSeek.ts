import { onBeforeUnmount, ref } from 'vue'
import {
    createVideoSeekGesture,
    videoSeekDirection,
    type VideoSeekDirection,
    type VideoSeekOverlay,
} from '@/player/videoSeek'

export interface UseVideoSeekOptions {
    /** Seconds a double click or double tap jumps (setting of the profile). */
    step(): number
    /** The position of the music in its file, in seconds. */
    position(): number
    /** The length of the file, in seconds. */
    duration(): number
    /** Moves the music (and with it the video) to a position of its file. */
    seek(position: number): void
}

/**
 * Seeking by double click or double tap on a video (src/player/videoSeek.ts) for a component: the
 * overlay while a series runs (null otherwise) and the last one shown, so it can fade out with its
 * content. A click from the keyboard (Enter or Space on a button) is never part of a double click.
 */
export function useVideoSeek(options: UseVideoSeekOptions) {
    const overlay = ref<VideoSeekOverlay | null>(null)
    const shown = ref<VideoSeekOverlay | null>(null)
    const gesture = createVideoSeekGesture({
        ...options,
        overlay: (value) => {
            overlay.value = value
            if (value) {
                shown.value = value
            }
        },
    })

    /** A click or tap on the area of the video; `single` is what a single click does there. */
    function click(event: MouseEvent, area: Element, single?: () => void): void {
        if (event.detail === 0) {
            single?.()
            return
        }

        const rect = area.getBoundingClientRect()
        gesture.tap(videoSeekDirection(event.clientX, rect.left, rect.width), single)
    }

    function key(direction: VideoSeekDirection, seconds: number): void {
        gesture.key(direction, seconds)
    }

    onBeforeUnmount(() => gesture.dispose())

    return { overlay, shown, click, key }
}
