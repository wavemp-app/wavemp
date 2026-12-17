import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import ImportDropZone from '../ImportDropZone.vue'
import { createWaveMpI18n } from '@/i18n'

function mountZone(busy = false) {
    return mount(ImportDropZone, {
        props: { busy },
        global: { plugins: [createWaveMpI18n('en')] },
    })
}

function transfer(files: File[]): DataTransfer {
    return { types: ['Files'], files } as unknown as DataTransfer
}

describe('ImportDropZone', () => {
    it('takes dropped files and shows while they are dragged over it', async () => {
        const wrapper = mountZone()
        const zone = wrapper.get('[data-part="media-import-drop"]')
        const files = [new File(['a'], 'one.flac'), new File(['b'], 'two.mkv')]

        expect(zone.attributes('data-state')).toBe('idle')
        await zone.trigger('dragover', { dataTransfer: transfer(files) })
        expect(zone.attributes('data-state')).toBe('dragging')
        await zone.trigger('drop', { dataTransfer: transfer(files) })

        expect(zone.attributes('data-state')).toBe('idle')
        expect(wrapper.emitted('choose')).toEqual([[files]])
    })

    it('takes the files of the file selection and shows running uploads', async () => {
        const wrapper = mountZone(true)
        const input = wrapper.get('input[type="file"]')
        const files = [new File(['a'], 'one.flac')]
        Object.defineProperty(input.element, 'files', { value: files })

        await input.trigger('change')

        expect(input.attributes('multiple')).toBeDefined()
        expect(wrapper.get('[data-part="media-import-drop"]').attributes('data-state')).toBe('busy')
        expect(wrapper.get('[data-item="choose-files"]').text()).toContain('Choose files')
        expect(wrapper.emitted('choose')).toEqual([[files]])
    })
})
