import { afterEach, describe, expect, it } from 'vitest'
import {
    applyStatusBarSide,
    statusBarSide,
    statusBarSideAttribute,
    watchStatusBarSide,
    type StatusBarView,
} from '../statusBar'

// Sizes in points as iOS 27 reports them in the installed app.
const duoOuter: StatusBarView = {
    innerWidth: 382,
    innerHeight: 678,
    screen: { width: 466, height: 678 },
    standalone: true,
}

describe('status bar beside the page', () => {
    afterEach(() => {
        document.documentElement.removeAttribute(statusBarSideAttribute)
    })

    it('is on the right of the outer screen of the folded iPhone Duo', () => {
        expect(statusBarSide(duoOuter)).toBe('right')
    })

    it('is not there before iOS narrows the page at the start', () => {
        expect(statusBarSide({ ...duoOuter, innerWidth: 466 })).toBeNull()
    })

    it('is not there on an iPhone, upright or sideways, or on the unfolded Duo', () => {
        const iphone = { width: 402, height: 874 }
        expect(
            statusBarSide({ ...duoOuter, innerWidth: 402, innerHeight: 874, screen: iphone }),
        ).toBeNull()
        expect(
            statusBarSide({ ...duoOuter, innerWidth: 874, innerHeight: 402, screen: iphone }),
        ).toBeNull()
        const inner = { width: 669, height: 951 }
        expect(
            statusBarSide({ ...duoOuter, innerWidth: 669, innerHeight: 951, screen: inner }),
        ).toBeNull()
    })

    it('is not there in a browser tab or in a window beside another app', () => {
        expect(statusBarSide({ ...duoOuter, standalone: false })).toBeNull()
        const ipad = { width: 1032, height: 1376 }
        expect(
            statusBarSide({ ...duoOuter, innerWidth: 678, innerHeight: 1376, screen: ipad }),
        ).toBeNull()
        expect(
            statusBarSide({ ...duoOuter, innerWidth: 980, innerHeight: 1200, screen: ipad }),
        ).toBeNull()
    })

    it('is named on the root element and removed again', () => {
        applyStatusBarSide(document, 'right')
        expect(document.documentElement.getAttribute(statusBarSideAttribute)).toBe('right')
        applyStatusBarSide(document, null)
        expect(document.documentElement.hasAttribute(statusBarSideAttribute)).toBe(false)
    })

    it('follows the size of the page', () => {
        const view = { innerWidth: 466, innerHeight: 678 }
        const listeners: Array<() => void> = []
        const win = {
            document,
            screen: { width: 466, height: 678 },
            get innerWidth() {
                return view.innerWidth
            },
            get innerHeight() {
                return view.innerHeight
            },
            matchMedia: () => ({ matches: true }),
            addEventListener: (_: string, listener: () => void) => listeners.push(listener),
            removeEventListener: (_: string, listener: () => void) =>
                listeners.splice(listeners.indexOf(listener), 1),
        } as unknown as Window

        const stop = watchStatusBarSide(win)
        expect(document.documentElement.hasAttribute(statusBarSideAttribute)).toBe(false)

        view.innerWidth = 382
        listeners.forEach((listener) => listener())
        expect(document.documentElement.getAttribute(statusBarSideAttribute)).toBe('right')

        stop()
        expect(listeners).toHaveLength(0)
    })
})
