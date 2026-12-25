import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { YouTubeConnection as Connection } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    getYouTubeConnection: vi.fn(),
    getYouTubeAuthorization: vi.fn(),
    connectYouTube: vi.fn(),
    disconnectYouTube: vi.fn(),
    testYouTube: vi.fn(),
}))

vi.mock('@/youtube/api', () => api)

const { default: YouTubeConnection } = await import('../YouTubeConnection.vue')

const connected: Connection = {
    status: 'Connected',
    accountName: 'Anna',
    connectedAt: '2026-12-20T10:00:00Z',
}

async function mountSection(connection: Connection) {
    api.getYouTubeConnection.mockResolvedValue(connection)
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/settings')
    const wrapper = mount(YouTubeConnection, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('YouTubeConnection', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('says that the admin sets up YouTube Music and offers no connect without it', async () => {
        const wrapper = await mountSection({ status: 'NotConfigured' })

        const section = wrapper.get('[data-part="streaming-connection"][data-item="youtube"]')
        expect(section.attributes('data-state')).toBe('not-configured')
        expect(section.get('[data-field="not-configured"]').text()).toContain('admin')
        expect(section.find('[data-item="connect"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('connects at Google with the redirect address of this app', async () => {
        const assign = vi.fn()
        vi.stubGlobal('location', { ...window.location, assign, origin: 'http://localhost:3000' })
        api.getYouTubeAuthorization.mockResolvedValue({
            url: 'https://accounts.google.com/o/oauth2/v2/auth?state=s',
            expiresAt: '2026-12-25T10:15:00Z',
        })
        const wrapper = await mountSection({ status: 'NotConnected' })

        expect(wrapper.find('[data-field="redirect-warning"]').exists()).toBe(false)
        await wrapper.get('[data-item="connect"]').trigger('click')
        await flushPromises()

        expect(api.getYouTubeAuthorization).toHaveBeenCalledExactlyOnceWith(
            'http://localhost:3000/settings/streaming/youtube',
        )
        expect(assign).toHaveBeenCalledExactlyOnceWith(
            'https://accounts.google.com/o/oauth2/v2/auth?state=s',
        )
        wrapper.unmount()
    })

    it('warns at an address Google does not accept and keeps connect disabled', async () => {
        vi.stubGlobal('location', { ...window.location, origin: 'http://192.168.1.10:8080' })
        const wrapper = await mountSection({ status: 'NotConnected' })

        expect(wrapper.get('[data-field="redirect-warning"]').text()).toContain('localhost')
        expect(wrapper.get('[data-item="connect"]').attributes('disabled')).toBeDefined()
        wrapper.unmount()
    })

    it('shows the channel, tests and disconnects the account', async () => {
        api.testYouTube.mockResolvedValue(connected)
        api.disconnectYouTube.mockResolvedValue(undefined)
        const wrapper = await mountSection(connected)

        expect(wrapper.get('[data-field="account"]').text()).toBe('Channel: Anna')
        expect(wrapper.get('[data-item="google-connections"]').attributes('href')).toBe(
            'https://myaccount.google.com/connections',
        )
        await wrapper.get('[data-item="test-connection"]').trigger('click')
        await flushPromises()
        expect(wrapper.get('[data-field="connection-result"]').text()).toContain('accepted')

        api.getYouTubeConnection.mockResolvedValue({ status: 'NotConnected' })
        await wrapper.get('[data-item="disconnect"]').trigger('click')
        await flushPromises()

        expect(api.disconnectYouTube).toHaveBeenCalledOnce()
        expect(wrapper.get('[data-part="streaming-connection"]').attributes('data-state')).toBe(
            'not-connected',
        )
        expect(wrapper.get('[data-field="connection-result"]').text()).toContain('disconnected')
        wrapper.unmount()
    })

    it('asks to connect again once Google no longer accepts the connection', async () => {
        const wrapper = await mountSection({ status: 'AuthorizationFailed', accountName: 'Anna' })

        expect(wrapper.get('[data-field="authorization-failed"]').text()).toContain('7 days')
        expect(wrapper.get('[data-item="connect"]').text()).toBe('Connect again')
        expect(wrapper.find('[data-item="disconnect"]').exists()).toBe(true)
        wrapper.unmount()
    })
})
