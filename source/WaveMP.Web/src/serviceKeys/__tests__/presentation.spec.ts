import { describe, expect, it } from 'vitest'
import { ProblemCodeObject, type ServiceKey } from '@/api/generated/models'
import { createWaveMpI18n } from '@/i18n'
import {
    environmentVariables,
    externalServices,
    isSetByEnvironment,
    serviceKeyErrorKey,
    serviceKeyFailure,
    serviceKeyPresentation,
    serviceKeyState,
    serviceKeyStateHintKey,
    serviceKeyStateKey,
    serviceKeyTestResultKey,
} from '../presentation'

function problem(code: string) {
    return { code, status: 409 }
}

const i18n = createWaveMpI18n('en').global

describe('presentation of the settings of services', () => {
    it('shows fanart.tv before Last.fm, each with its fields', () => {
        expect(externalServices).toEqual(['FanartTv', 'LastFm'])
        expect(serviceKeyPresentation('FanartTv').fields.map((field) => field.member)).toEqual([
            'apiKey',
        ])
        expect(serviceKeyPresentation('LastFm').fields.map((field) => field.member)).toEqual([
            'apiKey',
            'sharedSecret',
        ])
        expect(serviceKeyPresentation('LastFm').token).toBe('last-fm')
        expect(serviceKeyPresentation('FanartTv').token).toBe('fanart-tv')
    })

    it('has an explanation and a guide in English and German for every service', () => {
        for (const service of externalServices) {
            const presentation = serviceKeyPresentation(service)
            const keys = [
                presentation.nameKey,
                presentation.enablesKey,
                presentation.withoutKey,
                ...presentation.steps.flatMap((step) => [
                    step.textKey,
                    ...(step.link ? [step.link.labelKey] : []),
                    ...(step.value ? [step.value.labelKey] : []),
                ]),
                ...presentation.fields.map((field) => field.labelKey),
            ]
            for (const key of keys) {
                expect(i18n.te(key, 'en'), `en ${key}`).toBe(true)
                expect(i18n.te(key, 'de'), `de ${key}`).toBe(true)
            }
        }
    })

    it('links only to the official pages of the services over HTTPS', () => {
        const links = externalServices.flatMap((service) =>
            serviceKeyPresentation(service).steps.flatMap((step) => (step.link ? [step.link] : [])),
        )

        expect(links.map((link) => new URL(link.url).host)).toEqual([
            'fanart.tv',
            'www.last.fm',
            'www.last.fm',
        ])
        expect(links.every((link) => link.url.startsWith('https://'))).toBe(true)
    })

    it('asks for the callback address of this server in the guide of Last.fm', () => {
        expect(
            serviceKeyPresentation('LastFm').steps.some(
                (step) => step.value?.name === 'last-fm-callback',
            ),
        ).toBe(true)
    })

    it.each([
        [undefined, 'not-set', 'services.states.notSet', 'services.hints.notSet'],
        [{ status: 'NotSet' }, 'not-set', 'services.states.notSet', 'services.hints.notSet'],
        [
            { status: 'NotTested' },
            'not-tested',
            'services.states.notTested',
            'services.hints.notTested',
        ],
        [{ status: 'Working' }, 'working', 'services.states.working', 'services.hints.working'],
        [
            { status: 'Failed', failure: 'Rejected' },
            'failed',
            'services.states.failed',
            'services.hints.rejected',
        ],
        [
            { status: 'Failed', failure: 'Unavailable' },
            'failed',
            'services.states.failed',
            'services.hints.unavailable',
        ],
        [
            { status: 'Failed', failure: 'Unreadable' },
            'failed',
            'services.states.failed',
            'services.hints.unreadable',
        ],
    ] as const)('shows %o as %s', (key, state, stateKey, hintKey) => {
        const serviceKey = key as ServiceKey | undefined
        expect(serviceKeyState(serviceKey)).toBe(state)
        expect(serviceKeyStateKey(serviceKeyState(serviceKey))).toBe(stateKey)
        expect(serviceKeyStateHintKey(serviceKey)).toBe(hintKey)
    })

    it('names a failure only for failed keys', () => {
        expect(serviceKeyFailure({ status: 'Working', failure: 'Rejected' })).toBeUndefined()
        expect(serviceKeyFailure({ status: 'Failed', failure: 'Unavailable' })).toBe('unavailable')
        expect(serviceKeyFailure({ status: 'Failed' })).toBe('rejected')
    })

    it('tells the result of a test from the returned state', () => {
        expect(serviceKeyTestResultKey({ status: 'Working' })).toBe('services.results.working')
        expect(serviceKeyTestResultKey({ status: 'Failed', failure: 'Rejected' })).toBe(
            'services.results.rejected',
        )
        expect(serviceKeyTestResultKey({ status: 'Failed', failure: 'Unreadable' })).toBe(
            'services.results.unreadable',
        )
        expect(serviceKeyTestResultKey(undefined)).toBe('services.results.unavailable')
    })

    it('knows keys of environment variables and their names', () => {
        const key: ServiceKey = {
            source: 'Environment',
            fields: [
                { field: 'ApiKey', isSet: true, environmentVariable: 'LASTFM_API_KEY' },
                { field: 'SharedSecret', isSet: true, environmentVariable: 'LASTFM_SHARED_SECRET' },
            ],
        }

        expect(isSetByEnvironment(key)).toBe(true)
        expect(isSetByEnvironment({ source: 'Settings' })).toBe(false)
        expect(environmentVariables(key)).toEqual(['LASTFM_API_KEY', 'LASTFM_SHARED_SECRET'])
        expect(environmentVariables(undefined)).toEqual([])
    })

    it('translates the problem codes of the API', () => {
        expect(serviceKeyErrorKey(problem(ProblemCodeObject.KeySet_by_environment), 'save')).toBe(
            'services.errors.setByEnvironment',
        )
        expect(serviceKeyErrorKey(problem(ProblemCodeObject.KeyNot_set), 'test')).toBe(
            'services.errors.notSet',
        )
        expect(serviceKeyErrorKey(new Error('offline'), 'remove')).toBe(
            'services.errors.removeFailed',
        )
    })
})
