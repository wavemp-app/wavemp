import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({ connectSpotify: vi.fn(), getStreamingServices: vi.fn() }))

vi.mock('@/streaming/api', () => api)

const { default: SpotifyCallbackView } = await import('../SpotifyCallbackView.vue')

async function mountView(query: string) {
    const router = createRouter({
        history: createMemoryHistory(),
        routes: [
            { path: '/settings', name: 'settings', component: { render: () => null } },
            {
                path: '/settings/streaming/spotify',
                name: 'settings-streaming-spotify',
                component: { render: () => null },
            },
            { path: '/streaming/:service', name: 'streaming', component: { render: () => null } },
        ],
    })
    await router.push(`/settings/streaming/spotify${query}`)
    const wrapper = mount(SpotifyCallbackView, {
        global: { plugins: [createWaveMpI18n('en'), router] },
    })
    await flushPromises()
    return { wrapper, router }
}

describe('SpotifyCallbackView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.connectSpotify.mockReset()
    })

    it('hands the code and the state to the server and opens the Spotify page', async () => {
        api.connectSpotify.mockResolvedValue({ status: 'Connected', accountName: 'ana' })

        const { router } = await mountView('?code=abc&state=xyz')

        expect(api.connectSpotify).toHaveBeenCalledExactlyOnceWith('abc', 'xyz')
        expect(router.currentRoute.value.name).toBe('streaming')
        expect(router.currentRoute.value.params.service).toBe('spotify')
    })

    it('says when the access was refused at Spotify', async () => {
        const { wrapper } = await mountView('?error=access_denied&state=xyz')

        expect(api.connectSpotify).not.toHaveBeenCalled()
        const view = wrapper.get('[data-view="settings-streaming-spotify"]')
        expect(view.attributes('data-state')).toBe('failed')
        expect(wrapper.get('[data-part="alert"]').text()).toContain('refused or canceled')
        expect(wrapper.get('[data-item="back-to-settings"]').attributes('href')).toBe(
            '/settings#streaming',
        )
    })

    it('shows why the server did not connect', async () => {
        api.connectSpotify.mockRejectedValue({
            code: 'streaming.authorization_invalid',
            status: 422,
        })

        const { wrapper, router } = await mountView('?code=abc&state=old')

        expect(router.currentRoute.value.name).toBe('settings-streaming-spotify')
        expect(wrapper.get('[data-part="alert"]').text()).toContain('too old')
    })
})
