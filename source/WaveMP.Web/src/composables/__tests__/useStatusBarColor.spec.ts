import { afterEach, describe, expect, it } from 'vitest'
import { defineComponent, h, nextTick } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import { mount } from '@vue/test-utils'
import { useFullPlayerStore } from '@/stores/fullPlayer'
import {
    fullPlayerAttribute,
    lastThemeColorStorageKey,
    statusBarColorVariable,
    themeColorVariable,
} from '@/themes/themes'
import { useStatusBarColor } from '../useStatusBarColor'

// The base CSS gives the status bar the color at the top of the full-screen player while the root
// element is marked; jsdom applies no media queries, so the tests set the result of the base CSS
// (--wmp-status-bar-color) themselves.
describe('useStatusBarColor', () => {
    const root = document.documentElement

    afterEach(() => {
        root.removeAttribute(fullPlayerAttribute)
        root.style.removeProperty(themeColorVariable)
        root.style.removeProperty(statusBarColorVariable)
        document.head.querySelector('meta[name="theme-color"]')?.remove()
        localStorage.removeItem(lastThemeColorStorageKey)
    })

    function mountShell() {
        setActivePinia(createPinia())
        const wrapper = mount(
            defineComponent({
                setup() {
                    useStatusBarColor()
                    return () => h('div')
                },
            }),
        )
        return { wrapper, fullPlayer: useFullPlayerStore() }
    }

    function themeColorMeta(): string | undefined {
        return document.head.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content
    }

    it('starts with the player closed and the theme color in the status bar', () => {
        root.style.setProperty(themeColorVariable, '#43484f')

        mountShell()

        expect(root.hasAttribute(fullPlayerAttribute)).toBe(false)
        expect(themeColorMeta()).toBe('#43484f')
    })

    it('marks the open player and hands the color at its top to the browser', async () => {
        root.style.setProperty(themeColorVariable, '#43484f')
        const { fullPlayer } = mountShell()

        // What the base CSS computes once the root is marked.
        root.style.setProperty(statusBarColorVariable, '#1b1e23')
        fullPlayer.expand()
        await nextTick()

        expect(root.getAttribute(fullPlayerAttribute)).toBe('open')
        expect(themeColorMeta()).toBe('#1b1e23')
        expect(localStorage.getItem(lastThemeColorStorageKey)).toBe('#43484f')

        root.style.removeProperty(statusBarColorVariable)
        fullPlayer.collapse()
        await nextTick()

        expect(root.hasAttribute(fullPlayerAttribute)).toBe(false)
        expect(themeColorMeta()).toBe('#43484f')
    })

    it('gives the status bar back to the theme color when the shell goes away', async () => {
        root.style.setProperty(themeColorVariable, '#43484f')
        const { wrapper, fullPlayer } = mountShell()
        fullPlayer.expand()
        await nextTick()
        expect(root.getAttribute(fullPlayerAttribute)).toBe('open')

        wrapper.unmount()

        expect(root.hasAttribute(fullPlayerAttribute)).toBe(false)
        expect(themeColorMeta()).toBe('#43484f')
    })
})
