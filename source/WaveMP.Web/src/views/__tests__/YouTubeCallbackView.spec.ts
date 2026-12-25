import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({ connectYouTube: vi.fn(), getYouTubeConnection: vi.fn() }))

vi.mock('@/youtube/api', () => api)

const { default: YouTubeCallbackView } = await import('../YouTubeCallbackView.vue')

async function mountView(query: string) {
    const router = createRouter({
        history: createMemoryHistory(),
        routes: [
            { path: '/settings', name: 'settings', component: { render: () => null } },
            { path: '/playlists', name: 'playlists', component: { render: () => null } },
            {
                path: '/settings/streaming/youtube',
                name: 'settings-streaming-youtube',
                component: { render: () => null },
            },
        ],
    })
    await router.push(`/settings/streaming/youtube${query}`)
    const wrapper = mount(YouTubeCallbackView, {
        global: { plugins: [createWaveMpI18n('en'), router] },
    })
    await flushPromises()
    return { wrapper, router }
}

describe('YouTubeCallbackView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.connectYouTube.mockReset()
    })

    it('hands the code and the state to the server and opens the playlists', async () => {
        api.connectYouTube.mockResolvedValue({ status: 'Connected', accountName: 'Anna' })

        const { router } = await mountView('?code=abc&state=xyz&scope=youtube.readonly')

        expect(api.connectYouTube).toHaveBeenCalledExactlyOnceWith('abc', 'xyz')
        expect(router.currentRoute.value.name).toBe('playlists')
    })

    it('says when the access was refused at Google', async () => {
        const { wrapper } = await mountView('?error=access_denied&state=xyz')

        expect(api.connectYouTube).not.toHaveBeenCalled()
        const view = wrapper.get('[data-view="settings-streaming-youtube"]')
        expect(view.attributes('data-state')).toBe('failed')
        expect(wrapper.get('[data-part="alert"]').text()).toContain('refused or canceled')
        expect(wrapper.get('[data-item="back-to-settings"]').attributes('href')).toBe(
            '/settings#streaming',
        )
    })

    it('shows why the server did not connect', async () => {
        api.connectYouTube.mockRejectedValue({
            code: 'streaming.authorization_rejected',
            status: 422,
        })

        const { wrapper, router } = await mountView('?code=abc&state=xyz')

        expect(router.currentRoute.value.name).toBe('settings-streaming-youtube')
        expect(wrapper.get('[data-part="alert"]').text()).toContain('test user')
    })
})
