import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import type { SearchServiceSettings } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    getSearchServiceSettings: vi.fn(),
    updateSearchServiceSettings: vi.fn(),
}))

vi.mock('@/searchLinks/api', () => api)

const SearchServiceSettingsForm = (await import('../SearchServiceSettingsForm.vue')).default

const settings: SearchServiceSettings = {
    services: [
        { service: 'YouTube', hidden: false },
        { service: 'Spotify', hidden: true },
        {
            service: 'Custom',
            name: 'Record Shop',
            urlTemplate: 'https://shop.example/?q={query}',
            hidden: false,
        },
    ],
}

async function mountForm(locale: 'en' | 'de' = 'en') {
    const wrapper = mount(SearchServiceSettingsForm, {
        global: { plugins: [createWaveMpI18n(locale)] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountForm>>

function items(wrapper: Wrapper) {
    return wrapper.findAll('[data-part="search-service-item"]')
}

function item(wrapper: Wrapper, token: string) {
    return wrapper.get(`[data-part="search-service-item"][data-item="${token}"]`)
}

async function submit(wrapper: Wrapper) {
    await wrapper.get('form').trigger('submit')
    await flushPromises()
}

describe('SearchServiceSettingsForm', () => {
    beforeEach(() => {
        api.getSearchServiceSettings.mockReset().mockResolvedValue(settings)
        api.updateSearchServiceSettings
            .mockReset()
            .mockImplementation((changes) => Promise.resolve(changes))
    })

    it('shows the services in their order with the brand names and the own service', async () => {
        const wrapper = await mountForm()

        expect(items(wrapper).map((entry) => entry.attributes('data-item'))).toEqual([
            'youtube',
            'spotify',
            'custom-1',
        ])
        expect(items(wrapper).map((entry) => entry.attributes('data-state'))).toEqual([
            'shown',
            'hidden',
            'shown custom',
        ])
        expect(
            item(wrapper, 'spotify').get('[data-field="shown"] [data-part="label"]').text(),
        ).toBe('Spotify')
        expect(
            (
                item(wrapper, 'custom-1').get('[data-field="url-template"] input')
                    .element as HTMLInputElement
            ).value,
        ).toBe('https://shop.example/?q={query}')
        expect(wrapper.text()).toContain('{query} stands for artist and title.')
        wrapper.unmount()
    })

    it('saves the new order, the shown services and an added own service', async () => {
        const wrapper = await mountForm()

        await item(wrapper, 'spotify').get('[data-field="shown"] input').setValue(true)
        await item(wrapper, 'spotify').get('[data-item="move-up"]').trigger('click')
        await item(wrapper, 'youtube').get('[data-field="shown"] input').setValue(false)
        await wrapper.get('[data-item="add-search-service"]').trigger('click')
        await item(wrapper, 'custom-2').get('[data-field="name"] input').setValue('Videos')
        await item(wrapper, 'custom-2')
            .get('[data-field="url-template"] input')
            .setValue('https://videos.example/{query}')
        await submit(wrapper)

        expect(api.updateSearchServiceSettings).toHaveBeenCalledWith({
            services: [
                { service: 'Spotify', hidden: false },
                { service: 'YouTube', hidden: true },
                {
                    service: 'Custom',
                    name: 'Record Shop',
                    urlTemplate: 'https://shop.example/?q={query}',
                    hidden: false,
                },
                {
                    service: 'Custom',
                    name: 'Videos',
                    urlTemplate: 'https://videos.example/{query}',
                    hidden: false,
                },
            ],
        })
        expect(wrapper.text()).toContain('The services have been saved.')
        wrapper.unmount()
    })

    it('removes an own service and keeps the first and last from moving out', async () => {
        const wrapper = await mountForm()

        expect(
            item(wrapper, 'youtube').get('[data-item="move-up"]').attributes('disabled'),
        ).toBeDefined()
        expect(
            item(wrapper, 'custom-1').get('[data-item="move-down"]').attributes('disabled'),
        ).toBeDefined()
        expect(item(wrapper, 'youtube').find('[data-item="remove"]').exists()).toBe(false)
        await item(wrapper, 'custom-1').get('[data-item="remove"]').trigger('click')
        await submit(wrapper)

        expect(api.updateSearchServiceSettings).toHaveBeenCalledWith({
            services: [
                { service: 'YouTube', hidden: false },
                { service: 'Spotify', hidden: true },
            ],
        })
        wrapper.unmount()
    })

    it('shows the errors of the server at the fields of the entry they name', async () => {
        api.updateSearchServiceSettings.mockRejectedValue({
            status: 400,
            code: 'request.invalid',
            errors: [
                { field: 'services[2].urlTemplate', code: 'invalid_format' },
                { field: 'services[2].name', code: 'max_length', max: 100 },
            ],
        })
        const wrapper = await mountForm()

        await submit(wrapper)

        const custom = item(wrapper, 'custom-1')
        expect(custom.attributes('data-state')).toContain('invalid')
        expect(custom.get('[data-field="url-template"] [data-part="field-error"]').text()).toBe(
            'Enter a complete http or https address that contains {query}.',
        )
        expect(custom.get('[data-field="name"] [data-part="field-error"]').text()).toContain('100')
        expect(wrapper.text()).not.toContain('could not be saved')
        wrapper.unmount()
    })

    it.each([
        ['required', 'This field is required.', 'Dieses Feld ist erforderlich.'],
        [
            'whitespace',
            'The address must not contain spaces or line breaks.',
            'Die Adresse darf keine Leerzeichen oder Zeilenumbrüche enthalten.',
        ],
        [
            'control_characters',
            'The address contains invisible characters.',
            'Die Adresse enthält unsichtbare Zeichen.',
        ],
        [
            'query_missing',
            'The address needs the placeholder {query}.',
            'Die Adresse braucht den Platzhalter {query}.',
        ],
        [
            'query_in_host',
            '{query} must come after the name of the server, in the path or the query.',
            '{query} muss nach dem Namen des Servers stehen, im Pfad oder in der Abfrage.',
        ],
        [
            'invalid_format',
            'Enter a complete http or https address that contains {query}.',
            'Gib eine vollständige http- oder https-Adresse an, die {query} enthält.',
        ],
    ] as const)(
        'explains the code %s of an address in English and German',
        async (code, en, de) => {
            api.updateSearchServiceSettings.mockRejectedValue({
                status: 400,
                code: 'request.invalid',
                errors: [{ field: 'services[2].urlTemplate', code }],
            })

            for (const [locale, text] of [
                ['en', en],
                ['de', de],
            ] as const) {
                const wrapper = await mountForm(locale)
                await submit(wrapper)

                expect(
                    item(wrapper, 'custom-1')
                        .get('[data-field="url-template"] [data-part="field-error"]')
                        .text(),
                ).toBe(text)
                wrapper.unmount()
            }
        },
    )

    it('explains an address that is too long with its limit', async () => {
        api.updateSearchServiceSettings.mockRejectedValue({
            status: 400,
            code: 'request.invalid',
            errors: [{ field: 'services[2].urlTemplate', code: 'max_length', max: 2048 }],
        })
        const wrapper = await mountForm()

        await submit(wrapper)

        expect(
            item(wrapper, 'custom-1')
                .get('[data-field="url-template"] [data-part="field-error"]')
                .text(),
        ).toContain('2048')
        wrapper.unmount()
    })
})
