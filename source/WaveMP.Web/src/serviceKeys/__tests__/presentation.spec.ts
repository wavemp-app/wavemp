import { describe, expect, it } from 'vitest'
import { type ServiceKey } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import {
    environmentVariables,
    externalServices,
    isSetByEnvironment,
    profileServices,
    serviceKeyErrorKey,
    serviceKeyFailure,
    serviceKeyPresentation,
    serviceKeyState,
    serviceKeyStateHintKey,
    serviceKeyStateKey,
    serviceKeyTestResultKey,
} from '../presentation'
import { fixture } from '@/api/__tests__/fixtures'

function problem(code: string) {
    return { code, status: 409 }
}

const i18n = createWaveMpI18n('en').global

describe('presentation of the settings of services', () => {
    it('shows fanart.tv before Last.fm, each with its fields', () => {
        expect(externalServices).toEqual([
            'FanartTv',
            'LastFm',
            'AcoustId',
            'Discogs',
            'AppleMusic',
            'YouTube',
        ])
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

    it('asks for the key of AcoustID and the token of Discogs with the pages that issue them', () => {
        const acoustId = serviceKeyPresentation('AcoustId')
        const discogs = serviceKeyPresentation('Discogs')

        expect(acoustId.token).toBe('acoustid')
        expect(acoustId.fields.map((field) => field.member)).toEqual(['apiKey'])
        expect(acoustId.steps[0]?.link?.url).toBe('https://acoustid.org/new-application')
        expect(discogs.token).toBe('discogs')
        expect(discogs.fields.map((field) => [field.member, field.labelKey])).toEqual([
            ['apiKey', 'services.fields.token'],
        ])
        expect(discogs.steps[0]?.link?.url).toBe('https://www.discogs.com/settings/developers')
        expect(i18n.t(discogs.nameKey)).toBe('Discogs')
    })

    it('keeps the MusicKit key on the server and the Spotify app with each profile', () => {
        expect(profileServices).toEqual(['Spotify'])
        expect(externalServices).not.toContain('Spotify')
        expect(serviceKeyPresentation('AppleMusic').fields.map((field) => field.member)).toEqual([
            'teamId',
            'keyId',
            'privateKey',
        ])
        expect(serviceKeyPresentation('Spotify').fields.map((field) => field.member)).toEqual([
            'clientId',
            'clientSecret',
        ])
        expect(serviceKeyPresentation('Spotify').token).toBe('spotify')
        expect(serviceKeyPresentation('AppleMusic').token).toBe('apple-music')
    })

    it('names the limits of Spotify and Apple Music in their guides', () => {
        expect(serviceKeyPresentation('Spotify').limitKeys).toEqual([
            'services.spotify.limits.premium',
            'services.spotify.limits.users',
        ])
        expect(serviceKeyPresentation('AppleMusic').limitKeys).toEqual([
            'services.appleMusic.limits.account',
            'services.appleMusic.limits.apps',
        ])
        expect(i18n.t('services.spotify.limits.users', {}, { locale: 'en' })).toContain('5')
        expect(
            serviceKeyPresentation('Spotify').steps.some(
                (step) => step.value?.name === 'spotify-redirect',
            ),
        ).toBe(true)
    })

    it('keeps the OAuth client of Google on the server with the formats of Google', () => {
        const presentation = serviceKeyPresentation('YouTube')
        const [clientId, clientSecret] = presentation.fields

        expect(presentation.token).toBe('youtube')
        expect(presentation.fields.map((field) => field.member)).toEqual([
            'clientId',
            'clientSecret',
        ])
        expect(clientId?.pattern.test('123456789012-abc123.apps.googleusercontent.com')).toBe(true)
        expect(clientId?.pattern.test('0123456789abcdef')).toBe(false)
        expect(clientId?.formatKey).toBe('services.errors.googleClientIdFormat')
        expect(clientSecret?.pattern.test('GOCSPX-a1B2_c3D4')).toBe(true)
        expect(clientSecret?.pattern.test('GOCSPX a1B2')).toBe(false)
        expect(i18n.te('services.errors.googleClientIdFormat', 'de')).toBe(true)
        expect(i18n.te('services.errors.googleClientSecretFormat', 'de')).toBe(true)
        expect(presentation.steps.some((step) => step.value?.name === 'youtube-redirect')).toBe(
            true,
        )
        expect(presentation.limitKeys).toHaveLength(3)
    })

    it('enters the private key of Apple as a whole .p8 file over several lines', () => {
        const field = serviceKeyPresentation('AppleMusic').fields.find(
            (entry) => entry.member === 'privateKey',
        )
        const pem =
            '-----BEGIN PRIVATE KEY-----\nMIGTAgEAMBMGByqGSM49Ag==\n-----END PRIVATE KEY-----'

        expect(field?.multiline).toBe(true)
        expect(field?.pattern.test(pem)).toBe(true)
        expect(field?.pattern.test('MIGTAgEAMBMGByqGSM49Ag')).toBe(false)
        expect(field?.formatKey).toBe('services.errors.privateKeyFormat')
        const key = serviceKeyPresentation('AppleMusic').fields.find(
            (entry) => entry.member === 'keyId',
        )
        expect(key?.pattern.test('ABC123DEFG')).toBe(true)
        expect(key?.pattern.test('ABC 123')).toBe(false)
    })

    it('has an explanation and a guide in English and German for every service', () => {
        for (const service of [...externalServices, ...profileServices]) {
            const presentation = serviceKeyPresentation(service)
            const keys = [
                ...(presentation.limitKeys ?? []),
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
        const links = [...externalServices, ...profileServices].flatMap((service) =>
            serviceKeyPresentation(service).steps.flatMap((step) => (step.link ? [step.link] : [])),
        )

        expect(links.map((link) => new URL(link.url).host)).toEqual([
            'fanart.tv',
            'www.last.fm',
            'www.last.fm',
            'acoustid.org',
            'www.discogs.com',
            'developer.apple.com',
            'developer.apple.com',
            'console.cloud.google.com',
            'console.cloud.google.com',
            'console.cloud.google.com',
            'console.cloud.google.com',
            'console.cloud.google.com',
            'developers.google.com',
            'developer.spotify.com',
            'developer.spotify.com',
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
        expect(
            serviceKeyFailure(fixture({ status: 'Working', failure: 'Rejected' })),
        ).toBeUndefined()
        expect(serviceKeyFailure(fixture({ status: 'Failed', failure: 'Unavailable' }))).toBe(
            'unavailable',
        )
        expect(serviceKeyFailure(fixture({ status: 'Failed' }))).toBe('rejected')
    })

    it('tells the result of a test from the returned state', () => {
        expect(serviceKeyTestResultKey(fixture({ status: 'Working' }))).toBe(
            'services.results.working',
        )
        expect(serviceKeyTestResultKey(fixture({ status: 'Failed', failure: 'Rejected' }))).toBe(
            'services.results.rejected',
        )
        expect(serviceKeyTestResultKey(fixture({ status: 'Failed', failure: 'Unreadable' }))).toBe(
            'services.results.unreadable',
        )
        expect(serviceKeyTestResultKey(undefined)).toBe('services.results.unavailable')
    })

    it('knows keys of environment variables and their names', () => {
        const key: ServiceKey = fixture({
            source: 'Environment',
            fields: [
                fixture({ field: 'ApiKey', isSet: true, environmentVariable: 'LASTFM_API_KEY' }),
                fixture({
                    field: 'SharedSecret',
                    isSet: true,
                    environmentVariable: 'LASTFM_SHARED_SECRET',
                }),
            ],
        })

        expect(isSetByEnvironment(key)).toBe(true)
        expect(isSetByEnvironment(fixture({ source: 'Settings' }))).toBe(false)
        expect(environmentVariables(key)).toEqual(['LASTFM_API_KEY', 'LASTFM_SHARED_SECRET'])
        expect(environmentVariables(undefined)).toEqual([])
    })

    it('translates the problem codes of the API', () => {
        expect(serviceKeyErrorKey(problem('key.set_by_environment'), 'save')).toBe(
            'services.errors.setByEnvironment',
        )
        expect(serviceKeyErrorKey(problem('key.not_set'), 'test')).toBe('services.errors.notSet')
        expect(serviceKeyErrorKey(new Error('offline'), 'remove')).toBe(
            'services.errors.removeFailed',
        )
    })
})
