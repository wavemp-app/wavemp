// How the web app shows the settings of services: tokens for data-item and data-state, the keys of
// the messages and the step-by-step guides with the official pages of the services. Pure data and
// functions only.

import { type ExternalService, type ServiceKey, type ServiceKeyField } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'

/** A value of this server that a guide asks to enter at a service, e.g. a callback address. */
export type GuideValueName = 'last-fm-callback' | 'spotify-redirect' | 'youtube-redirect'

/** A link of a guide to the official page of a service. */
export interface GuideLink {
    /** data-item of the link. */
    readonly item: string
    readonly url: string
    /** Key of the text of the link. */
    readonly labelKey: string
}

/** One step of a guide: what to do, optionally with the page to open or a value to enter. */
export interface GuideStep {
    /** Key of the text of the step. */
    readonly textKey: string
    readonly link?: GuideLink
    /** Value of this server to enter at the service, with the key of its label. */
    readonly value?: { readonly name: GuideValueName; readonly labelKey: string }
}

/** A member of SaveServiceKey. */
export type ServiceKeyMember =
    'apiKey' | 'sharedSecret' | 'clientId' | 'clientSecret' | 'teamId' | 'keyId' | 'privateKey'

/** Letters and digits, the format of the API keys, IDs and secrets of the services. */
export const keyPattern = /^[A-Za-z0-9]+$/

/** A private key in PEM format (PKCS #8), as Apple delivers it in the .p8 file. */
export const privateKeyPattern =
    /^-----BEGIN PRIVATE KEY-----\s+[A-Za-z0-9+/=\s]+-----END PRIVATE KEY-----$/

/** The client ID of an OAuth client of Google, e.g. 123-abc.apps.googleusercontent.com. */
export const googleClientIdPattern = /^[0-9]+-[A-Za-z0-9]+\.apps\.googleusercontent\.com$/

/** The client secret of an OAuth client of Google: letters, digits, hyphens and underscores. */
export const googleClientSecretPattern = /^[A-Za-z0-9_-]+$/

export interface ServiceFieldPresentation {
    readonly field: ServiceKeyField
    /** data-field of the input, also the member of SaveServiceKey. */
    readonly token:
        | 'api-key'
        | 'shared-secret'
        | 'client-id'
        | 'client-secret'
        | 'team-id'
        | 'key-id'
        | 'private-key'
    readonly member: ServiceKeyMember
    /** Key of the label of the input. */
    readonly labelKey: string
    /** The format the API accepts (SaveServiceKey). */
    readonly pattern: RegExp
    /** A value over several lines (the private key of Apple), entered in a text area. */
    readonly multiline?: boolean
    /** Key of the message for a value in the wrong format; services.errors.format by default. */
    readonly formatKey?: string
}

export interface ServiceKeyPresentation {
    /** data-item of the service. */
    readonly token: string
    /** Key of the name of the service. */
    readonly nameKey: string
    /** Key of what the keys enable. */
    readonly enablesKey: string
    /** Key of what happens without the keys. */
    readonly withoutKey: string
    /** Keys of the limits of the service the guide names, e.g. the accounts it needs. */
    readonly limitKeys?: readonly string[]
    readonly steps: readonly GuideStep[]
    readonly fields: readonly ServiceFieldPresentation[]
}

/** Page of fanart.tv that explains the personal API key and where to find it. */
export const fanartTvKeyUrl = 'https://fanart.tv/get-an-api-key/'

/** Page of AcoustID where a signed-in user registers an application and gets its API key. */
export const acoustIdApplicationUrl = 'https://acoustid.org/new-application'

/** Page of Discogs where a signed-in user creates a personal access token. */
export const discogsDeveloperSettingsUrl = 'https://www.discogs.com/settings/developers'

/** Page of Last.fm that creates an API account. */
export const lastFmApiAccountUrl = 'https://www.last.fm/api/account/create'

/** Page of Last.fm that lists the API accounts of the signed-in user. */
export const lastFmApiAccountsUrl = 'https://www.last.fm/api/accounts'

const apiKeyField: ServiceFieldPresentation = {
    field: 'ApiKey',
    token: 'api-key',
    member: 'apiKey',
    labelKey: 'services.fields.apiKey',
    pattern: keyPattern,
}

const sharedSecretField: ServiceFieldPresentation = {
    field: 'SharedSecret',
    token: 'shared-secret',
    member: 'sharedSecret',
    labelKey: 'services.fields.sharedSecret',
    pattern: keyPattern,
}

const clientIdField: ServiceFieldPresentation = {
    field: 'ClientId',
    token: 'client-id',
    member: 'clientId',
    labelKey: 'services.fields.clientId',
    pattern: keyPattern,
}

const clientSecretField: ServiceFieldPresentation = {
    field: 'ClientSecret',
    token: 'client-secret',
    member: 'clientSecret',
    labelKey: 'services.fields.clientSecret',
    pattern: keyPattern,
}

const teamIdField: ServiceFieldPresentation = {
    field: 'TeamId',
    token: 'team-id',
    member: 'teamId',
    labelKey: 'services.fields.teamId',
    pattern: keyPattern,
}

const keyIdField: ServiceFieldPresentation = {
    field: 'KeyId',
    token: 'key-id',
    member: 'keyId',
    labelKey: 'services.fields.keyId',
    pattern: keyPattern,
}

const privateKeyField: ServiceFieldPresentation = {
    field: 'PrivateKey',
    token: 'private-key',
    member: 'privateKey',
    labelKey: 'services.fields.privateKey',
    pattern: privateKeyPattern,
    multiline: true,
    formatKey: 'services.errors.privateKeyFormat',
}

const googleClientIdField: ServiceFieldPresentation = {
    ...clientIdField,
    pattern: googleClientIdPattern,
    formatKey: 'services.errors.googleClientIdFormat',
}

const googleClientSecretField: ServiceFieldPresentation = {
    ...clientSecretField,
    pattern: googleClientSecretPattern,
    formatKey: 'services.errors.googleClientSecretFormat',
}

/** Page of the Google Cloud console where a new project is created. */
export const googleCloudProjectUrl = 'https://console.cloud.google.com/projectcreate'

/** Page of the YouTube Data API v3 in the library of APIs of the Google Cloud console. */
export const youTubeDataApiUrl =
    'https://console.cloud.google.com/apis/library/youtube.googleapis.com'

/** Page of the Google Auth Platform where the consent screen (branding) is set up. */
export const googleConsentScreenUrl = 'https://console.cloud.google.com/auth/branding'

/** Page of the Google Auth Platform with the audience: publishing status and test users. */
export const googleAudienceUrl = 'https://console.cloud.google.com/auth/audience'

/** Page of the Google Auth Platform where OAuth clients are created. */
export const googleClientsUrl = 'https://console.cloud.google.com/auth/clients'

/** Page of Google about the quota of the YouTube Data API. */
export const youTubeQuotaUrl = 'https://developers.google.com/youtube/v3/getting-started#quota'

/** Page of Spotify where developers create apps. */
export const spotifyDashboardUrl = 'https://developer.spotify.com/dashboard'

/** Page of Spotify that describes the limits of apps in development mode. */
export const spotifyQuotaUrl =
    'https://developer.spotify.com/documentation/web-api/concepts/quota-modes'

/** Page of Apple where members of the developer program create keys, e.g. for MusicKit. */
export const appleKeysUrl = 'https://developer.apple.com/account/resources/authkeys/list'

/** Page of Apple about the membership of the developer program. */
export const appleDeveloperProgramUrl = 'https://developer.apple.com/programs/'

const presentations: Record<ExternalService, ServiceKeyPresentation> = {
    LastFm: {
        token: 'last-fm',
        nameKey: 'services.lastFm.name',
        enablesKey: 'services.lastFm.enables',
        withoutKey: 'services.lastFm.without',
        steps: [
            {
                textKey: 'services.lastFm.steps.create',
                link: {
                    item: 'last-fm-create-account',
                    url: lastFmApiAccountUrl,
                    labelKey: 'services.lastFm.links.create',
                },
            },
            { textKey: 'services.lastFm.steps.name' },
            {
                textKey: 'services.lastFm.steps.callback',
                value: { name: 'last-fm-callback', labelKey: 'services.lastFm.callback' },
            },
            {
                textKey: 'services.lastFm.steps.copy',
                link: {
                    item: 'last-fm-accounts',
                    url: lastFmApiAccountsUrl,
                    labelKey: 'services.lastFm.links.accounts',
                },
            },
            { textKey: 'services.lastFm.steps.test' },
        ],
        fields: [apiKeyField, sharedSecretField],
    },
    FanartTv: {
        token: 'fanart-tv',
        nameKey: 'services.fanartTv.name',
        enablesKey: 'services.fanartTv.enables',
        withoutKey: 'services.fanartTv.without',
        steps: [
            {
                textKey: 'services.fanartTv.steps.account',
                link: {
                    item: 'fanart-tv-key',
                    url: fanartTvKeyUrl,
                    labelKey: 'services.fanartTv.links.key',
                },
            },
            { textKey: 'services.fanartTv.steps.copy' },
            { textKey: 'services.fanartTv.steps.test' },
        ],
        fields: [apiKeyField],
    },
    AcoustId: {
        token: 'acoustid',
        nameKey: 'services.acoustId.name',
        enablesKey: 'services.acoustId.enables',
        withoutKey: 'services.acoustId.without',
        steps: [
            {
                textKey: 'services.acoustId.steps.register',
                link: {
                    item: 'acoustid-application',
                    url: acoustIdApplicationUrl,
                    labelKey: 'services.acoustId.links.application',
                },
            },
            { textKey: 'services.acoustId.steps.copy' },
            { textKey: 'services.acoustId.steps.test' },
        ],
        fields: [apiKeyField],
    },
    Discogs: {
        token: 'discogs',
        nameKey: 'services.discogs.name',
        enablesKey: 'services.discogs.enables',
        withoutKey: 'services.discogs.without',
        steps: [
            {
                textKey: 'services.discogs.steps.token',
                link: {
                    item: 'discogs-developers',
                    url: discogsDeveloperSettingsUrl,
                    labelKey: 'services.discogs.links.developers',
                },
            },
            { textKey: 'services.discogs.steps.copy' },
            { textKey: 'services.discogs.steps.test' },
        ],
        fields: [{ ...apiKeyField, labelKey: 'services.fields.token' }],
    },
    AppleMusic: {
        token: 'apple-music',
        nameKey: 'services.appleMusic.name',
        enablesKey: 'services.appleMusic.enables',
        withoutKey: 'services.appleMusic.without',
        limitKeys: ['services.appleMusic.limits.account', 'services.appleMusic.limits.apps'],
        steps: [
            {
                textKey: 'services.appleMusic.steps.program',
                link: {
                    item: 'apple-developer-program',
                    url: appleDeveloperProgramUrl,
                    labelKey: 'services.appleMusic.links.program',
                },
            },
            {
                textKey: 'services.appleMusic.steps.key',
                link: {
                    item: 'apple-keys',
                    url: appleKeysUrl,
                    labelKey: 'services.appleMusic.links.keys',
                },
            },
            { textKey: 'services.appleMusic.steps.download' },
            { textKey: 'services.appleMusic.steps.enter' },
            { textKey: 'services.appleMusic.steps.test' },
        ],
        fields: [teamIdField, keyIdField, privateKeyField],
    },
    Spotify: {
        token: 'spotify',
        nameKey: 'services.spotify.name',
        enablesKey: 'services.spotify.enables',
        withoutKey: 'services.spotify.without',
        limitKeys: ['services.spotify.limits.premium', 'services.spotify.limits.users'],
        steps: [
            {
                textKey: 'services.spotify.steps.create',
                link: {
                    item: 'spotify-dashboard',
                    url: spotifyDashboardUrl,
                    labelKey: 'services.spotify.links.dashboard',
                },
            },
            { textKey: 'services.spotify.steps.api' },
            {
                textKey: 'services.spotify.steps.redirect',
                value: { name: 'spotify-redirect', labelKey: 'services.spotify.redirect' },
            },
            { textKey: 'services.spotify.steps.address' },
            {
                textKey: 'services.spotify.steps.users',
                link: {
                    item: 'spotify-quota',
                    url: spotifyQuotaUrl,
                    labelKey: 'services.spotify.links.quota',
                },
            },
            { textKey: 'services.spotify.steps.copy' },
            { textKey: 'services.spotify.steps.connect' },
        ],
        fields: [clientIdField, clientSecretField],
    },
    YouTube: {
        token: 'youtube',
        nameKey: 'services.youTube.name',
        enablesKey: 'services.youTube.enables',
        withoutKey: 'services.youTube.without',
        limitKeys: [
            'services.youTube.limits.quota',
            'services.youTube.limits.testing',
            'services.youTube.limits.address',
        ],
        steps: [
            {
                textKey: 'services.youTube.steps.project',
                link: {
                    item: 'google-cloud-project',
                    url: googleCloudProjectUrl,
                    labelKey: 'services.youTube.links.project',
                },
            },
            {
                textKey: 'services.youTube.steps.api',
                link: {
                    item: 'youtube-data-api',
                    url: youTubeDataApiUrl,
                    labelKey: 'services.youTube.links.api',
                },
            },
            {
                textKey: 'services.youTube.steps.consent',
                link: {
                    item: 'google-consent-screen',
                    url: googleConsentScreenUrl,
                    labelKey: 'services.youTube.links.consent',
                },
            },
            {
                textKey: 'services.youTube.steps.audience',
                link: {
                    item: 'google-audience',
                    url: googleAudienceUrl,
                    labelKey: 'services.youTube.links.audience',
                },
            },
            {
                textKey: 'services.youTube.steps.client',
                link: {
                    item: 'google-clients',
                    url: googleClientsUrl,
                    labelKey: 'services.youTube.links.clients',
                },
            },
            {
                textKey: 'services.youTube.steps.redirect',
                value: { name: 'youtube-redirect', labelKey: 'services.youTube.redirect' },
            },
            { textKey: 'services.youTube.steps.copy' },
            {
                textKey: 'services.youTube.steps.connect',
                link: {
                    item: 'youtube-quota',
                    url: youTubeQuotaUrl,
                    labelKey: 'services.youTube.links.quota',
                },
            },
        ],
        fields: [googleClientIdField, googleClientSecretField],
    },
}

/** The services of the server in the order of the page, also those the server did not list. */
export const externalServices: readonly ExternalService[] = [
    'FanartTv',
    'LastFm',
    'AcoustId',
    'Discogs',
    'AppleMusic',
    'YouTube',
]

/** The services whose keys every profile enters for itself, in the order of the settings. */
export const profileServices: readonly ExternalService[] = ['Spotify']

export function serviceKeyPresentation(service: ExternalService): ServiceKeyPresentation {
    return presentations[service]
}

/** State of a service for data-state and its badge. */
export type ServiceKeyState = 'not-set' | 'not-tested' | 'working' | 'failed'

export function serviceKeyState(key: ServiceKey | undefined): ServiceKeyState {
    switch (key?.status) {
        case 'Working':
            return 'working'
        case 'Failed':
            return 'failed'
        case 'NotTested':
            return 'not-tested'
        default:
            return 'not-set'
    }
}

/** Key of the text of the badge of a state. */
export function serviceKeyStateKey(state: ServiceKeyState): string {
    switch (state) {
        case 'working':
            return 'services.states.working'
        case 'failed':
            return 'services.states.failed'
        case 'not-tested':
            return 'services.states.notTested'
        default:
            return 'services.states.notSet'
    }
}

/** Why the keys failed, as a data-state token; undefined unless they failed. */
export function serviceKeyFailure(
    key: ServiceKey | undefined,
): 'rejected' | 'unavailable' | 'unreadable' | undefined {
    if (key?.status !== 'Failed') {
        return undefined
    }

    switch (key.failure) {
        case 'Unavailable':
            return 'unavailable'
        case 'Unreadable':
            return 'unreadable'
        default:
            return 'rejected'
    }
}

/** Key of the explanation of the state, e.g. what to do after a failed test. */
export function serviceKeyStateHintKey(key: ServiceKey | undefined): string {
    switch (serviceKeyFailure(key)) {
        case 'rejected':
            return 'services.hints.rejected'
        case 'unavailable':
            return 'services.hints.unavailable'
        case 'unreadable':
            return 'services.hints.unreadable'
        default:
            break
    }

    switch (serviceKeyState(key)) {
        case 'working':
            return 'services.hints.working'
        case 'not-tested':
            return 'services.hints.notTested'
        default:
            return 'services.hints.notSet'
    }
}

/** Whether the keys come from environment variables and cannot be changed in the app. */
export function isSetByEnvironment(key: ServiceKey | undefined): boolean {
    return key?.source === 'Environment'
}

/** The environment variables that set the keys of a service, in the order of its fields. */
export function environmentVariables(key: ServiceKey | undefined): string[] {
    return (key?.fields ?? [])
        .map((field) => field.environmentVariable)
        .filter((name): name is string => !!name)
}

/** Key of the message of a failed save, removal or test that is not a validation error. */
export function serviceKeyErrorKey(error: unknown, action: 'save' | 'remove' | 'test'): string {
    switch (problemCodeOf(error)) {
        case 'key.set_by_environment':
            return 'services.errors.setByEnvironment'
        case 'key.not_set':
            return 'services.errors.notSet'
        default:
            return `services.errors.${action}Failed`
    }
}

/** Key of the message after a test, from the state the server returned. */
export function serviceKeyTestResultKey(key: ServiceKey | undefined): string {
    switch (serviceKeyFailure(key)) {
        case 'rejected':
            return 'services.results.rejected'
        case 'unavailable':
            return 'services.results.unavailable'
        case 'unreadable':
            return 'services.results.unreadable'
        default:
            return serviceKeyState(key) === 'working'
                ? 'services.results.working'
                : 'services.results.unavailable'
    }
}
