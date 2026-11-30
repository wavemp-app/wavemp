import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ArtistPictureSettings } from '@/api/generated/models'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    getArtistPictureSettings: vi.fn(),
    updateArtistPictureSettings: vi.fn(),
}))

vi.mock('@/library/artistPictureApi', () => api)

const ArtistPictureSettingsForm = (await import('../ArtistPictureSettingsForm.vue')).default

const settings: ArtistPictureSettings = { onlineLookupEnabled: false, fanartTvApiKeySet: false }

async function mountForm() {
    const router = createRouter({
        history: createMemoryHistory(),
        routes: [
            { path: '/', name: 'admin-library', component: { render: () => null } },
            { path: '/admin/services', name: 'admin-services', component: { render: () => null } },
        ],
    })
    await router.push('/')
    const wrapper = mount(ArtistPictureSettingsForm, {
        global: { plugins: [createWaveMpI18n('en'), router] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountForm>>

function input(wrapper: Wrapper, field: string) {
    return wrapper.get(`[data-part="field"][data-field="${field}"] input`)
}

async function submit(wrapper: Wrapper) {
    await wrapper.get('form').trigger('submit')
    await flushPromises()
}

describe('ArtistPictureSettingsForm', () => {
    beforeEach(() => {
        api.getArtistPictureSettings.mockReset().mockResolvedValue(settings)
        api.updateArtistPictureSettings.mockReset()
    })

    it('shows the lookup switched off, what the lookup sends and where the key moved', async () => {
        const wrapper = await mountForm()

        const enabled = input(wrapper, 'artist-pictures-online')
        expect((enabled.element as HTMLInputElement).checked).toBe(false)
        expect(wrapper.find('[data-field="fanart-tv-key"]').exists()).toBe(false)
        expect(wrapper.find('[data-item="remove-fanart-tv-key"]').exists()).toBe(false)
        const note = wrapper.get('[data-item="fanart-tv-key-state"]')
        expect(note.text()).toContain('Services and keys')
        expect(note.get('a[data-item="open-services"]').attributes('href')).toBe('/admin/services')
        expect(wrapper.get('[data-item="artist-pictures-privacy"]').text()).toContain('MusicBrainz')
        wrapper.unmount()
    })

    it('switches the lookup on and sends only that', async () => {
        api.updateArtistPictureSettings.mockResolvedValue({
            ...settings,
            onlineLookupEnabled: true,
        })
        const wrapper = await mountForm()

        await input(wrapper, 'artist-pictures-online').setValue(true)
        await submit(wrapper)

        expect(api.updateArtistPictureSettings).toHaveBeenCalledWith({ onlineLookupEnabled: true })
        expect(wrapper.get('[data-part="alert"][data-state="success"]').text()).toBe(
            'The settings of the artist pictures were saved.',
        )
        wrapper.unmount()
    })

    it('sends nothing that was not changed', async () => {
        api.updateArtistPictureSettings.mockResolvedValue(settings)
        const wrapper = await mountForm()

        await submit(wrapper)

        expect(api.updateArtistPictureSettings).toHaveBeenCalledWith({})
        wrapper.unmount()
    })

    it('tells when saving failed', async () => {
        api.updateArtistPictureSettings.mockRejectedValue(new Error('offline'))
        const wrapper = await mountForm()

        await input(wrapper, 'artist-pictures-online').setValue(true)
        await submit(wrapper)

        expect(wrapper.get('[data-part="alert"][data-state="error"]').text()).toBe(
            'The settings could not be saved.',
        )
        wrapper.unmount()
    })

    it('offers to load the settings again after an error', async () => {
        api.getArtistPictureSettings.mockRejectedValueOnce(new Error('offline'))
        const wrapper = await mountForm()

        expect(wrapper.get('[data-part="alert"][data-state="error"]').text()).toBe(
            'The settings of the artist pictures could not be loaded.',
        )
        await wrapper.get('button[data-item="retry"]').trigger('click')
        await flushPromises()

        expect(wrapper.find('form[data-item="artist-picture-settings"]').exists()).toBe(true)
        wrapper.unmount()
    })
})
