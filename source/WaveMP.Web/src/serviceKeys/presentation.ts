// How the web app shows the settings of services: tokens for data-item and data-state, the keys of
// the messages and the step-by-step guides with the official pages of the services. Pure data and
// functions only.

import {
    ExternalServiceObject,
    ProblemCodeObject,
    ServiceKeyFailureObject,
    ServiceKeyFieldObject,
    ServiceKeySourceObject,
    ServiceKeyStatusObject,
    type ExternalService,
    type ServiceKey,
    type ServiceKeyField,
} from '@/api/generated/models'
import { problemCodeOf } from '@/api/problems'

/** A value of this server that a guide asks to enter at a service, e.g. a callback address. */
export type GuideValueName = 'last-fm-callback' | 'spotify-redirect'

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

/** Page of Last.fm that creates an API account. */
export const lastFmApiAccountUrl = 'https://www.last.fm/api/account/create'

/** Page of Last.fm that lists the API accounts of the signed-in user. */
export const lastFmApiAccountsUrl = 'https://www.last.fm/api/accounts'

const apiKeyField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.ApiKey,
    token: 'api-key',
    member: 'apiKey',
    labelKey: 'services.fields.apiKey',
    pattern: keyPattern,
}

const sharedSecretField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.SharedSecret,
    token: 'shared-secret',
    member: 'sharedSecret',
    labelKey: 'services.fields.sharedSecret',
    pattern: keyPattern,
}

const clientIdField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.ClientId,
    token: 'client-id',
    member: 'clientId',
    labelKey: 'services.fields.clientId',
    pattern: keyPattern,
}

const clientSecretField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.ClientSecret,
    token: 'client-secret',
    member: 'clientSecret',
    labelKey: 'services.fields.clientSecret',
    pattern: keyPattern,
}

const teamIdField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.TeamId,
    token: 'team-id',
    member: 'teamId',
    labelKey: 'services.fields.teamId',
    pattern: keyPattern,
}

const keyIdField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.KeyId,
    token: 'key-id',
    member: 'keyId',
    labelKey: 'services.fields.keyId',
    pattern: keyPattern,
}

const privateKeyField: ServiceFieldPresentation = {
    field: ServiceKeyFieldObject.PrivateKey,
    token: 'private-key',
    member: 'privateKey',
    labelKey: 'services.fields.privateKey',
    pattern: privateKeyPattern,
    multiline: true,
    formatKey: 'services.errors.privateKeyFormat',
}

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
}

/** The services of the server in the order of the page, also those the server did not list. */
export const externalServices: readonly ExternalService[] = [
    ExternalServiceObject.FanartTv,
    ExternalServiceObject.LastFm,
    ExternalServiceObject.AppleMusic,
]

/** The services whose keys every profile enters for itself, in the order of the settings. */
export const profileServices: readonly ExternalService[] = [ExternalServiceObject.Spotify]

export function serviceKeyPresentation(service: ExternalService): ServiceKeyPresentation {
    return presentations[service]
}

/** State of a service for data-state and its badge. */
export type ServiceKeyState = 'not-set' | 'not-tested' | 'working' | 'failed'

export function serviceKeyState(key: ServiceKey | undefined): ServiceKeyState {
    switch (key?.status) {
        case ServiceKeyStatusObject.Working:
            return 'working'
        case ServiceKeyStatusObject.Failed:
            return 'failed'
        case ServiceKeyStatusObject.NotTested:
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
    if (key?.status !== ServiceKeyStatusObject.Failed) {
        return undefined
    }

    switch (key.failure) {
        case ServiceKeyFailureObject.Unavailable:
            return 'unavailable'
        case ServiceKeyFailureObject.Unreadable:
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
    return key?.source === ServiceKeySourceObject.Environment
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
        case ProblemCodeObject.KeySet_by_environment:
            return 'services.errors.setByEnvironment'
        case ProblemCodeObject.KeyNot_set:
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
