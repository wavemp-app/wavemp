import type { Page } from '@playwright/test'

// Checks that no part of a theme reaches beyond the app (`app`): the app never scrolls, but a
// part that sticks out of it makes it scrollable, and the shell has to scroll it back (WMP-294).

export interface AppOverflow {
    /** How far the content of the app reaches below and to the right of its box, in pixels. */
    readonly below: number
    readonly right: number
    /** The parts that reach beyond the app, e.g. "bottom-nav > indicator (783 to 840px)". */
    readonly parts: string[]
}

/**
 * How far the content of the app reaches beyond it, and the parts that do: shown parts in the flow
 * of the page (not fixed to the window) beyond the box of the app, outside of any area that clips
 * or scrolls its content (that area holds them).
 */
export async function appOverflow(page: Page): Promise<AppOverflow> {
    return page.locator("[data-part='app']").evaluate((app) => {
        const outer = app.getBoundingClientRect()
        const held = (element: Element | null): boolean => {
            for (let node = element; node && node !== app; node = node.parentElement) {
                const style = getComputedStyle(node)
                if (style.overflowX !== 'visible' || style.overflowY !== 'visible') {
                    return true
                }
            }
            return false
        }
        const name = (element: Element | null): string =>
            element?.getAttribute('data-part') ?? element?.tagName.toLowerCase() ?? ''
        const parts: string[] = []
        for (const element of app.querySelectorAll('*')) {
            const box = element.getBoundingClientRect()
            if (
                (box.width === 0 && box.height === 0) ||
                getComputedStyle(element).position === 'fixed' ||
                held(element.parentElement)
            ) {
                continue
            }
            const beyond =
                box.top < outer.top - 0.5 ||
                box.bottom > outer.bottom + 0.5 ||
                box.left < outer.left - 0.5 ||
                box.right > outer.right + 0.5
            if (beyond) {
                const where =
                    `${Math.round(box.left)} to ${Math.round(box.right)}px, ` +
                    `${Math.round(box.top)} to ${Math.round(box.bottom)}px`
                parts.push(`${name(element.parentElement)} > ${name(element)} (${where})`)
            }
        }
        return {
            below: app.scrollHeight - app.clientHeight,
            right: app.scrollWidth - app.clientWidth,
            parts,
        }
    })
}

/** The overflow as lines for the message of a failed check. */
export function formatAppOverflow(overflow: AppOverflow): string {
    const lines = [`  ${overflow.below}px below, ${overflow.right}px to the right`]
    return [...lines, ...overflow.parts.map((part) => `  ${part}`)].join('\n')
}
