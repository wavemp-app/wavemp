import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { TrackSplit } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { useTrackMergesStore } from '@/stores/trackMerges'
import TrackSplitDialog from '../TrackSplitDialog.vue'

function split(chosen: readonly string[], baseName = 'Song (Video)'): TrackSplit {
    return {
        track: { trackId: 'song', title: 'Song', stays: true },
        newTrackId: null,
        baseName,
        proposedBaseName: baseName,
        files: [
            {
                id: 'mp3',
                kind: 'Audio',
                relativePath: 'Band/Song.mp3',
                movesToNewTrack: chosen.includes('mp3'),
                newRelativePath: chosen.includes('mp3') ? `Band/${baseName}.mp3` : 'Band/Song.mp3',
                sizeBytes: 3000,
            },
            {
                id: 'mkv',
                kind: 'Video',
                relativePath: 'Band/Song.mkv',
                movesToNewTrack: chosen.includes('mkv'),
                newRelativePath: chosen.includes('mkv') ? `Band/${baseName}.mkv` : 'Band/Song.mkv',
                sizeBytes: 9000,
            },
        ],
    }
}

async function mountDialog() {
    const wrapper = mount(TrackSplitDialog, {
        props: { trackId: 'song', title: 'Song', open: false },
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

describe('TrackSplitDialog', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        vi.useFakeTimers()
    })

    afterEach(() => {
        vi.useRealTimers()
    })

    it('splits the chosen video off under the proposed name', async () => {
        const store = useTrackMergesStore()
        const preview = vi.spyOn(store, 'previewSplit').mockImplementation(async (_, request) => ({
            status: 'done',
            split: split(request.fileIds),
        }))
        const confirm = vi
            .spyOn(store, 'split')
            .mockResolvedValue({ status: 'done', split: { ...split(['mkv']), newTrackId: 'new' } })
        const wrapper = await mountDialog()

        expect(preview).toHaveBeenCalledWith('song', { fileIds: [], baseName: null })
        expect(
            wrapper.get('[data-item="confirm-split-track"]').attributes('disabled'),
        ).toBeDefined()

        await wrapper.findAll('[data-part="split-file"] input')[1]!.setValue(true)
        await flushPromises()

        expect(preview).toHaveBeenLastCalledWith('song', { fileIds: ['mkv'], baseName: null })
        expect(
            wrapper
                .findAll('[data-part="split-file"]')
                .map((file) => file.attributes('data-state')),
        ).toEqual(['stays', 'moves'])
        expect(wrapper.get('[data-part="split-file-target"]').text()).toBe(
            'Becomes Band/Song (Video).mkv',
        )
        expect(wrapper.get('[data-field="base-name"] input').attributes('placeholder')).toBe(
            'Song (Video)',
        )

        await wrapper.get('[data-item="confirm-split-track"]').trigger('click')
        await flushPromises()

        expect(confirm).toHaveBeenCalledWith('song', { fileIds: ['mkv'], baseName: null })
        expect(wrapper.emitted('split')).toEqual([['new']])
        wrapper.unmount()
    })

    it('shows at the name why it cannot be used', async () => {
        const store = useTrackMergesStore()
        const preview = vi
            .spyOn(store, 'previewSplit')
            .mockResolvedValueOnce({ status: 'done', split: split([]) })
            .mockResolvedValueOnce({ status: 'done', split: split(['mkv']) })
            .mockResolvedValue({ status: 'nameTaken' })
        const wrapper = await mountDialog()
        await wrapper.findAll('[data-part="split-file"] input')[1]!.setValue(true)
        await flushPromises()

        await wrapper.get('[data-field="base-name"] input').setValue('Taken')
        await vi.advanceTimersByTimeAsync(300)
        await flushPromises()

        expect(preview).toHaveBeenLastCalledWith('song', { fileIds: ['mkv'], baseName: 'Taken' })
        expect(wrapper.get('[data-field="base-name"] [data-part="field-error"]').text()).toContain(
            'already has this name',
        )
        expect(wrapper.get('[data-part="dialog"]').attributes('data-state')).toBe('invalid')
        expect(
            wrapper.get('[data-item="confirm-split-track"]').attributes('disabled'),
        ).toBeDefined()
        wrapper.unmount()
    })
})
