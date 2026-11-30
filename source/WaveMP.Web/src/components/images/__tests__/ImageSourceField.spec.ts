import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createWaveMpI18n } from '@/i18n'

const download = vi.hoisted(() => ({ downloadImage: vi.fn() }))

vi.mock('@/images/imageDownloadApi', () => download)

const { default: ImageSourceField } = await import('../ImageSourceField.vue')

const picture = new File(['x'], 'cover.png', { type: 'image/png' })
const loaded = new File(['y'], 'loaded.jpg', { type: 'image/jpeg' })

function mountField(props: Record<string, unknown> = {}) {
    return mount(ImageSourceField, {
        props,
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
}

type Wrapper = ReturnType<typeof mountField>

function zone(wrapper: Wrapper) {
    return wrapper.get('[data-part="image-source"]')
}

function transfer(files: File[], data: Record<string, string> = {}) {
    return { files, getData: (format: string) => data[format] ?? '' }
}

describe('ImageSourceField', () => {
    beforeEach(() => {
        download.downloadImage.mockReset()
        download.downloadImage.mockResolvedValue(loaded)
    })

    it('offers a file, drops, pastes and an address', () => {
        const wrapper = mountField()

        expect(zone(wrapper).attributes('data-state')).toBe('idle')
        expect(zone(wrapper).attributes('role')).toBe('group')
        expect(zone(wrapper).attributes('tabindex')).toBe('0')
        expect(wrapper.get('[data-field="drop-hint"]').text()).toBe(
            'Drop a picture here or paste it',
        )
        expect(wrapper.get('[data-item="choose-file"]').text()).toContain('Choose picture')
        expect(wrapper.get('input[type="file"]').attributes('accept')).toBe(
            'image/jpeg,image/png,image/webp',
        )
        expect(wrapper.get('[data-part="image-url"] input').attributes('type')).toBe('url')
        expect(wrapper.get('[data-item="load-image"]').attributes('disabled')).toBeDefined()
        wrapper.unmount()
    })

    it('emits a chosen file', async () => {
        const wrapper = mountField()
        const input = wrapper.get('input[type="file"]')
        Object.defineProperty(input.element, 'files', { value: [picture], configurable: true })

        await input.trigger('change')

        expect(wrapper.emitted('choose')).toEqual([[picture]])
        wrapper.unmount()
    })

    it('shows where to drop while something is dragged over it and takes a dropped file', async () => {
        const wrapper = mountField()

        await zone(wrapper).trigger('dragover', { dataTransfer: { dropEffect: 'none' } })
        expect(zone(wrapper).attributes('data-state')).toBe('dragging')
        await zone(wrapper).trigger('drop', { dataTransfer: transfer([picture]) })

        expect(zone(wrapper).attributes('data-state')).toBe('idle')
        expect(wrapper.emitted('choose')).toEqual([[picture]])
        expect(download.downloadImage).not.toHaveBeenCalled()
        wrapper.unmount()
    })

    it('lets the server load the picture of another tab, for the playlist it is chosen for', async () => {
        let finish: (file: File) => void = () => {}
        download.downloadImage.mockReturnValue(
            new Promise<File>((resolve) => {
                finish = resolve
            }),
        )
        const wrapper = mountField({ playlistId: 'mix' })

        await zone(wrapper).trigger('drop', {
            dataTransfer: transfer([], { 'text/uri-list': 'https://example.org/band.png' }),
        })
        expect(zone(wrapper).attributes('data-state')).toBe('loading')
        expect(zone(wrapper).attributes('aria-busy')).toBe('true')
        expect(wrapper.find('[data-part="progress"]').exists()).toBe(true)
        expect(wrapper.get('[data-item="choose-file"]').attributes('disabled')).toBeDefined()
        finish(loaded)
        await flushPromises()

        expect(download.downloadImage).toHaveBeenCalledWith('https://example.org/band.png', 'mix')
        expect(wrapper.emitted('choose')).toEqual([[loaded]])
        expect(zone(wrapper).attributes('data-state')).toBe('idle')
        wrapper.unmount()
    })

    it('shows one general message whatever went wrong with an address', async () => {
        download.downloadImage.mockRejectedValue({
            responseStatusCode: 422,
            code: 'image.not_loaded',
        })
        const wrapper = mountField()

        await zone(wrapper).trigger('drop', {
            dataTransfer: transfer([], { 'text/plain': 'https://example.org/missing.png' }),
        })
        await flushPromises()

        expect(wrapper.get('[data-part="alert"][data-state="error"]').text()).toBe(
            'The picture could not be loaded. Check the address, or save the picture and choose the file.',
        )
        expect(wrapper.emitted('choose')).toBeUndefined()

        // A drop without a picture or address says the same and asks the server nothing.
        download.downloadImage.mockClear()
        await zone(wrapper).trigger('drop', {
            dataTransfer: transfer([], { 'text/plain': 'hello' }),
        })
        expect(download.downloadImage).not.toHaveBeenCalled()
        expect(wrapper.find('[data-part="alert"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('takes pasted picture data and a pasted address', async () => {
        const wrapper = mountField()

        await zone(wrapper).trigger('paste', { clipboardData: transfer([picture]) })
        await zone(wrapper).trigger('paste', {
            clipboardData: transfer([], { 'text/plain': 'https://example.org/pasted.webp' }),
        })
        await flushPromises()

        expect(download.downloadImage).toHaveBeenCalledWith('https://example.org/pasted.webp', null)
        expect(wrapper.emitted('choose')).toEqual([[picture], [loaded]])
        wrapper.unmount()
    })

    it('leaves a pasted address to the field of the address, but takes pasted picture data there', async () => {
        const wrapper = mountField()
        const input = wrapper.get('[data-part="image-url"] input')

        await input.trigger('paste', {
            clipboardData: transfer([], { 'text/plain': 'https://example.org/typed.png' }),
        })
        expect(download.downloadImage).not.toHaveBeenCalled()
        await input.trigger('paste', { clipboardData: transfer([picture]) })

        expect(wrapper.emitted('choose')).toEqual([[picture]])
        wrapper.unmount()
    })

    it('loads a typed address with the button and with Enter', async () => {
        const wrapper = mountField()
        const input = wrapper.get('[data-part="image-url"] input')

        await input.setValue('https://example.org/typed.png')
        await wrapper.get('[data-item="load-image"]').trigger('click')
        await flushPromises()
        expect((input.element as HTMLInputElement).value).toBe('')
        await input.setValue('http://192.168.1.5/front.jpg')
        await input.trigger('keydown', { key: 'Enter' })
        await flushPromises()

        expect(download.downloadImage.mock.calls).toEqual([
            ['https://example.org/typed.png', null],
            ['http://192.168.1.5/front.jpg', null],
        ])
        expect(wrapper.emitted('choose')).toEqual([[loaded], [loaded]])
        wrapper.unmount()
    })

    it('keeps an address that is no http or https address and says so', async () => {
        const wrapper = mountField()
        const input = wrapper.get('[data-part="image-url"] input')

        await input.setValue('file:///etc/passwd')
        await wrapper.get('[data-item="load-image"]').trigger('click')
        await flushPromises()

        expect(download.downloadImage).not.toHaveBeenCalled()
        expect((input.element as HTMLInputElement).value).toBe('file:///etc/passwd')
        expect(wrapper.find('[data-part="alert"][data-state="error"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('takes nothing while it is disabled', async () => {
        const wrapper = mountField({ disabled: true })

        await zone(wrapper).trigger('dragover', { dataTransfer: { dropEffect: 'none' } })
        await zone(wrapper).trigger('drop', { dataTransfer: transfer([picture]) })
        await zone(wrapper).trigger('paste', { clipboardData: transfer([picture]) })

        expect(zone(wrapper).attributes('aria-disabled')).toBe('true')
        expect(zone(wrapper).attributes('data-state')).toBe('idle')
        expect(wrapper.emitted('choose')).toBeUndefined()
        wrapper.unmount()
    })
})
