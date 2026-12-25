import { describe, expect, it } from 'vitest'
import { createWaveMpI18n } from '@/i18n'
import {
    isAcceptedGoogleRedirectUri,
    youTubeConnectionState,
    youTubeConnectionStateKey,
    youTubeErrorKey,
    youTubeRedirectUri,
} from '../presentation'

const i18n = createWaveMpI18n('en').global

function problem(code: string) {
    return { code, status: 409 }
}

describe('presentation of the YouTube connection', () => {
    it.each([
        [undefined, 'not-configured'],
        [{ status: 'NotConfigured' as const }, 'not-configured'],
        [{ status: 'NotConnected' as const }, 'not-connected'],
        [{ status: 'Connected' as const, accountName: 'Anna' }, 'connected'],
        [{ status: 'AuthorizationFailed' as const }, 'authorization-failed'],
    ])('shows %o as %s with a text in every language', (connection, state) => {
        const result = youTubeConnectionState(connection)

        expect(result).toBe(state)
        expect(i18n.te(youTubeConnectionStateKey(result), 'en')).toBe(true)
        expect(i18n.te(youTubeConnectionStateKey(result), 'de')).toBe(true)
    })

    it.each([
        ['https://music.example.com/settings/streaming/youtube', true],
        ['https://wavemp.home.example.org:8443/settings/streaming/youtube', true],
        ['http://localhost:5173/settings/streaming/youtube', true],
        ['http://127.0.0.1:8080/settings/streaming/youtube', true],
        ['http://[::1]:8080/settings/streaming/youtube', true],
        ['http://music.example.com/settings/streaming/youtube', false],
        ['https://192.168.1.10/settings/streaming/youtube', false],
        ['http://192.168.1.10:8080/settings/streaming/youtube', false],
        ['https://nas/settings/streaming/youtube', false],
        ['not an address', false],
    ])('accepts %s as redirect address of Google: %s', (uri, accepted) => {
        expect(isAcceptedGoogleRedirectUri(uri)).toBe(accepted)
    })

    it('builds the redirect address from the callback route at the address of the app', () => {
        expect(youTubeRedirectUri('/settings/streaming/youtube', 'https://music.example.com')).toBe(
            'https://music.example.com/settings/streaming/youtube',
        )
    })

    it('has a message in every language for every failure', () => {
        const codes = [
            'streaming.not_configured',
            'streaming.authorization_failed',
            'streaming.authorization_invalid',
            'streaming.authorization_rejected',
            'streaming.rate_limited',
            'streaming.service_unavailable',
        ]

        expect(youTubeErrorKey(problem('streaming.authorization_rejected'))).toBe(
            'youtube.errors.authorizationRejected',
        )
        expect(youTubeErrorKey(new Error('offline'))).toBe('youtube.errors.unavailable')
        for (const code of codes) {
            const key = youTubeErrorKey(problem(code))
            expect(i18n.te(key, 'en'), key).toBe(true)
            expect(i18n.te(key, 'de'), key).toBe(true)
        }
    })
})
