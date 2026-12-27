import { describe, expect, it, vi } from 'vitest'
import { keepShellInPlace } from '../shellScroll'

function shell(scrollTop: number, scrollLeft: number): HTMLElement {
    const element = document.createElement('div')
    Object.defineProperty(element, 'scrollTop', { value: scrollTop })
    Object.defineProperty(element, 'scrollLeft', { value: scrollLeft })
    element.scrollTo = vi.fn() as typeof element.scrollTo
    return element
}

describe('keeping the app in place', () => {
    it('scrolls the app back when something scrolled it down or sideways', () => {
        for (const [top, left] of [
            [1, 0],
            [0, 2],
            [32, 4],
        ] as const) {
            const element = shell(top, left)
            keepShellInPlace(element)
            expect(element.scrollTo).toHaveBeenCalledWith(0, 0)
        }
    })

    it('leaves the app alone while it is in place', () => {
        const element = shell(0, 0)
        keepShellInPlace(element)
        expect(element.scrollTo).not.toHaveBeenCalled()
    })
})
