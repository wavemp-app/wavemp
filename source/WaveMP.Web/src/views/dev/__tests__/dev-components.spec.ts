import { describe, expect, it } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import DevComponentsView from '../DevComponentsView.vue'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes, devRoutes } from '@/router/routes'
import { devPartPrefix, parts } from '@/themes/parts'

// Parts that only the app shell or the root of the page render around the content. The overview
// shows them in the previews of the real app (iframes), not as single components;
// resume-notice-space only while the player shows the notice "Continue listening from";
// status-bar-backdrop has no height without a safe area at the top outside the installed app,
// status-bar-side is shown only while the status bar of the installed app is beside the page.
const shownInPreviewsOnly = [
    'app',
    'status-bar-backdrop',
    'status-bar-side',
    'content',
    'content-title',
    'resume-notice-space',
]

async function mountOverview() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes(devRoutes) })
    await router.push('/dev/components')
    const wrapper = mount(DevComponentsView, {
        global: { plugins: [router, createPinia(), createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('component overview', () => {
    it('is a route of the development build', () => {
        expect(import.meta.env.DEV).toBe(true)
        expect(devRoutes.map((route) => route.path)).toEqual(['/dev/components'])
        expect(devRoutes[0]?.meta?.bare).toBe(true)
    })

    it('renders every part of the theme API', async () => {
        const wrapper = await mountOverview()

        const rendered = new Set(
            [...wrapper.element.querySelectorAll('[data-part]')].map(
                (element) => element.getAttribute('data-part') ?? '',
            ),
        )
        const missing = parts.filter(
            (part) => !rendered.has(part) && !shownInPreviewsOnly.includes(part),
        )
        expect(missing).toEqual([])

        // Everything else on the page is part of the overview itself.
        const unknown = [...rendered].filter(
            (part) =>
                !(parts as readonly string[]).includes(part) && !part.startsWith(devPartPrefix),
        )
        expect(unknown).toEqual([])

        wrapper.unmount()
    })

    // scripts/part-classes.ts: the build rewrites the part selectors of the styles to classes.
    it('gives every element of a part the class of its part and no other part class', async () => {
        const wrapper = await mountOverview()

        const elements = [...wrapper.element.querySelectorAll('[data-part], [class*="wmp-part-"]')]
        expect(elements.length).toBeGreaterThan(1000)
        const wrong = elements
            .map((element) => {
                const part = element.getAttribute('data-part')
                const classes = [...element.classList].filter((name) =>
                    name.startsWith('wmp-part-'),
                )
                return { part, classes }
            })
            .filter(({ part, classes }) =>
                part === null
                    ? classes.length > 0
                    : classes.length !== 1 || classes[0] !== `wmp-part-${part}`,
            )
        expect(wrong).toEqual([])

        wrapper.unmount()
    })

    it('shows both layouts of the real app', async () => {
        const wrapper = await mountOverview()

        const frames = wrapper.findAll('[data-part="dev-frame"]')
        expect(frames.map((frame) => frame.attributes('data-device'))).toEqual([
            'mobile',
            'desktop',
        ])
        expect(frames.every((frame) => frame.attributes('src') === '/library/songs')).toBe(true)

        wrapper.unmount()
    })

    it('shows the transport bar in all states', async () => {
        const wrapper = await mountOverview()

        const states = wrapper
            .findAll('[data-part="transport"]')
            .map((transport) => transport.attributes('data-state'))
        expect(states).toEqual(
            expect.arrayContaining(['idle', 'playing', 'paused', 'playing expanded']),
        )
        expect(states).toContain('playing plain-audio')
        expect(wrapper.find('[data-part="alert"][data-item="background-effects"]').exists()).toBe(
            true,
        )
        expect(wrapper.find('[data-part="btn-repeat"][data-state="one"]').exists()).toBe(true)
        expect(wrapper.find('[data-part="btn-repeat"][data-state="all"]').exists()).toBe(true)
        expect(wrapper.find('[data-part="btn-shuffle"][data-state="on"]').exists()).toBe(true)
        expect(wrapper.find('[data-part="btn-mute"][data-state="muted"]').exists()).toBe(true)

        wrapper.unmount()
    })

    it('switches the language', async () => {
        const wrapper = await mountOverview()

        const german = wrapper
            .findAll('[data-part="dev-language"] button')
            .find((button) => button.text() === 'Deutsch')
        await german?.trigger('click')

        expect(wrapper.get('[data-part="dev-title"]').text()).toBe('Komponentenübersicht')
        expect(document.documentElement.lang).toBe('de')

        wrapper.unmount()
    })
})
