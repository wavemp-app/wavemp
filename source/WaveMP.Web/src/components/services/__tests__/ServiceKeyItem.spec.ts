import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import type { ExternalService, ServiceKey } from '@/api/generated/models'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    getServiceKeys: vi.fn(),
    saveServiceKey: vi.fn(),
    deleteServiceKey: vi.fn(),
    testServiceKey: vi.fn(),
}))

vi.mock('@/serviceKeys/serviceKeyApi', () => api)

const { default: ServiceKeyItem } = await import('../ServiceKeyItem.vue')

const notSet: ServiceKey = {
    service: 'LastFm',
    status: 'NotSet',
    source: 'None',
    fields: [
        { field: 'ApiKey', isSet: false, maxLength: 64, environmentVariable: 'LASTFM_API_KEY' },
        {
            field: 'SharedSecret',
            isSet: false,
            maxLength: 64,
            environmentVariable: 'LASTFM_SHARED_SECRET',
        },
    ],
}

const saved: ServiceKey = {
    ...notSet,
    status: 'NotTested',
    source: 'Settings',
    fields: notSet.fields!.map((field) => ({ ...field, isSet: true })),
}

const fanartTv: ServiceKey = {
    service: 'FanartTv',
    status: 'Working',
    source: 'Settings',
    fields: [{ field: 'ApiKey', isSet: true, maxLength: 64 }],
    testedAt: new Date('2026-11-30T10:00:00Z'),
}

function mountItem(serviceKey: ServiceKey | undefined, service: ExternalService = 'LastFm') {
    return mount(ServiceKeyItem, {
        props: {
            service,
            serviceKey,
            values: { 'last-fm-callback': 'https://music.example/settings/scrobbling/last-fm' },
        },
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
}

type Wrapper = ReturnType<typeof mountItem>

function input(wrapper: Wrapper, field: string) {
    return wrapper.get(`[data-part="field"][data-field="${field}"] input`)
}

async function submit(wrapper: Wrapper) {
    await wrapper.get('form').trigger('submit')
    await flushPromises()
}

describe('ServiceKeyItem', () => {
    beforeEach(() => {
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('explains the service, shows its state and a guide with the official pages', () => {
        const wrapper = mountItem(notSet)

        const item = wrapper.get('[data-part="service-item"]')
        expect(item.attributes('data-item')).toBe('last-fm')
        expect(item.attributes('data-state')).toBe('not-set')
        expect(wrapper.get('[data-part="service-name"]').text()).toBe('Last.fm')
        expect(wrapper.get('[data-part="badge"]').text()).toBe('Not set')
        expect(wrapper.get('[data-field="enables"]').text()).toContain('connect its own Last.fm')
        expect(wrapper.get('[data-field="without"]').text()).toContain('cannot connect Last.fm')
        const guide = wrapper.get('details[data-part="disclosure"][data-item="guide"]')
        expect(guide.attributes('open')).toBeUndefined()
        const steps = guide.findAll('[data-part="guide-step"]')
        expect(steps).toHaveLength(5)
        expect(steps.map((step) => step.attributes('data-index'))).toEqual([
            '1',
            '2',
            '3',
            '4',
            '5',
        ])
        const create = guide.get('a[data-item="last-fm-create-account"]')
        expect(create.attributes('href')).toBe('https://www.last.fm/api/account/create')
        expect(create.attributes('target')).toBe('_blank')
        expect(create.attributes('rel')).toBe('noopener noreferrer')
        expect(guide.get('[data-part="guide-value-text"]').text()).toBe(
            'https://music.example/settings/scrobbling/last-fm',
        )
        expect(wrapper.get('button[data-item="test"]').attributes('disabled')).toBeDefined()
        expect(wrapper.find('button[data-item="remove"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('never shows a stored value, only that one is saved', () => {
        const wrapper = mountItem(saved)

        for (const field of ['api-key', 'shared-secret']) {
            const element = input(wrapper, field).element as HTMLInputElement
            expect(element.type).toBe('password')
            expect(element.value).toBe('')
            expect(element.placeholder).toBe('Saved')
            expect(element.autocomplete).toBe('new-password')
        }
        expect(wrapper.get('[data-part="badge"]').text()).toBe('Not tested')
        expect(wrapper.find('button[data-item="remove"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('asks for both values of Last.fm before the first save', async () => {
        const wrapper = mountItem(notSet)

        await input(wrapper, 'api-key').setValue('abc123')
        await submit(wrapper)

        expect(api.saveServiceKey).not.toHaveBeenCalled()
        expect(wrapper.get('[data-field="shared-secret"] [data-part="field-error"]').text()).toBe(
            'Please enter this value.',
        )
        wrapper.unmount()
    })

    it('checks the format before sending', async () => {
        const wrapper = mountItem(saved)

        await input(wrapper, 'api-key').setValue('not a key!')
        await submit(wrapper)

        expect(api.saveServiceKey).not.toHaveBeenCalled()
        expect(wrapper.get('[data-field="api-key"] [data-part="field-error"]').text()).toBe(
            'Enter 1 to 64 letters (A to Z) or digits.',
        )
        wrapper.unmount()
    })

    it('saves only the typed values, clears the fields and reports the new state', async () => {
        api.saveServiceKey.mockResolvedValue(saved)
        const wrapper = mountItem(saved)

        await input(wrapper, 'shared-secret').setValue('  Secret42  ')
        await submit(wrapper)

        expect(api.saveServiceKey).toHaveBeenCalledWith(
            'LastFm',
            { sharedSecret: 'Secret42' },
            'server',
        )
        expect((input(wrapper, 'shared-secret').element as HTMLInputElement).value).toBe('')
        expect(wrapper.emitted('changed')).toEqual([[saved]])
        expect(wrapper.get('[data-field="result"]').text()).toBe(
            'The key of Last.fm was saved. Select Test to check it.',
        )
        wrapper.unmount()
    })

    it('asks for a new value when nothing was typed', async () => {
        const wrapper = mountItem(saved)

        await submit(wrapper)

        expect(api.saveServiceKey).not.toHaveBeenCalled()
        expect(wrapper.get('[data-field="api-key"] [data-part="field-error"]').text()).toBe(
            'Enter a new key to replace the saved one.',
        )
        wrapper.unmount()
    })

    it('shows the validation errors of the server at their fields', async () => {
        api.saveServiceKey.mockRejectedValue({
            code: 'request.invalid',
            errors: [{ field: 'apiKey', code: 'invalid_value' }],
        })
        const wrapper = mountItem(saved)

        await input(wrapper, 'api-key').setValue('abc')
        await submit(wrapper)

        expect(wrapper.get('[data-field="api-key"] [data-part="field-error"]').text()).toBe(
            'This value is not valid.',
        )
        expect(wrapper.find('[data-field="result"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('tests the keys and shows a clear result', async () => {
        api.testServiceKey.mockResolvedValue({ ...fanartTv, status: 'Failed', failure: 'Rejected' })
        const wrapper = mountItem(fanartTv, 'FanartTv')
        expect(wrapper.get('[data-part="service-item"]').attributes('data-state')).toBe('working')
        expect(wrapper.get('[data-field="tested-at"]').text()).toContain('Tested')

        await wrapper.get('button[data-item="test"]').trigger('click')
        await flushPromises()

        expect(api.testServiceKey).toHaveBeenCalledWith('FanartTv', 'server')
        const result = wrapper.get('[data-field="result"]')
        expect(result.attributes('data-state')).toBe('error')
        expect(result.text()).toBe('fanart.tv did not accept the key. Check it and save it again.')
        expect(wrapper.emitted('changed')![0]![0]).toMatchObject({ failure: 'Rejected' })
        wrapper.unmount()
    })

    it('shows a working test as success', async () => {
        api.testServiceKey.mockResolvedValue(fanartTv)
        const wrapper = mountItem({ ...fanartTv, status: 'NotTested' }, 'FanartTv')

        await wrapper.get('button[data-item="test"]').trigger('click')
        await flushPromises()

        const result = wrapper.get('[data-field="result"]')
        expect(result.attributes('data-state')).toBe('success')
        expect(result.text()).toBe('fanart.tv accepted the key.')
        wrapper.unmount()
    })

    it('removes the keys and asks the page to load them again', async () => {
        api.deleteServiceKey.mockResolvedValue(undefined)
        const wrapper = mountItem(fanartTv, 'FanartTv')

        await wrapper.get('button[data-item="remove"]').trigger('click')
        await flushPromises()

        expect(api.deleteServiceKey).toHaveBeenCalledWith('FanartTv', 'server')
        expect(wrapper.emitted('removed')).toHaveLength(1)
        expect(wrapper.get('[data-field="result"]').text()).toBe(
            'The key of fanart.tv was removed.',
        )
        wrapper.unmount()
    })

    it('marks the item busy while it works', async () => {
        let finish!: (key: ServiceKey) => void
        api.testServiceKey.mockReturnValue(new Promise((resolve) => (finish = resolve)))
        const wrapper = mountItem(fanartTv, 'FanartTv')

        await wrapper.get('button[data-item="test"]').trigger('click')

        const item = wrapper.get('[data-part="service-item"]')
        expect(item.attributes('data-state')).toBe('working busy')
        expect(item.attributes('aria-busy')).toBe('true')
        expect(wrapper.get('button[data-item="save"]').attributes('disabled')).toBeDefined()
        finish(fanartTv)
        await flushPromises()
        expect(wrapper.get('[data-part="service-item"]').attributes('aria-busy')).toBeUndefined()
        wrapper.unmount()
    })

    it('locks keys of environment variables but still tests them', () => {
        const wrapper = mountItem({
            ...saved,
            status: 'Working',
            source: 'Environment',
        })

        expect(wrapper.get('[data-field="source"]').text()).toBe(
            'Set by LASTFM_API_KEY, LASTFM_SHARED_SECRET',
        )
        expect(input(wrapper, 'api-key').attributes('disabled')).toBeDefined()
        expect(wrapper.get('button[data-item="save"]').attributes('disabled')).toBeDefined()
        expect(wrapper.find('button[data-item="remove"]').exists()).toBe(false)
        expect(wrapper.get('button[data-item="test"]').attributes('disabled')).toBeUndefined()
        wrapper.unmount()
    })

    it('shows why a failed key failed', () => {
        const wrapper = mountItem({ ...saved, status: 'Failed', failure: 'Unreadable' })

        expect(wrapper.get('[data-part="service-item"]').attributes('data-state')).toBe(
            'failed unreadable',
        )
        expect(wrapper.get('[data-field="state-hint"]').text()).toContain('can no longer be read')
        wrapper.unmount()
    })

    it('saves the Spotify app of the profile and names the limits of Spotify', async () => {
        api.saveServiceKey.mockResolvedValue({
            service: 'Spotify',
            status: 'NotTested',
            source: 'Settings',
            fields: [
                { field: 'ClientId', isSet: true, maxLength: 64 },
                { field: 'ClientSecret', isSet: true, maxLength: 64 },
            ],
        })
        const wrapper = mount(ServiceKeyItem, {
            props: {
                service: 'Spotify',
                scope: 'profile',
                values: { 'spotify-redirect': 'https://music.example/settings/streaming/spotify' },
            },
            global: { plugins: [createWaveMpI18n('en')] },
            attachTo: document.body,
        })

        const limits = wrapper.findAll('[data-part="service-limit"]').map((limit) => limit.text())
        expect(limits).toHaveLength(2)
        expect(limits[0]).toContain('Premium')
        expect(limits[1]).toContain('5 Spotify accounts')
        expect(wrapper.get('[data-part="guide-value-text"]').text()).toBe(
            'https://music.example/settings/streaming/spotify',
        )
        await input(wrapper, 'client-id').setValue('abc123')
        await input(wrapper, 'client-secret').setValue('def456')
        await submit(wrapper)

        expect(api.saveServiceKey).toHaveBeenCalledWith(
            'Spotify',
            { clientId: 'abc123', clientSecret: 'def456' },
            'profile',
        )
        wrapper.unmount()
    })

    it('takes the private key of Apple Music as the whole .p8 file', async () => {
        const wrapper = mountItem(undefined, 'AppleMusic')

        const privateKey = wrapper.get('[data-field="private-key"] textarea')
        await input(wrapper, 'team-id').setValue('TEAM123456')
        await input(wrapper, 'key-id').setValue('KEY1234567')
        await privateKey.setValue('just the key')
        await submit(wrapper)

        expect(api.saveServiceKey).not.toHaveBeenCalled()
        expect(
            wrapper.get('[data-field="private-key"] [data-part="field-error"]').text(),
        ).toContain('.p8')

        const pem =
            '-----BEGIN PRIVATE KEY-----\nMIGTAgEAMBMGByqGSM49Ag==\n-----END PRIVATE KEY-----'
        await privateKey.setValue(`${pem}\n`)
        await submit(wrapper)

        expect(api.saveServiceKey).toHaveBeenCalledWith(
            'AppleMusic',
            { teamId: 'TEAM123456', keyId: 'KEY1234567', privateKey: pem },
            'server',
        )
        wrapper.unmount()
    })
})
