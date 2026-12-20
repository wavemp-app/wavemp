import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    fetchAlbumCover: vi.fn(),
    fetchTrackCover: vi.fn(),
    fetchTrackOwnCover: vi.fn(),
    getTrackCoverState: vi.fn(),
    keepTrackEmbeddedCover: vi.fn(),
    searchPictureCandidates: vi.fn(),
    setCoverFromRelease: vi.fn(),
    setLibraryCover: vi.fn(),
}))

vi.mock('@/library/api', () => api)

const online = vi.hoisted(() => ({ fetchReleaseCover: vi.fn() }))

vi.mock('@/library/onlineMetadata', () => online)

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
        online.fetchReleaseCover.mockReset()
        api.fetchAlbumCover.mockResolvedValue(new Uint8Array([1, 2, 3]).buffer)
    })

    it('shows the one picture of the album with its picture search and no cover rules', async () => {
        const wrapper = await mountDialog()

        expect(wrapper.get('[data-part="dialog-title"]').text()).toBe('Edit album')
        const section = wrapper.get('[data-part="section"][data-item="cover-source"]')
        expect(section.attributes('data-owner')).toBe('album')
        expect(section.get('[data-part="section-title"]').text()).toBe('Picture')
        expect(section.get('[data-item="cover-source-hint"]').text()).toContain('cover.jpg')
        expect(section.get('[data-part="cover-current"] [data-part="label"]').text()).toBe(
            'Current picture',
        )
        expect(api.fetchAlbumCover).toHaveBeenCalled()
        // Albums have no song state and no embedded cover to keep.
        expect(api.getTrackCoverState).not.toHaveBeenCalled()
        expect(section.find('[data-item="keep-embedded"]').exists()).toBe(false)
        expect(section.get('[data-part="picture-search"]').attributes('data-state')).toBe('idle')
        expect(wrapper.find('[data-item="cover-rule"]').exists()).toBe(false)
        expect(wrapper.find('[data-field="cover-fallback"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('closes without a request if nothing was chosen', async () => {
        const wrapper = await mountDialog()

        await save(wrapper)

        expect(api.setLibraryCover).not.toHaveBeenCalled()
        expect(api.setCoverFromRelease).not.toHaveBeenCalled()
        expect(wrapper.emitted('saved')).toBeUndefined()
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
        wrapper.unmount()
    })

    it('sets a chosen picture with the save button and closes', async () => {
        api.setLibraryCover.mockResolvedValue({ storage: 'MediaFolder' })
        const wrapper = await mountDialog()
        const invalidate = vi.spyOn(useCoversStore(), 'invalidate')
        const section = wrapper.get('[data-part="section"][data-item="cover-source"]')
        expect(section.find('[data-part="cover-source"]').exists()).toBe(false)

        await chooseCover(wrapper, png)
        expect(section.get('[data-part="cover-source"]').attributes('data-state')).toBe(
            'chosen-file',
        )
        expect(api.setLibraryCover).not.toHaveBeenCalled()
        await save(wrapper)

        expect(api.setLibraryCover).toHaveBeenCalledWith(
            'album',
            'album',
            expect.any(ArrayBuffer),
            'image/png',
        )
        expect(invalidate).toHaveBeenCalledWith(['album', 'track', 'track-own'])
        expect(wrapper.emitted('saved')).toHaveLength(1)
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
    })

    it('sets the front cover of a release found online', async () => {
        api.searchPictureCandidates.mockResolvedValue({
            candidates: [
                { releaseId: 'r1', album: 'Album', artist: 'Band', date: '2006', agreement: 90 },
            ],
        })
        online.fetchReleaseCover.mockResolvedValue(new Uint8Array([1]).buffer)
        api.setCoverFromRelease.mockResolvedValue({ storage: 'MediaFolder' })
        const wrapper = await mountDialog()

        await wrapper.get('[data-item="search-pictures"]').trigger('click')
        await flushPromises()
        expect(api.searchPictureCandidates).toHaveBeenCalledWith('album', 'album')
        await wrapper.get('[data-part="picture-candidate"]').trigger('click')
        expect(wrapper.get('[data-part="cover-source"]').attributes('data-state')).toBe(
            'chosen-release',
        )
        await save(wrapper)

        expect(api.setCoverFromRelease).toHaveBeenCalledWith('album', 'album', 'r1')
        expect(api.setLibraryCover).not.toHaveBeenCalled()
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
    })

    it('stays open and says so when the picture has to stay in the data folder', async () => {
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

    it('refuses a file that is no picture and shows why setting a picture failed', async () => {
        api.setLibraryCover.mockRejectedValue({ status: 422, code: 'cover.unreadable' })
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
