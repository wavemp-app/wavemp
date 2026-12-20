import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({ searchPictureCandidates: vi.fn() }))
const online = vi.hoisted(() => ({ fetchReleaseCover: vi.fn() }))

vi.mock('@/library/api', () => api)
vi.mock('@/library/onlineMetadata', () => online)

const ReleasePictureSearch = (await import('../ReleasePictureSearch.vue')).default
const { createRoutes } = await import('@/router/routes')

async function mountSearch(props: Record<string, unknown> = {}) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    const wrapper = mount(ReleasePictureSearch, {
        props: { owner: 'track', id: 'song', ...props },
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountSearch>>

async function search(wrapper: Wrapper) {
    await wrapper.get('[data-item="search-pictures"]').trigger('click')
    await flushPromises()
}

describe('ReleasePictureSearch', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.searchPictureCandidates.mockReset()
        online.fetchReleaseCover.mockReset().mockResolvedValue(new Uint8Array([1]).buffer)
        URL.createObjectURL = vi.fn(() => 'blob:preview')
        URL.revokeObjectURL = vi.fn()
    })

    it('searches only on request and lists the releases as a radio group', async () => {
        api.searchPictureCandidates.mockResolvedValue({
            candidates: [
                {
                    releaseId: 'r1',
                    album: 'Album',
                    artist: 'Band',
                    date: '2006-01-02',
                    country: 'GB',
                    format: 'CD',
                    agreement: 95,
                },
                { releaseId: 'r2', album: null, artist: null, agreement: 30 },
            ],
        })
        const wrapper = await mountSearch()
        const root = wrapper.get('[data-part="picture-search"]')
        expect(root.attributes('data-state')).toBe('idle')
        expect(root.attributes('data-owner')).toBe('track')
        expect(api.searchPictureCandidates).not.toHaveBeenCalled()

        await search(wrapper)

        expect(api.searchPictureCandidates).toHaveBeenCalledWith('track', 'song')
        expect(online.fetchReleaseCover).toHaveBeenCalledWith('r1')
        expect(online.fetchReleaseCover).toHaveBeenCalledWith('r2')
        expect(root.attributes('data-state')).toBe('ready')
        const list = wrapper.get('[data-part="picture-candidate-list"]')
        expect(list.attributes('role')).toBe('radiogroup')
        const candidates = list.findAll('[data-part="picture-candidate"]')
        expect(candidates[0]!.get('[data-part="picture-candidate-title"]').text()).toBe('Album')
        expect(candidates[0]!.get('[data-part="picture-candidate-artist"]').text()).toBe('Band')
        expect(candidates[0]!.get('[data-part="picture-candidate-detail"]').text()).toBe(
            '2006 · GB · CD',
        )
        expect(candidates[0]!.get('[data-part="cover-image"]').attributes('src')).toBe(
            'blob:preview',
        )
        expect(candidates[1]!.get('[data-part="picture-candidate-title"]').text()).toBe(
            'Release without title',
        )

        await candidates[1]!.trigger('click')
        expect(wrapper.emitted('update:modelValue')?.at(-1)).toEqual(['r2'])
        expect(wrapper.get('[data-item="search-pictures"]').text()).toBe('Search again')
        wrapper.unmount()
    })

    it('says that nothing was found', async () => {
        api.searchPictureCandidates.mockResolvedValue({ candidates: [] })
        const wrapper = await mountSearch()

        await search(wrapper)

        expect(wrapper.get('[data-part="picture-search"]').attributes('data-state')).toBe('empty')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'No release with this album or song was found.',
        )
        wrapper.unmount()
    })

    it.each([
        ['lookup.disabled', 'disabled', 'The online search is off.'],
        ['lookup.unavailable', 'unavailable', 'MusicBrainz cannot be reached.'],
        ['album.not_found', 'not-found', 'no longer in the library'],
        ['other', 'error', 'The search failed.'],
    ])('shows why the search failed for %s', async (code, state, text) => {
        api.searchPictureCandidates.mockRejectedValue({ status: 409, code })
        const wrapper = await mountSearch({ owner: 'album', id: 'album' })

        await search(wrapper)

        expect(wrapper.get('[data-part="picture-search"]').attributes('data-state')).toBe(state)
        expect(wrapper.get('[data-part="alert"][data-state="error"]').text()).toContain(text)
        expect(wrapper.find('[data-item="picture-search-settings"]').exists()).toBe(
            state === 'disabled',
        )
        wrapper.unmount()
    })

    it('names the wait of a service that limits the requests', async () => {
        api.searchPictureCandidates.mockRejectedValue({
            status: 503,
            code: 'lookup.rate_limited',
            retryAfterSeconds: 120,
        })
        const wrapper = await mountSearch()

        await search(wrapper)

        expect(wrapper.get('[data-part="picture-search"]').attributes('data-state')).toBe(
            'rate-limited',
        )
        expect(wrapper.get('[data-part="alert"]').text()).toContain('MusicBrainz is limiting')
        wrapper.unmount()
    })

    it('forgets the search for another song', async () => {
        api.searchPictureCandidates.mockResolvedValue({
            candidates: [{ releaseId: 'r1', album: 'Album', agreement: 90 }],
        })
        const wrapper = await mountSearch()
        await search(wrapper)

        await wrapper.setProps({ id: 'other' })
        await flushPromises()

        expect(wrapper.get('[data-part="picture-search"]').attributes('data-state')).toBe('idle')
        expect(wrapper.find('[data-part="picture-candidate-list"]').exists()).toBe(false)
        expect(URL.revokeObjectURL).toHaveBeenCalledWith('blob:preview')
        wrapper.unmount()
    })
})
