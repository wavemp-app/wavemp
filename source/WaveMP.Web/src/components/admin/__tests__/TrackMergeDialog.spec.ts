import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { TrackMerge } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { useTrackMergesStore } from '@/stores/trackMerges'
import TrackMergeDialog from '../TrackMergeDialog.vue'

const merge: TrackMerge = {
    trackId: 'video',
    kind: 'AudioAndVideo',
    tracks: [
        { trackId: 'video', title: 'Song', artistName: 'Band', stays: true },
        { trackId: 'audio', title: 'Song', artistName: 'Band', stays: false },
    ],
    directoryPath: 'Band/Videos',
    baseName: 'Clip',
    files: [
        {
            id: 'mkv',
            trackId: 'video',
            kind: 'Video',
            relativePath: 'Band/Videos/Clip.mkv',
            newRelativePath: 'Band/Videos/Clip.mkv',
            action: 'Keep',
            sizeBytes: 9000,
            tagCount: 2,
        },
        {
            id: 'flac',
            trackId: 'audio',
            kind: 'Audio',
            relativePath: 'Band/Album/Song.flac',
            newRelativePath: 'Band/Videos/Clip.flac',
            action: 'Move',
            sizeBytes: 5000,
            bitrate: 900_000,
            tagCount: 6,
        },
        {
            id: 'mp3',
            trackId: 'audio',
            kind: 'Audio',
            relativePath: 'Band/Album/Song.mp3',
            newRelativePath: null,
            action: 'Trash',
            sizeBytes: 3000,
            bitrate: 128_000,
            tagCount: 6,
        },
    ],
    audioFileId: 'flac',
    videoFileId: 'mkv',
    proposedAudioFileId: 'flac',
    proposedVideoFileId: 'mkv',
    movedPlayCount: 4,
    movedRatingCount: 1,
    movedPlaylistEntryCount: 0,
    movedFavoriteCount: 0,
}

async function mountDialog() {
    const wrapper = mount(TrackMergeDialog, {
        props: { trackIds: ['audio', 'video'], open: false },
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

describe('TrackMergeDialog', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
    })

    it('shows what the merge does and merges after the confirmation', async () => {
        const store = useTrackMergesStore()
        const preview = vi.spyOn(store, 'previewMerge').mockResolvedValue({ status: 'done', merge })
        const confirm = vi.spyOn(store, 'merge').mockResolvedValue({ status: 'done', merge })
        const wrapper = await mountDialog()

        expect(preview).toHaveBeenCalledWith({
            trackIds: ['audio', 'video'],
            audioFileId: null,
            videoFileId: null,
        })
        expect(wrapper.get('[data-part="dialog"]').attributes('data-state')).toBe('audio-and-video')
        expect(
            wrapper
                .findAll('[data-part="merge-song"]')
                .map((song) => song.attributes('data-state')),
        ).toEqual(['stays', 'merged'])
        expect(
            wrapper
                .findAll('[data-part="merge-file"]')
                .map((file) => file.attributes('data-state')),
        ).toEqual(['keep', 'move', 'trash'])
        expect(wrapper.get('[data-part="merge-file-target"]').text()).toBe(
            'Becomes Band/Videos/Clip.flac',
        )
        expect(
            wrapper.findAll('[data-part="merge-data-item"]').map((entry) => entry.text()),
        ).toEqual(['Plays: 4', 'Ratings: 1'])
        expect(wrapper.find('[data-part="file-choices"][data-item="video"]').exists()).toBe(false)
        const audio = wrapper.findAll(
            '[data-part="file-choices"][data-item="audio"] [role="radio"]',
        )
        expect(audio.map((choice) => choice.attributes('aria-checked'))).toEqual(['true', 'false'])
        expect(audio[0]!.attributes('data-state')).toBe('proposed')

        await wrapper.get('[data-item="confirm-merge-tracks"]').trigger('click')
        await flushPromises()

        expect(confirm).toHaveBeenCalledTimes(1)
        expect(wrapper.emitted('merged')).toEqual([['video']])
        expect(wrapper.emitted('update:open')?.at(-1)).toEqual([false])
        wrapper.unmount()
    })

    it('asks the server again when the admin chooses another audio file', async () => {
        const store = useTrackMergesStore()
        const preview = vi.spyOn(store, 'previewMerge').mockResolvedValue({ status: 'done', merge })
        const wrapper = await mountDialog()

        await wrapper
            .findAll('[data-part="file-choices"][data-item="audio"] [role="radio"]')[1]!
            .trigger('click')
        await flushPromises()

        expect(preview).toHaveBeenLastCalledWith({
            trackIds: ['audio', 'video'],
            audioFileId: 'mp3',
            videoFileId: null,
        })
        wrapper.unmount()
    })

    it('does not ask again when the page passes the same songs anew', async () => {
        const store = useTrackMergesStore()
        const preview = vi.spyOn(store, 'previewMerge').mockResolvedValue({ status: 'done', merge })
        const wrapper = await mountDialog()

        await wrapper.setProps({ trackIds: ['audio', 'video'] })
        await flushPromises()

        expect(preview).toHaveBeenCalledTimes(1)
        wrapper.unmount()
    })

    it('offers no merge when the songs cannot be merged', async () => {
        const store = useTrackMergesStore()
        vi.spyOn(store, 'previewMerge').mockResolvedValue({ status: 'sourcesDiffer' })
        const wrapper = await mountDialog()

        expect(wrapper.get('[data-part="alert"]').text()).toContain('different media folders')
        expect(
            wrapper.get('[data-item="confirm-merge-tracks"]').attributes('disabled'),
        ).toBeDefined()
        wrapper.unmount()
    })
})
