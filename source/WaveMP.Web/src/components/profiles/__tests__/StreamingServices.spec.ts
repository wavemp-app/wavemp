import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ServiceKey } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    getStreamingServices: vi.fn(),
    getSpotifyAuthorization: vi.fn(),
    disconnectSpotify: vi.fn(),
    testSpotify: vi.fn(),
}))
const keys = vi.hoisted(() => ({
    getServiceKeys: vi.fn(),
    saveServiceKey: vi.fn(),
    deleteServiceKey: vi.fn(),
    testServiceKey: vi.fn(),
}))
const youTube = vi.hoisted(() => ({
    getYouTubeConnection: vi.fn(),
    getYouTubeAuthorization: vi.fn(),
    connectYouTube: vi.fn(),
    disconnectYouTube: vi.fn(),
    testYouTube: vi.fn(),
}))

vi.mock('@/streaming/api', () => api)
vi.mock('@/serviceKeys/serviceKeyApi', () => keys)
vi.mock('@/youtube/api', () => youTube)

const { default: StreamingServices } = await import('../StreamingServices.vue')

const spotifyApp: ServiceKey = {
    service: 'Spotify',
    status: 'NotTested',
    source: 'Settings',
    fields: [
        { field: 'ClientId', isSet: true, maxLength: 64 },
        { field: 'ClientSecret', isSet: true, maxLength: 64 },
    ],
}

async function mountSection() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/settings')
    const wrapper = mount(StreamingServices, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('StreamingServices', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of [
            ...Object.values(api),
            ...Object.values(keys),
            ...Object.values(youTube),
        ]) {
            mock.mockReset()
        }
        keys.getServiceKeys.mockResolvedValue({ services: [spotifyApp] })
        youTube.getYouTubeConnection.mockResolvedValue({ status: 'NotConfigured' })
    })

    it('loads the Spotify app of the profile and guides to the redirect address', async () => {
        api.getStreamingServices.mockResolvedValue({
            spotify: { status: 'NotConnected' },
            appleMusic: { available: false },
        })
        const wrapper = await mountSection()

        expect(keys.getServiceKeys).toHaveBeenCalledWith('profile')
        const item = wrapper.get('[data-part="service-item"][data-item="spotify"]')
        expect(item.get('[data-part="guide-value-text"]').text()).toBe(
            `${window.location.origin}/settings/streaming/spotify`,
        )
        expect(item.get('[data-part="streaming-connection"]').attributes('data-state')).toBe(
            'not-connected',
        )
        expect(
            wrapper
                .get('[data-part="streaming-connection"][data-item="apple-music"]')
                .attributes('data-state'),
        ).toBe('unavailable')
        expect(wrapper.get('[data-field="terms"]').text()).toContain('does not download')
        wrapper.unmount()
    })

    it('blocks Connect where Spotify does not accept the address of WaveMP', async () => {
        api.getStreamingServices.mockResolvedValue({ spotify: { status: 'NotConnected' } })
        const wrapper = await mountSection()

        // jsdom runs on http://localhost, which Spotify does not accept.
        expect(wrapper.find('[data-field="redirect-warning"]').exists()).toBe(true)
        expect(wrapper.get('button[data-item="connect"]').attributes('disabled')).toBeDefined()
        wrapper.unmount()
    })

    it('shows the connected account, tests it and disconnects it', async () => {
        api.getStreamingServices.mockResolvedValue({
            spotify: {
                status: 'Connected',
                accountName: 'ana',
                premium: false,
                connectedAt: new Date('2026-12-01T10:00:00Z'),
            },
        })
        api.testSpotify.mockResolvedValue({
            status: 'Connected',
            accountName: 'ana',
            premium: false,
        })
        api.disconnectSpotify.mockResolvedValue(undefined)
        const wrapper = await mountSection()

        const connection = wrapper.get('[data-part="streaming-connection"][data-item="spotify"]')
        expect(connection.get('[data-field="account"]').text()).toBe('Account: ana')
        expect(connection.find('[data-field="premium"]').exists()).toBe(true)
        expect(connection.get('[data-item="spotify-apps"]').attributes('href')).toBe(
            'https://www.spotify.com/account/apps/',
        )

        await connection.get('button[data-item="test-connection"]').trigger('click')
        await flushPromises()
        expect(wrapper.get('[data-field="connection-result"]').text()).toBe(
            'Spotify accepted the connection.',
        )

        api.getStreamingServices.mockResolvedValue({ spotify: { status: 'NotConnected' } })
        await wrapper.get('button[data-item="disconnect"]').trigger('click')
        await flushPromises()
        expect(api.disconnectSpotify).toHaveBeenCalled()
        expect(
            wrapper
                .get('[data-part="streaming-connection"][data-item="spotify"]')
                .attributes('data-state'),
        ).toBe('not-connected')
        wrapper.unmount()
    })
})
