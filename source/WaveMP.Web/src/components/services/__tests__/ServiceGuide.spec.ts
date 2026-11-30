import { afterEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createWaveMpI18n } from '@/i18n'
import ServiceGuide from '../ServiceGuide.vue'
import { serviceKeyPresentation } from '@/serviceKeys/presentation'

const callback = 'https://music.example/settings/scrobbling/last-fm'

function mountGuide(values: Record<string, string> = { 'last-fm-callback': callback }) {
    return mount(ServiceGuide, {
        props: { steps: serviceKeyPresentation('LastFm').steps, values },
        global: { plugins: [createWaveMpI18n('en')] },
    })
}

function stubClipboard(writeText: (text: string) => Promise<void>) {
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true })
}

describe('ServiceGuide', () => {
    afterEach(() => {
        Reflect.deleteProperty(navigator, 'clipboard')
    })

    it('lists the steps in their order with the title of the guide', () => {
        const wrapper = mountGuide()

        expect(wrapper.get('[data-part="disclosure-summary"]').text()).toBe('How to get the key')
        const steps = wrapper.findAll('[data-part="guide-step"]')
        expect(steps[0]!.text()).toContain('open the page that creates an API account')
        expect(steps[2]!.get('[data-part="guide-value"]').attributes('data-field')).toBe(
            'last-fm-callback',
        )
    })

    it('copies a value of this server and says so', async () => {
        const writeText = vi.fn().mockResolvedValue(undefined)
        stubClipboard(writeText)
        const wrapper = mountGuide()

        await wrapper.get('button[data-item="copy"]').trigger('click')
        await flushPromises()

        expect(writeText).toHaveBeenCalledWith(callback)
        const value = wrapper.get('[data-part="guide-value"]')
        expect(value.attributes('data-state')).toBe('copied')
        expect(value.get('[role="status"]').text()).toBe('Copied.')
        expect(wrapper.get('button[data-item="copy"]').text()).toBe('Copy Callback URL')
    })

    it('keeps the value visible when the browser does not allow copying', async () => {
        stubClipboard(() => Promise.reject(new Error('insecure context')))
        const wrapper = mountGuide()

        await wrapper.get('button[data-item="copy"]').trigger('click')
        await flushPromises()

        const value = wrapper.get('[data-part="guide-value"]')
        expect(value.attributes('data-state')).toBe('failed')
        expect(value.get('[data-part="guide-value-text"]').text()).toBe(callback)
        expect(value.get('[role="status"]').text()).toContain('copy it by hand')
    })

    it('leaves out a value it does not know', () => {
        const wrapper = mountGuide({})

        expect(wrapper.find('[data-part="guide-value"]').exists()).toBe(false)
        expect(wrapper.findAll('[data-part="guide-step"]')).toHaveLength(5)
    })
})
