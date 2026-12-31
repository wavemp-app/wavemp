import {
    onBeforeUnmount,
    onMounted,
    ref,
    watch,
    type CSSProperties,
    type Ref,
    type WatchSource,
} from 'vue'

/** Position and size of the active element within its container, in CSS pixels. */
export interface IndicatorBox {
    readonly x: number
    readonly y: number
    readonly width: number
    readonly height: number
}

const emptyBox: IndicatorBox = { x: 0, y: 0, width: 0, height: 0 }

function round(value: number): number {
    return Math.round(value * 100) / 100
}

/**
 * The box of the active element relative to its container, from the inner edge of the border of
 * the container (the edge from which an absolutely placed child counts, as the indicator is) and
 * including the scrolled distance of the container; empty without an active element or while the
 * active element is not rendered, e.g. inside a collapsed group of a tree. Measured from the outer
 * edge, the indicator sat one border width too far down and to the right in a group with a border,
 * e.g. below the bottom navigation of a theme with a line along its top.
 */
export function indicatorBox(container: Element, active: Element | null): IndicatorBox {
    if (!active) {
        return emptyBox
    }

    const outer = container.getBoundingClientRect()
    const inner = active.getBoundingClientRect()
    if (inner.width === 0 && inner.height === 0) {
        return emptyBox
    }

    return {
        x: round(inner.left - outer.left - container.clientLeft + container.scrollLeft),
        y: round(inner.top - outer.top - container.clientTop + container.scrollTop),
        width: round(inner.width),
        height: round(inner.height),
    }
}

/**
 * The runtime variables of the theme API for a group with one active element (e.g. the checked
 * option of a segmented control, the current tab): number of items, index of the active one and
 * its box. A theme moves a data-part="indicator" of the group to it with CSS only.
 */
export function indicatorVariables(count: number, index: number, box: IndicatorBox): CSSProperties {
    return {
        '--wmp-item-count': count,
        '--wmp-active-index': index,
        '--wmp-indicator-x': `${box.x}px`,
        '--wmp-indicator-y': `${box.y}px`,
        '--wmp-indicator-width': `${box.width}px`,
        '--wmp-indicator-height': `${box.height}px`,
    }
}

/**
 * Measures the active element of a group (e.g. the checked option of a segmented control), so
 * themes can move a data-part="indicator" to it with CSS only (--wmp-indicator-x, -y, -width and
 * -height). It measures again when the active element changes and when the container or its
 * children change their size. It measures after the layout of a frame, in the report of a
 * ResizeObserver (observing the container anew makes it report after the next layout): measuring
 * right after a change would make the browser style and lay out the page an extra time, e.g. the
 * whole page while a list draws its rows next to the navigation. Without ResizeObserver it
 * measures on changes only, right after the update of the DOM.
 */
export function useIndicator(
    container: Ref<HTMLElement | null>,
    activeSelector: string,
    changes: WatchSource<unknown>,
): Ref<IndicatorBox> {
    const box = ref<IndicatorBox>(emptyBox)
    let observer: ResizeObserver | null = null

    function measure(): void {
        const element = container.value
        if (element) {
            box.value = indicatorBox(element, element.querySelector(activeSelector))
        }
    }

    /** Measures after the next layout (see above), or at once without ResizeObserver. */
    function measureAfterLayout(): void {
        const element = container.value
        if (!observer || !element) {
            measure()
            return
        }

        observer.unobserve(element)
        observer.observe(element)
    }

    watch(changes, measureAfterLayout, { flush: 'post' })

    onMounted(() => {
        const element = container.value
        if (!element || typeof ResizeObserver === 'undefined') {
            measure()
            return
        }

        // Reports the sizes after the first layout, which measures the active element.
        observer = new ResizeObserver(measure)
        observer.observe(element)
        for (const child of element.children) {
            observer.observe(child)
        }
    })

    onBeforeUnmount(() => {
        observer?.disconnect()
        observer = null
    })

    return box
}
