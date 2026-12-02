import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    getCoverRule: vi.fn(),
    setCoverRule: vi.fn(),
    fetchCoverRulePreview: vi.fn(),
    getAlbumCoverFallback: vi.fn(),
    setAlbumCoverFallback: vi.fn(),
    setLibraryCover: vi.fn(),
}))

vi.mock('@/library/api', () => api)

const versions = vi.hoisted(() => ({
    listPictureVersions: vi.fn(() => Promise.resolve({ items: [], total: 0 })),
    fetchPictureVersion: vi.fn(),
    restorePictureVersion: vi.fn(),
    pictureVersionPageSize: 12,
}))

vi.mock('@/library/pictureVersionApi', () => versions)

const AlbumMetadataDialog = (await import('../AlbumMetadataDialog.vue')).default
const { useCoversStore } = await import('@/stores/covers')

async function mountDialog() {
    const wrapper = mount(AlbumMetadataDialog, {
        props: { albumId: 'album', open: false },
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountDialog>>

function segments(wrapper: Wrapper, field: string) {
    return wrapper.findAll(`[data-field="${field}"] [data-part="segment"]`)
}

function saveButton(wrapper: Wrapper) {
    return wrapper.get('[data-part="dialog-footer"] button[data-variant="primary"]')
}

async function chooseCover(wrapper: Wrapper, file: File) {
    const input = wrapper.get('[data-item="cover-source"] input[type="file"]')
    Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
    await input.trigger('change')
    await flushPromises()
}

const png = new File([new Uint8Array([0x89, 0x50, 0x4e, 0x47])], 'new.png', { type: 'image/png' })

async function save(wrapper: Wrapper) {
    await saveButton(wrapper).trigger('click')
    await flushPromises()
}

describe('AlbumMetadataDialog', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        URL.createObjectURL = vi.fn(() => 'blob:chosen')
        URL.revokeObjectURL = vi.fn()
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.getCoverRule.mockResolvedValue({
            rule: 'AlbumFirst',
            inheritedPriority: 'TrackFirst',
            effectivePriority: 'AlbumFirst',
        })
        api.getAlbumCoverFallback.mockResolvedValue({
            fallback: 'Inherit',
            inheritedFallback: 'ArtistPicture',
            effectiveFallback: 'ArtistPicture',
        })
    })

    it('shows what the album shows without a cover and the rule of its songs', async () => {
        const wrapper = await mountDialog()

        expect(wrapper.get('[data-part="dialog-title"]').text()).toBe('Edit album')
        expect(api.getCoverRule).toHaveBeenCalledWith('album', 'album')
        expect(api.getAlbumCoverFallback).toHaveBeenCalledWith('album')
        expect(api.fetchCoverRulePreview).not.toHaveBeenCalled()
        expect(wrapper.find('[data-part="cover-preview"]').exists()).toBe(false)
        const fallback = segments(wrapper, 'cover-fallback')
        expect(fallback.map((segment) => segment.text())).toEqual([
            'Default',
            'Artist picture',
            'No cover',
        ])
        expect(fallback[0]?.attributes('aria-checked')).toBe('true')
        expect(
            wrapper.get('[data-field="cover-fallback"] [data-part="field-hint"]').text(),
        ).toContain('Default: Artist picture')
        const rule = segments(wrapper, 'cover-rule')
        expect(rule.map((segment) => segment.attributes('data-item'))).toEqual([
            'inherit',
            'track-first',
            'album-first',
            'track-only',
        ])
        expect(rule[2]?.attributes('aria-checked')).toBe('true')
        wrapper.unmount()
    })

    it('saves only what changed and loads the covers again', async () => {
        api.setAlbumCoverFallback.mockResolvedValue({
            fallback: 'None',
            inheritedFallback: 'ArtistPicture',
            effectiveFallback: 'None',
        })
        const wrapper = await mountDialog()
        const invalidate = vi.spyOn(useCoversStore(), 'invalidate')

        await segments(wrapper, 'cover-fallback')[2]!.trigger('click')
        await save(wrapper)

        expect(api.setAlbumCoverFallback).toHaveBeenCalledWith('album', 'None')
        expect(api.setCoverRule).not.toHaveBeenCalled()
        expect(invalidate).toHaveBeenCalledTimes(1)
        expect(wrapper.emitted('saved')).toHaveLength(1)
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
        wrapper.unmount()
    })

    it('removes the exception of the songs with Default', async () => {
        api.setCoverRule.mockResolvedValue({
            rule: 'Inherit',
            inheritedPriority: 'TrackFirst',
            effectivePriority: 'TrackFirst',
        })
        const wrapper = await mountDialog()

        await segments(wrapper, 'cover-rule')[0]!.trigger('click')
        await save(wrapper)

        expect(api.setCoverRule).toHaveBeenCalledWith('album', 'album', 'Inherit')
        expect(api.setAlbumCoverFallback).not.toHaveBeenCalled()
        wrapper.unmount()
    })

    it('closes without a request if nothing changed', async () => {
        const wrapper = await mountDialog()

        await save(wrapper)

        expect(api.setCoverRule).not.toHaveBeenCalled()
        expect(api.setAlbumCoverFallback).not.toHaveBeenCalled()
        expect(wrapper.emitted('saved')).toBeUndefined()
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
        wrapper.unmount()
    })

    it('shows an error and keeps saving disabled when the rules cannot be loaded', async () => {
        api.getAlbumCoverFallback.mockRejectedValue(new Error('offline'))
        const wrapper = await mountDialog()

        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The cover rule could not be loaded.',
        )
        expect(saveButton(wrapper).attributes('disabled')).toBeDefined()
        wrapper.unmount()
    })

    it('sets a chosen cover with the save button and closes', async () => {
        api.setLibraryCover.mockResolvedValue({ storage: 'MediaFolder' })
        const wrapper = await mountDialog()
        const section = wrapper.get('[data-part="section"][data-item="cover-source"]')
        expect(section.get('[data-part="section-title"]').text()).toBe('New cover')
        expect(section.find('[data-part="cover-source"]').exists()).toBe(false)

        await chooseCover(wrapper, png)
        expect(section.get('[data-part="cover-source"]').attributes('data-state')).toBe('chosen')
        expect(api.setLibraryCover).not.toHaveBeenCalled()
        await save(wrapper)

        expect(api.setLibraryCover).toHaveBeenCalledWith(
            'album',
            'album',
            expect.any(ArrayBuffer),
            'image/png',
        )
        expect(api.setCoverRule).not.toHaveBeenCalled()
        expect(wrapper.emitted('saved')).toHaveLength(1)
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
    })

    it('stays open and says so when the cover has to stay in the data folder', async () => {
        api.setLibraryCover.mockResolvedValue({ storage: 'DataFolder' })
        const wrapper = await mountDialog()

        await chooseCover(wrapper, png)
        await wrapper.get('[data-item="save-cover"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-item="storage"]').attributes('data-state')).toBe('data-folder')
        expect(wrapper.get('[data-item="storage"]').text()).toContain('data folder')
        expect(wrapper.find('[data-part="cover-source"]').exists()).toBe(false)
        expect(wrapper.emitted('saved')).toHaveLength(1)
        expect(wrapper.emitted('update:open')).toBeUndefined()
    })

    it('refuses a file that is no picture and shows why setting a cover failed', async () => {
        api.setLibraryCover.mockRejectedValue({ responseStatusCode: 422, code: 'cover.unreadable' })
        const wrapper = await mountDialog()

        await chooseCover(wrapper, new File(['x'], 'notes.txt', { type: 'text/plain' }))
        expect(wrapper.get('[data-part="alert"][data-state="error"]').text()).toBe(
            'Please choose a JPEG, PNG or WebP picture.',
        )
        expect(wrapper.find('[data-item="save-cover"]').exists()).toBe(false)

        await chooseCover(wrapper, png)
        await save(wrapper)

        expect(wrapper.get('[data-part="alert"][data-state="error"]').text()).toBe(
            'The picture is damaged and cannot be read.',
        )
        expect(wrapper.find('[data-part="cover-source"]').exists()).toBe(true)
        expect(wrapper.emitted('update:open')).toBeUndefined()
    })
})
