import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { TrackDeletion } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { useTrackDeletionsStore } from '@/stores/trackDeletions'
import TrackDeleteDialog from '../TrackDeleteDialog.vue'

const wholeSong: TrackDeletion = {
    trackId: 'song',
    deletesSong: true,
    files: [
        { id: 'jpg', relativePath: 'Band/Song.jpg', kind: 'Image', sizeBytes: 1024 },
        { id: 'mp3', relativePath: 'Band/Song.mp3', kind: 'Audio', sizeBytes: 3072 },
    ],
    totalSizeBytes: 4096,
    remainingFileCount: 0,
    playCount: 12,
    ratingCount: 2,
    playlistEntryCount: 0,
    favoriteCount: 1,
}

const oneFile: TrackDeletion = {
    ...wholeSong,
    deletesSong: false,
    files: [wholeSong.files[1]!],
    totalSizeBytes: 3072,
    remainingFileCount: 2,
    playCount: 0,
    ratingCount: 0,
    favoriteCount: 0,
}

async function mountDialog(fileIds: readonly string[] = []) {
    const wrapper = mount(TrackDeleteDialog, {
        props: { trackId: 'song', title: 'Song', fileIds, open: false },
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

describe('TrackDeleteDialog', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
    })

    it('shows the files and the data that go with the whole song, then deletes it', async () => {
        const store = useTrackDeletionsStore()
        const preview = vi
            .spyOn(store, 'preview')
            .mockResolvedValue({ status: 'done', deletion: wholeSong })
        const remove = vi
            .spyOn(store, 'remove')
            .mockResolvedValue({ status: 'done', deletion: wholeSong })
        const wrapper = await mountDialog()

        expect(preview).toHaveBeenCalledWith('song', [])
        expect(wrapper.get('[data-part="dialog"]').attributes('data-state')).toBe('deletes-song')
        expect(wrapper.get('[data-part="dialog-title"]').text()).toBe('Delete song')
        expect(
            wrapper
                .findAll('[data-part="deletion-file"] [data-part="file-path"]')
                .map((path) => path.text()),
        ).toEqual(['Band/Song.jpg', 'Band/Song.mp3'])
        expect(wrapper.get('[data-part="deletion-total"]').text()).toBe(
            'Files: 2, total size: 4.1 kB',
        )
        expect(
            wrapper.findAll('[data-part="deletion-data-item"]').map((entry) => entry.text()),
        ).toEqual(['Plays: 12', 'Ratings: 2', 'Favorites: 1'])

        await wrapper.get('[data-item="confirm-delete-track"]').trigger('click')
        await flushPromises()

        expect(remove).toHaveBeenCalledWith('song', [])
        expect(wrapper.emitted('deleted')).toEqual([[true]])
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
        wrapper.unmount()
    })

    it('deletes a single file of a song that stays', async () => {
        const store = useTrackDeletionsStore()
        vi.spyOn(store, 'preview').mockResolvedValue({ status: 'done', deletion: oneFile })
        vi.spyOn(store, 'remove').mockResolvedValue({ status: 'done', deletion: oneFile })
        const wrapper = await mountDialog(['mp3'])

        expect(wrapper.get('[data-part="dialog"]').attributes('data-state')).toBe('keeps-song')
        expect(wrapper.get('[data-part="dialog-title"]').text()).toBe('Delete files')
        expect(wrapper.get('[data-part="deletion-text"]').text()).toContain(
            'Files the song keeps: 2.',
        )
        expect(wrapper.find('[data-part="deletion-data"]').exists()).toBe(false)

        await wrapper.get('[data-item="confirm-delete-track"]').trigger('click')
        await flushPromises()

        expect(wrapper.emitted('deleted')).toEqual([[false]])
        wrapper.unmount()
    })

    it('keeps the dialog open with the reason when nothing could be deleted', async () => {
        const store = useTrackDeletionsStore()
        vi.spyOn(store, 'preview').mockResolvedValue({ status: 'done', deletion: wholeSong })
        vi.spyOn(store, 'remove').mockResolvedValue({ status: 'sourceUnavailable' })
        const wrapper = await mountDialog()

        await wrapper.get('[data-item="confirm-delete-track"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="alert"]').text()).toContain('is not available right now')
        expect(wrapper.emitted('deleted')).toBeUndefined()
        wrapper.unmount()
    })

    it('offers no deletion when the preview fails', async () => {
        const store = useTrackDeletionsStore()
        vi.spyOn(store, 'preview').mockResolvedValue({ status: 'notFound' })
        const wrapper = await mountDialog()

        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The song is no longer in the library.',
        )
        expect(
            wrapper.get('[data-item="confirm-delete-track"]').attributes('disabled'),
        ).toBeDefined()
        wrapper.unmount()
    })
})
