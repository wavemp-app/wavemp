import { afterEach, describe, expect, it, vi } from 'vitest'
import { defineComponent, h, nextTick } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import { mount } from '@vue/test-utils'
import { useDeviceThemeStore } from '@/stores/deviceTheme'
import { useSessionStore } from '@/stores/session'
import { mobileMediaQuery } from '@/themes/breakpoints'
import { themeColorMediaQueries } from '@/themes/themes'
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

    /** Mounts useThemeSync with matchMedia of the given conditions; returns how to change one. */
    function mountWithMedia(matches: Map<string, boolean>) {
        const listeners = new Map<string, () => void>()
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
        const change = async (query: string, value: boolean) => {
            matches.set(query, value)
            listeners.get(query)?.()
            await nextTick()
        }
        return { wrapper, change }
    }

    function themeColorMeta(): string | undefined {
        return document.head.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content
    }

    it('hands the theme color to the browser again when the layout switches', async () => {
        const { wrapper, change } = mountWithMedia(new Map([[mobileMediaQuery, false]]))

        // The theme sets another color for phones, e.g. the top of their header.
        document.documentElement.style.setProperty('--wmp-theme-color', '#dfe2e6')
        await change(mobileMediaQuery, true)

        expect(themeColorMeta()).toBe('#dfe2e6')
        wrapper.unmount()
    })

    it.each(themeColorMediaQueries.filter((query) => query !== mobileMediaQuery))(
        'hands the theme color to the browser again when %s changes',
        async (query) => {
            const { wrapper, change } = mountWithMedia(new Map([[query, false]]))

            // E.g. the installed app, where the status bar lies on the header in another color.
            document.documentElement.style.setProperty('--wmp-theme-color', '#0e1013')
            await change(query, true)
            expect(themeColorMeta()).toBe('#0e1013')

            document.documentElement.style.setProperty('--wmp-theme-color', '#43484f')
            await change(query, false)
            expect(themeColorMeta()).toBe('#43484f')
            wrapper.unmount()
        },
    )

    it('shows the own theme of this device instead of the theme of the profile', async () => {
        vi.stubGlobal('matchMedia', () => ({
            matches: false,
            addEventListener: vi.fn(),
            removeEventListener: vi.fn(),
        }))
        vi.stubGlobal(
            'fetch',
            vi.fn(() => Promise.reject(new Error('offline'))),
        )
        setActivePinia(createPinia())
        const session = useSessionStore()
        session.$patch({
            token: 'token',
            sessionId: 'session',
            expiresAt: new Date(Date.now() + 60_000).toISOString(),
            profile: {
                id: 'anna',
                name: 'Anna',
                initials: 'A',
                color: '#2e7d32',
                role: 'User',
                isBuiltIn: false,
                hasPin: false,
                avatarVersion: null,
                avatarPresetId: null,
            },
            theme: { id: 'daylight', appearance: 'light' },
        })
        const wrapper = mount(
            defineComponent({
                setup() {
                    useThemeSync()
                    return () => h('div')
                },
            }),
        )
        const root = document.documentElement
        expect(root.dataset.theme).toBe('daylight')

        useDeviceThemeStore().state = { own: { id: 'accent', appearance: 'dark' } }
        await nextTick()
        expect([root.dataset.theme, root.dataset.themeVariant]).toEqual(['accent', 'dark'])

        useDeviceThemeStore().state = { own: null }
        await nextTick()
        expect(root.dataset.theme).toBe('daylight')
        wrapper.unmount()
    })

    it('watches the installed app and the settings that change the header of a theme', () => {
        expect(themeColorMediaQueries).toEqual(
            expect.arrayContaining([
                mobileMediaQuery,
                '(display-mode: standalone)',
                '(prefers-reduced-transparency: reduce)',
            ]),
        )
    })
})
