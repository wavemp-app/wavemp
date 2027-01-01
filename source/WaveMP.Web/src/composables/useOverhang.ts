import { onBeforeUnmount, readonly, ref, watch, type Ref } from 'vue'

/** The part of a box the overhang needs: its top edge and its height, in CSS pixels. */
export interface OverhangBox {
    readonly top: number
    readonly height: number
}

/**
 * How far an element reaches above the top edge of another one, in whole CSS pixels (rounded up):
 * 0 without the element, while it is not rendered (no height, e.g. display: none) or when it
 * starts at or below that edge.
 */
export function overhang(element: OverhangBox | null, base: OverhangBox | null): number {
    if (!element || !base || element.height <= 0) {
        return 0
    }

    return Math.max(0, Math.ceil(base.top - element.top))
}

/**
 * How far an element reaches over the end of another one, above its bottom edge, in whole CSS
 * pixels (rounded up), while it lies over the lower half of it (e.g. a notice over the end of the
 * content, wherever the transport bar is): 0 without the element, while it is not rendered, when
 * it lies over the upper half or below the bottom edge.
 */
export function overlapAtEnd(element: OverhangBox | null, base: OverhangBox | null): number {
    if (!element || !base || element.height <= 0) {
        return 0
    }

    if (element.top + element.height / 2 < base.top + base.height / 2) {
        return 0
    }

    return Math.max(0, Math.ceil(base.top + base.height - element.top))
}

function box(element: Element | null): OverhangBox | null {
    if (!element) {
        return null
    }

    const rect = element.getBoundingClientRect()
    return { top: rect.top, height: rect.height }
}

/**
 * Measures how far an element that floats above another one (e.g. a notice positioned above the
 * transport bar) reaches over its top edge, so the area there can make room for it. It measures
 * when the element appears, after the layout of that frame (the first report of the
 * ResizeObserver), and again when either element changes its size; without the element the room
 * is 0 at once. Measuring right after the element appeared would make the browser style and lay
 * out the whole page an extra time, e.g. next to a list that just got its rows. Without
 * ResizeObserver it measures when the elements change only. `reach` says what is measured: by default
 * how far the element reaches above the top edge of the other one (`overhang`), or for example how
 * far it reaches over its end (`overlapAtEnd`).
 */
export function useOverhang(
    element: Ref<HTMLElement | null>,
    base: Ref<HTMLElement | null>,
    reach: (element: OverhangBox | null, base: OverhangBox | null) => number = overhang,
): Readonly<Ref<number>> {
    const pixels = ref(0)
    let observer: ResizeObserver | null = null

    function measure(): void {
        const shown = element.value
        pixels.value = shown ? reach(box(shown), box(base.value)) : 0
    }

    function disconnect(): void {
        observer?.disconnect()
        observer = null
    }

    watch(
        [element, base],
        ([shown, below]) => {
            disconnect()
            if (!shown || typeof ResizeObserver === 'undefined') {
                measure()
                return
            }

            // Reports the sizes after the next layout, which measures the element.
            observer = new ResizeObserver(measure)
            for (const observed of [shown, below]) {
                if (observed) {
                    observer.observe(observed)
                }
            }
        },
        { immediate: true, flush: 'post' },
    )

    onBeforeUnmount(disconnect)

    return readonly(pixels)
}
