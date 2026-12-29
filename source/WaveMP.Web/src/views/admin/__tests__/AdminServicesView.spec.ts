import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ServiceKey } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    getServiceKeys: vi.fn(),
    saveServiceKey: vi.fn(),
    deleteServiceKey: vi.fn(),
    testServiceKey: vi.fn(),
}))

vi.mock('@/serviceKeys/serviceKeyApi', () => api)

const { default: AdminServicesView } = await import('../AdminServicesView.vue')

const fanartTv: ServiceKey = {
    service: 'FanartTv',
    status: 'Working',
    source: 'Settings',
    fields: [{ field: 'ApiKey', isSet: true, maxLength: 64 }],
}

const lastFm: ServiceKey = {
    service: 'LastFm',
    status: 'NotSet',
    source: 'None',
    fields: [
        { field: 'ApiKey', isSet: false, maxLength: 64 },
        { field: 'SharedSecret', isSet: false, maxLength: 64 },
    ],
}

async function mountView() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/admin/services')
    const wrapper = mount(AdminServicesView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('AdminServicesView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('shows every service with its state and the callback address of this server', async () => {
        api.getServiceKeys.mockResolvedValue({ services: [lastFm, fanartTv] })
        const wrapper = await mountView()

        const view = wrapper.get('[data-part="view"]')
        expect(view.attributes('data-view')).toBe('admin-services')
        expect(view.attributes('data-state')).toBe('ready')
        // The page belongs to the library, whose entry of the navigation stays active.
        expect(wrapper.get('[data-part="admin-nav-item"][aria-current="page"]').text()).toBe(
            'Library',
        )
        const items = wrapper.findAll('[data-part="service-item"]')
        expect(items.map((item) => item.attributes('data-item'))).toEqual([
            'fanart-tv',
            'last-fm',
            'acoustid',
            'discogs',
            'apple-music',
            'youtube',
        ])
        expect(items.map((item) => item.attributes('data-state'))).toEqual([
            'working',
            'not-set',
            'not-set',
            'not-set',
            'not-set',
            'not-set',
        ])
        // The MusicKit key of Apple Music takes the whole .p8 file in a text area.
        expect(items[4]!.find('[data-field="private-key"] textarea').exists()).toBe(true)
        expect(items[1]!.get('[data-part="guide-value-text"]').text()).toBe(
            `${window.location.origin}/settings/scrobbling/last-fm`,
        )
        // The OAuth client of Google needs the address Google sends a profile back to.
        expect(items[5]!.get('[data-part="guide-value-text"]').text()).toBe(
            `${window.location.origin}/settings/streaming/youtube`,
        )
        wrapper.unmount()
    })

    it('shows a service the server did not list as not set', async () => {
        api.getServiceKeys.mockResolvedValue({ services: [fanartTv] })
        const wrapper = await mountView()

        expect(
            wrapper.get('[data-part="service-item"][data-item="last-fm"]').attributes('data-state'),
        ).toBe('not-set')
        wrapper.unmount()
    })

    it('takes over the state after a test', async () => {
        api.getServiceKeys.mockResolvedValue({ services: [fanartTv, lastFm] })
        api.testServiceKey.mockResolvedValue({ ...fanartTv, status: 'Failed', failure: 'Rejected' })
        const wrapper = await mountView()

        await wrapper.get('[data-item="fanart-tv"] button[data-item="test"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-item="fanart-tv"]').attributes('data-state')).toBe(
            'failed rejected',
        )
        wrapper.unmount()
    })

    it('loads the state again after a removal', async () => {
        api.getServiceKeys
            .mockResolvedValueOnce({ services: [fanartTv, lastFm] })
            .mockResolvedValueOnce({
                services: [
                    { ...fanartTv, status: 'NotSet', fields: [{ field: 'ApiKey', isSet: false }] },
                    lastFm,
                ],
            })
        api.deleteServiceKey.mockResolvedValue(undefined)
        const wrapper = await mountView()

        await wrapper.get('[data-item="fanart-tv"] button[data-item="remove"]').trigger('click')
        await flushPromises()

        expect(api.getServiceKeys).toHaveBeenCalledTimes(2)
        expect(wrapper.get('[data-item="fanart-tv"]').attributes('data-state')).toBe('not-set')
        wrapper.unmount()
    })

    it('offers to load the services again after an error', async () => {
        api.getServiceKeys
            .mockRejectedValueOnce(new Error('offline'))
            .mockResolvedValueOnce({ services: [fanartTv, lastFm] })
        const wrapper = await mountView()

        expect(wrapper.get('[data-part="view"]').attributes('data-state')).toBe('error')
        expect(wrapper.get('[data-part="alert"]').text()).toBe('The services could not be loaded.')
        await wrapper.get('button[data-item="retry"]').trigger('click')
        await flushPromises()

        expect(wrapper.findAll('[data-part="service-item"]')).toHaveLength(6)
        wrapper.unmount()
    })
})
