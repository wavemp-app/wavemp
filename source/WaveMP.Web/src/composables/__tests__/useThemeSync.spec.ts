import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import { mount } from '@vue/test-utils'
import { mobileMediaQuery } from '@/themes/breakpoints'
import { shownTheme, useThemeSync } from '../useThemeSync'

describe('shownTheme', () => {
    it('shows the theme of the profile in the variant of its appearance', () => {
        expect(shownTheme({ id: 'accent', appearance: 'dark' }, false, '')).toEqual({
            id: 'accent',
            variant: 'dark',
        })
        expect(shownTheme({ id: 'clear-glass', appearance: 'system' }, true, '')).toEqual({
            id: 'clear-glass',
            variant: 'dark',
        })
    })

    it('shows the default theme for an unknown id', () => {
        expect(shownTheme({ id: 'uploaded-1', appearance: 'light' }, false, '')).toEqual({
            id: 'midnight',
            variant: 'dark',
        })
    })

    it('shows the theme of a preview server with the mode of the device', () => {
        expect(shownTheme({ id: 'midnight', appearance: 'light' }, true, 'accent')).toEqual({
            id: 'accent',
            variant: 'dark',
        })
        expect(shownTheme({ id: 'midnight', appearance: 'dark' }, false, 'clear-glass')).toEqual({
            id: 'clear-glass',
            variant: 'light',
        })
    })
})

describe('useThemeSync', () => {
    afterEach(() => {
        vi.unstubAllGlobals()
        document.documentElement.style.removeProperty('--wmp-theme-color')
        document.head.querySelector('meta[name="theme-color"]')?.remove()
    })

    it('hands the theme color to the browser again when the layout switches', async () => {
        const listeners = new Map<string, () => void>()
        const matches = new Map<string, boolean>([[mobileMediaQuery, false]])
        vi.stubGlobal('matchMedia', (query: string) => ({
            get matches() {
                return matches.get(query) ?? false
            },
            addEventListener: (_: string, listener: () => void) => listeners.set(query, listener),
            removeEventListener: vi.fn(),
        }))
        setActivePinia(createPinia())
        const wrapper = mount(
            defineComponent({
                setup() {
                    useThemeSync()
                    return () => h('div')
                },
            }),
        )

        // The theme sets another color for phones, e.g. the top of their header.
        document.documentElement.style.setProperty('--wmp-theme-color', '#dfe2e6')
        matches.set(mobileMediaQuery, true)
        listeners.get(mobileMediaQuery)?.()
        await nextTick()

        expect(document.head.querySelector('meta[name="theme-color"]')).toHaveProperty(
            'content',
            '#dfe2e6',
        )
        wrapper.unmount()
    })
})
