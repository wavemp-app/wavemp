// How the web app shows the scrobbling services of a profile: tokens for data-state and data-item,
// keys of the messages, and the pages of the services the user is sent to.

import {
    ProblemCodeObject,
    ScrobbleConnectionStatusObject,
    ScrobbleServiceObject,
    ScrobblingTestResultObject,
    type ScrobbleService,
    type ScrobblingService,
    type ScrobblingTestResult,
} from '@/api/generated/models'
import { problemCodeOf } from '@/api/problems'
import type { GuideStep } from '@/serviceKeys/presentation'

/** Page of ListenBrainz that shows the personal token of the user. */
export const listenBrainzTokenUrl = 'https://listenbrainz.org/settings/'

/** Name of the route Last.fm sends the user back to after the authorization. */
export const lastFmCallbackRoute = 'settings-scrobbling-lastfm'

/** The services in the order of the settings page. */
export const scrobbleServices: readonly ScrobbleService[] = [
    ScrobbleServiceObject.LastFm,
    ScrobbleServiceObject.ListenBrainz,
]

export type ScrobbleState = 'connected' | 'not-connected' | 'authorization-failed' | 'unavailable'

export interface ScrobbleServicePresentation {
    /** data-item of the service. */
    readonly token: string
    /** Key of the name of the service. */
    readonly nameKey: string
}

const services: Record<ScrobbleService, ScrobbleServicePresentation> = {
    LastFm: { token: 'last-fm', nameKey: 'scrobbling.services.lastFm' },
    ListenBrainz: { token: 'listen-brainz', nameKey: 'scrobbling.services.listenBrainz' },
}

export function scrobbleServicePresentation(service: ScrobbleService): ScrobbleServicePresentation {
    return services[service]
}

/** State of a service for data-state and the badge; a service without API account is unavailable. */
export function scrobbleState(service: ScrobblingService): ScrobbleState {
    switch (service.status) {
        case ScrobbleConnectionStatusObject.Connected:
            return 'connected'
        case ScrobbleConnectionStatusObject.AuthorizationFailed:
            return 'authorization-failed'
        default:
            return service.isAvailable === false ? 'unavailable' : 'not-connected'
    }
}

/** Key of the message of a state. */
export function scrobbleStateKey(state: ScrobbleState): string {
    switch (state) {
        case 'connected':
            return 'scrobbling.states.connected'
        case 'authorization-failed':
            return 'scrobbling.states.authorizationFailed'
        case 'unavailable':
            return 'scrobbling.states.unavailable'
        default:
            return 'scrobbling.states.notConnected'
    }
}

/**
 * The page of Last.fm that asks the user to allow WaveMP, with the address Last.fm sends the user
 * back to (cb). The server returns the page with the API key; the callback depends on the address
 * the web app runs under.
 */
export function lastFmAuthorizationUrl(authorizationUrl: string, callbackUrl: string): string {
    const url = new URL(authorizationUrl)
    url.searchParams.set('cb', callbackUrl)
    return url.toString()
}

/** Key of the message of a failed connection attempt. */
export function connectErrorKey(error: unknown): string {
    switch (problemCodeOf(error)) {
        case ProblemCodeObject.ScrobblingToken_invalid:
            return 'scrobbling.errors.tokenInvalid'
        case ProblemCodeObject.ScrobblingService_unavailable:
            return 'scrobbling.errors.serviceUnavailable'
        case ProblemCodeObject.ScrobblingNot_configured:
            return 'scrobbling.errors.notConfigured'
        default:
            return 'scrobbling.errors.connectFailed'
    }
}

/** Page of Last.fm that creates an account. */
export const lastFmJoinUrl = 'https://www.last.fm/join'

/** Page of Last.fm that lists the applications a user allowed, where access is revoked. */
export const lastFmApplicationsUrl = 'https://www.last.fm/settings/applications'

/** Page of ListenBrainz that signs in with a MusicBrainz account. */
export const listenBrainzLoginUrl = 'https://listenbrainz.org/login/'

export interface ScrobbleServiceGuide {
    /** Key of what the connection enables. */
    readonly enablesKey: string
    /** Key of what happens without the connection. */
    readonly withoutKey: string
    readonly steps: readonly GuideStep[]
}

const guides: Record<ScrobbleService, ScrobbleServiceGuide> = {
    LastFm: {
        enablesKey: 'scrobbling.guides.lastFm.enables',
        withoutKey: 'scrobbling.guides.lastFm.without',
        steps: [
            {
                textKey: 'scrobbling.guides.lastFm.steps.account',
                link: {
                    item: 'last-fm-join',
                    url: lastFmJoinUrl,
                    labelKey: 'scrobbling.guides.lastFm.links.join',
                },
            },
            { textKey: 'scrobbling.guides.lastFm.steps.connect' },
            { textKey: 'scrobbling.guides.lastFm.steps.allow' },
            { textKey: 'scrobbling.guides.lastFm.steps.test' },
            {
                textKey: 'scrobbling.guides.lastFm.steps.revoke',
                link: {
                    item: 'last-fm-applications',
                    url: lastFmApplicationsUrl,
                    labelKey: 'scrobbling.guides.lastFm.links.applications',
                },
            },
        ],
    },
    ListenBrainz: {
        enablesKey: 'scrobbling.guides.listenBrainz.enables',
        withoutKey: 'scrobbling.guides.listenBrainz.without',
        steps: [
            {
                textKey: 'scrobbling.guides.listenBrainz.steps.account',
                link: {
                    item: 'listenbrainz-login',
                    url: listenBrainzLoginUrl,
                    labelKey: 'scrobbling.guides.listenBrainz.links.login',
                },
            },
            {
                textKey: 'scrobbling.guides.listenBrainz.steps.token',
                link: {
                    item: 'listenbrainz-settings',
                    url: listenBrainzTokenUrl,
                    labelKey: 'scrobbling.guides.listenBrainz.links.settings',
                },
            },
            { textKey: 'scrobbling.guides.listenBrainz.steps.connect' },
            { textKey: 'scrobbling.guides.listenBrainz.steps.test' },
        ],
    },
}

/** What a service enables, what happens without it and how to connect it, step by step. */
export function scrobbleServiceGuide(service: ScrobbleService): ScrobbleServiceGuide {
    return guides[service]
}

/** Key of the message after a test of a connection. */
export function scrobbleTestResultKey(result: ScrobblingTestResult | null | undefined): string {
    switch (result) {
        case ScrobblingTestResultObject.Working:
            return 'scrobbling.results.working'
        case ScrobblingTestResultObject.Rejected:
            return 'scrobbling.results.rejected'
        case ScrobblingTestResultObject.Unreadable:
            return 'scrobbling.results.unreadable'
        default:
            return 'scrobbling.results.unavailable'
    }
}

/** Key of the message of a test that could not be made. */
export function testErrorKey(error: unknown): string {
    return problemCodeOf(error) === ProblemCodeObject.ScrobblingNot_connected
        ? 'scrobbling.errors.notConnected'
        : 'scrobbling.errors.testFailed'
}
