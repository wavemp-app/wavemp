import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    listPictureVersions: vi.fn(),
    fetchPictureVersion: vi.fn(),
    restorePictureVersion: vi.fn(),
    pictureVersionPageSize: 12,
}))

vi.mock('@/library/pictureVersionApi', () => api)

const PictureVersionList = (await import('../PictureVersionList.vue')).default

const older = {
    id: 'older',
    fileName: 'cover.png',
    replacedAt: new Date('2026-11-30T10:15:00Z'),
    size: 1500,
    isCurrent: true,
}
const newer = {
    id: 'newer',
    fileName: 'cover.jpg',
    replacedAt: new Date('2026-12-01T08:00:00Z'),
    size: 2_400_000,
    isCurrent: false,
}

function mountList(props: Record<string, unknown> = {}) {
    return mount(PictureVersionList, {
        props: { owner: 'album', id: 'album-1', ...props },
        global: { plugins: [createWaveMpI18n('en')] },
    })
}

function problem(code: string) {
    return Object.assign(new Error(code), { code })
}

describe('PictureVersionList', () => {
    beforeEach(() => {
        api.listPictureVersions.mockReset()
        api.fetchPictureVersion.mockReset()
        api.restorePictureVersion.mockReset()
        api.fetchPictureVersion.mockResolvedValue(new Uint8Array([1, 2, 3]).buffer)
        URL.createObjectURL = vi.fn((blob: Blob) => `blob:${blob.size}`)
        URL.revokeObjectURL = vi.fn()
    })

    it('shows nothing while no picture was replaced', async () => {
        api.listPictureVersions.mockResolvedValue({ items: [], total: 0 })

        const wrapper = mountList()
        await flushPromises()

        expect(api.listPictureVersions).toHaveBeenCalledWith('album', 'album-1', 0, 12)
        expect(wrapper.find('[data-part="picture-versions"]').exists()).toBe(false)
    })

    it('lists the replaced pictures with preview, time, file and the one shown now', async () => {
        api.listPictureVersions.mockResolvedValue({ items: [newer, older], total: 2 })

        const wrapper = mountList({ owner: 'artist', id: 'artist-1' })
        await flushPromises()

        expect(api.listPictureVersions).toHaveBeenCalledWith('artist', 'artist-1', 0, 12)
        const section = wrapper.get('[data-part="picture-versions"]')
        expect(section.attributes('data-state')).toBe('ready')
        expect(section.get('[data-part="picture-versions-title"]').text()).toBe('Replaced pictures')
        const items = wrapper.findAll('[data-part="picture-version"]')
        expect(items.map((item) => item.attributes('data-state'))).toEqual(['kept', 'current'])
        expect(items[1]?.attributes('aria-current')).toBe('true')
        expect(items[0]?.get('[data-part="picture-version-details"]').text()).toBe(
            'cover.jpg, 2.4 MB',
        )
        expect(items[0]?.get('[data-part="picture-version-date"]').text()).toContain('2026')
        expect(items[0]?.get('[data-part="cover-image"]').attributes('src')).toBe('blob:3')
        expect(items[0]?.find('[data-item="restore-picture"]').exists()).toBe(true)
        expect(items[1]?.find('[data-item="restore-picture"]').exists()).toBe(false)
        expect(items[1]?.get('[data-part="picture-version-state"]').text()).toBe('Shown now')
        expect(api.fetchPictureVersion).toHaveBeenCalledWith('newer')
        expect(api.fetchPictureVersion).toHaveBeenCalledWith('older')
    })

    it('restores a picture, tells the owner and loads the list again', async () => {
        api.listPictureVersions.mockResolvedValue({ items: [newer, older], total: 2 })
        api.restorePictureVersion.mockResolvedValue(undefined)
        const wrapper = mountList()
        await flushPromises()
        api.listPictureVersions.mockResolvedValue({
            items: [{ ...older, id: 'kept-by-restore', isCurrent: false }, newer, older],
            total: 3,
        })

        await wrapper.get('[data-item="restore-picture"]').trigger('click')
        await flushPromises()

        expect(api.restorePictureVersion).toHaveBeenCalledWith('album', 'album-1', 'newer')
        expect(wrapper.emitted('restored')).toHaveLength(1)
        expect(wrapper.findAll('[data-part="picture-version"]')).toHaveLength(3)
        expect(wrapper.get('[data-part="alert"]').text()).toContain('The picture was restored.')
    })

    it.each([
        ['picture.version_not_found', 'This picture is no longer kept.'],
        ['picture.version_damaged', 'The kept copy of this picture is damaged'],
        ['picture.backup_failed', 'Nothing was restored'],
        ['album.not_found', 'no longer in the library'],
        ['service.unavailable', 'The picture could not be restored.'],
    ])('names the failure %s of a restore', async (code, message) => {
        api.listPictureVersions.mockResolvedValue({ items: [newer], total: 1 })
        api.restorePictureVersion.mockRejectedValue(problem(code))
        const wrapper = mountList()
        await flushPromises()

        await wrapper.get('[data-item="restore-picture"]').trigger('click')
        await flushPromises()

        expect(wrapper.emitted('restored')).toBeUndefined()
        expect(wrapper.get('[data-part="alert"]').text()).toContain(message)
        expect(wrapper.get('[data-item="restore-picture"]').attributes('disabled')).toBeUndefined()
    })

    it('loads further pages and again after a new replacement', async () => {
        api.listPictureVersions.mockResolvedValueOnce({ items: [newer], total: 2 })
        api.listPictureVersions.mockResolvedValueOnce({ items: [older], total: 2 })
        const wrapper = mountList()
        await flushPromises()

        await wrapper.get('[data-item="more-picture-versions"]').trigger('click')
        await flushPromises()

        expect(api.listPictureVersions).toHaveBeenLastCalledWith('album', 'album-1', 1, 12)
        expect(wrapper.findAll('[data-part="picture-version"]')).toHaveLength(2)
        expect(wrapper.find('[data-item="more-picture-versions"]').exists()).toBe(false)

        api.listPictureVersions.mockResolvedValue({ items: [older], total: 1 })
        await wrapper.setProps({ reloadKey: 1 })
        await flushPromises()

        expect(api.listPictureVersions).toHaveBeenLastCalledWith('album', 'album-1', 0, 12)
        expect(wrapper.findAll('[data-part="picture-version"]')).toHaveLength(1)
        expect(URL.revokeObjectURL).toHaveBeenCalled()
    })

    it('says when the list cannot be loaded and loads nothing while inactive', async () => {
        api.listPictureVersions.mockRejectedValue(new Error('offline'))
        const wrapper = mountList()
        await flushPromises()

        expect(wrapper.get('[data-part="picture-versions"]').attributes('data-state')).toBe('error')
        expect(wrapper.get('[data-part="alert"]').text()).toContain(
            'The replaced pictures could not be loaded.',
        )

        api.listPictureVersions.mockClear()
        await wrapper.setProps({ active: false })
        await flushPromises()

        expect(api.listPictureVersions).not.toHaveBeenCalled()
        expect(wrapper.find('[data-part="picture-versions"]').exists()).toBe(false)
    })
})
