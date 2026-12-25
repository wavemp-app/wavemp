import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { MediaServer } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    listMediaServers: vi.fn(),
    connectMediaServer: vi.fn(),
    testMediaServer: vi.fn(),
    disconnectMediaServer: vi.fn(),
    importMediaServerStatistics: vi.fn(),
}))

vi.mock('@/mediaServers/api', () => api)

const { default: MediaServers } = await import('../MediaServers.vue')

function server(kind: MediaServer['kind'], overrides: Partial<MediaServer> = {}): MediaServer {
    return {
        kind,
        status: 'NotConnected',
        offersRatings: kind === 'Plex' || kind === 'Subsonic',
        offersPlayCounts: true,
        ...overrides,
    }
}

const plexConnected = server('Plex', {
    status: 'Connected',
    serverName: 'Living Room',
    connectedAt: '2026-12-20T10:00:00Z',
})

async function mountSection(servers: MediaServer[]) {
    api.listMediaServers.mockResolvedValue({ servers })
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/settings')
    const wrapper = mount(MediaServers, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountSection>>

function row(wrapper: Wrapper, item: string) {
    return wrapper.get(`[data-part="streaming-connection"][data-item="${item}"]`)
}

function dialog() {
    return document.body.querySelector('[data-part="dialog"][data-item="media-server-connect"]')
}

function input(field: string): HTMLInputElement {
    return dialog()!.querySelector(`[data-field="${field}"] input`) as HTMLInputElement
}

async function type(field: string, value: string): Promise<void> {
    const element = input(field)
    element.value = value
    element.dispatchEvent(new Event('input'))
    await flushPromises()
}

async function submit(): Promise<void> {
    dialog()!.querySelector('form')!.dispatchEvent(new Event('submit'))
    await flushPromises()
}

const all = [server('Plex'), server('Jellyfin'), server('Emby'), server('Subsonic')]

describe('MediaServers', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('lists every kind of server with its state and names', async () => {
        const wrapper = await mountSection([plexConnected, ...all.slice(1)])

        const plex = row(wrapper, 'plex')
        expect(plex.attributes('data-state')).toBe('connected')
        expect(plex.get('[data-field="server"]').text()).toBe('Server: Living Room')
        expect(plex.find('[data-field="account"]').exists()).toBe(false)
        expect(plex.find('[data-item="test-connection"]').exists()).toBe(true)
        expect(plex.find('[data-field="import"]').exists()).toBe(true)
        const subsonic = row(wrapper, 'subsonic')
        expect(subsonic.attributes('data-state')).toBe('not-connected')
        expect(subsonic.get('[data-part="service-name"]').text()).toBe('Navidrome (Subsonic)')
        expect(subsonic.find('[data-item="disconnect"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('connects Plex with address and token, without a user name', async () => {
        api.connectMediaServer.mockResolvedValue(plexConnected)
        const wrapper = await mountSection(all)

        await row(wrapper, 'plex').get('[data-item="connect"]').trigger('click')
        await flushPromises()
        expect(dialog()!.getAttribute('data-service')).toBe('plex')
        expect(dialog()!.querySelector('[data-field="user-name"]')).toBeNull()
        expect(input('secret').type).toBe('password')
        await type('address', ' 192.168.1.10:32400 ')
        await type('secret', 'token')
        await submit()

        expect(api.connectMediaServer).toHaveBeenCalledExactlyOnceWith('Plex', {
            address: '192.168.1.10:32400',
            userName: '',
            secret: 'token',
        })
        expect(row(wrapper, 'plex').attributes('data-state')).toBe('connected')
        expect(row(wrapper, 'plex').get('[data-field="connection-result"]').text()).toBe(
            'The server is connected.',
        )
        wrapper.unmount()
    })

    it('asks for the user name of Jellyfin and shows a refusal at its field', async () => {
        api.connectMediaServer.mockRejectedValue(
            Object.assign(new Error('user'), { code: 'streaming.user_not_found', status: 422 }),
        )
        const wrapper = await mountSection(all)

        await row(wrapper, 'jellyfin').get('[data-item="connect"]').trigger('click')
        await flushPromises()
        await submit()
        expect(api.connectMediaServer).not.toHaveBeenCalled()
        expect(dialog()!.querySelectorAll('[data-part="field-error"]')).toHaveLength(3)

        await type('address', 'http://jellyfin:8096')
        await type('user-name', 'Bob')
        await type('secret', 'key')
        await submit()

        expect(api.connectMediaServer).toHaveBeenCalledWith('Jellyfin', {
            address: 'http://jellyfin:8096',
            userName: 'Bob',
            secret: 'key',
        })
        const error = dialog()!.querySelector('[data-field="user-name"] [data-part="field-error"]')
        expect(error?.textContent).toBe('The server has no user of this name.')
        wrapper.unmount()
    })

    it('says when the server cannot be reached at the address', async () => {
        api.connectMediaServer.mockRejectedValue(
            Object.assign(new Error('down'), { code: 'streaming.server_unreachable', status: 503 }),
        )
        const wrapper = await mountSection(all)

        await row(wrapper, 'subsonic').get('[data-item="connect"]').trigger('click')
        await flushPromises()
        await type('address', 'http://music')
        await type('user-name', 'anna')
        await type('secret', 'secret')
        await submit()

        const error = dialog()!.querySelector('[data-field="address"] [data-part="field-error"]')
        expect(error?.textContent).toContain('no Navidrome (Subsonic) server at this address')
        wrapper.unmount()
    })

    it('tests and disconnects a connected server', async () => {
        api.testMediaServer.mockResolvedValue({ ...plexConnected, status: 'AuthorizationFailed' })
        const wrapper = await mountSection([plexConnected, ...all.slice(1)])

        await row(wrapper, 'plex').get('[data-item="test-connection"]').trigger('click')
        await flushPromises()
        expect(row(wrapper, 'plex').attributes('data-state')).toBe('authorization-failed')
        expect(row(wrapper, 'plex').get('[data-field="connection-result"]').text()).toContain(
            'no longer accepts',
        )

        api.listMediaServers.mockResolvedValue({ servers: all })
        await row(wrapper, 'plex').get('[data-item="disconnect"]').trigger('click')
        await flushPromises()

        expect(api.disconnectMediaServer).toHaveBeenCalledExactlyOnceWith('Plex')
        expect(row(wrapper, 'plex').attributes('data-state')).toBe('not-connected')
        wrapper.unmount()
    })

    it('offers a retry when the servers cannot be loaded', async () => {
        api.listMediaServers.mockRejectedValue(new Error('offline'))
        const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
        await router.push('/settings')
        const wrapper = mount(MediaServers, {
            global: { plugins: [router, createWaveMpI18n('en')] },
        })
        await flushPromises()

        expect(wrapper.get('[data-field="load-error"]').text()).toBe(
            'The media servers could not be loaded.',
        )
        expect(wrapper.find('[data-part="streaming-connection"]').exists()).toBe(false)
        expect(wrapper.find('[data-item="retry"]').exists()).toBe(true)
        wrapper.unmount()
    })
})
