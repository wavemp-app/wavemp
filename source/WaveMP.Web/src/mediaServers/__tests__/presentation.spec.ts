import { describe, expect, it } from 'vitest'
import { createWaveMpI18n } from '@/i18n'
import {
    mediaServerConnectionState,
    mediaServerErrorField,
    mediaServerErrorKey,
    mediaServerFormKeys,
    mediaServerKindOf,
    mediaServerKinds,
    mediaServerNameKey,
    mediaServerServiceOf,
    mediaServerStateKey,
    needsUserName,
} from '../presentation'

const i18n = createWaveMpI18n('en').global

describe('presentation of the media servers', () => {
    it('names every kind as a service of the import and back', () => {
        expect(mediaServerKinds.map(mediaServerServiceOf)).toEqual([
            'plex',
            'jellyfin',
            'emby',
            'subsonic',
        ])
        for (const kind of mediaServerKinds) {
            expect(mediaServerKindOf(mediaServerServiceOf(kind))).toBe(kind)
        }
        expect(mediaServerKindOf('spotify')).toBeUndefined()
        expect(mediaServerKindOf('youtube')).toBeUndefined()
    })

    it('turns the status of a connection into a state with a badge', () => {
        expect(mediaServerConnectionState({ status: 'Connected' })).toBe('connected')
        expect(mediaServerConnectionState({ status: 'AuthorizationFailed' })).toBe(
            'authorization-failed',
        )
        expect(mediaServerConnectionState({ status: 'NotConnected' })).toBe('not-connected')
        expect(mediaServerConnectionState(undefined)).toBe('not-connected')
        expect(mediaServerStateKey('connected')).toBe('streaming.states.connected')
        expect(mediaServerStateKey('authorization-failed')).toBe(
            'streaming.states.authorizationFailed',
        )
        expect(mediaServerStateKey('not-connected')).toBe('streaming.states.notConnected')
    })

    it('asks for a user name everywhere but at Plex', () => {
        expect(mediaServerKinds.filter(needsUserName)).toEqual(['Jellyfin', 'Emby', 'Subsonic'])
    })

    it('has the texts of the form of every kind in English and German', () => {
        for (const locale of ['en', 'de'] as const) {
            for (const kind of mediaServerKinds) {
                const keys = mediaServerFormKeys(kind)
                for (const key of [
                    mediaServerNameKey(kind),
                    keys.hint,
                    keys.secret,
                    keys.address,
                ]) {
                    expect(i18n.te(key, locale), `${locale} ${key}`).toBe(true)
                }
            }
        }
        expect(i18n.t(mediaServerFormKeys('Subsonic').secret)).toBe('Password')
        expect(i18n.t(mediaServerFormKeys('Plex').secret)).toBe('Plex token')
    })

    it('has a message for every failure and points to the field it belongs to', () => {
        const codes = [
            'streaming.credentials_rejected',
            'streaming.user_not_found',
            'streaming.sign_in_unsupported',
            'streaming.server_unreachable',
            'streaming.not_connected',
            'streaming.rate_limited',
            'request.too_many_requests',
            'request.invalid',
        ]
        const keys = new Set(codes.map((code) => mediaServerErrorKey({ code })))
        expect(keys.size).toBe(codes.length)
        for (const key of [...keys, mediaServerErrorKey(new Error('offline'))]) {
            expect(i18n.te(key, 'en'), key).toBe(true)
            expect(i18n.te(key, 'de'), key).toBe(true)
        }
        expect(mediaServerErrorField({ code: 'streaming.credentials_rejected' })).toBe('secret')
        expect(mediaServerErrorField({ code: 'streaming.sign_in_unsupported' })).toBe('secret')
        expect(mediaServerErrorField({ code: 'streaming.user_not_found' })).toBe('userName')
        expect(mediaServerErrorField({ code: 'streaming.server_unreachable' })).toBe('address')
        expect(mediaServerErrorField(new Error('offline'))).toBeUndefined()
    })
})
