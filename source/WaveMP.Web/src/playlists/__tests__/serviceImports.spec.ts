import { describe, expect, it } from 'vitest'
import type { ServicePlaylist } from '@/api/generated/schema'
import en from '@/locales/en.json'
import de from '@/locales/de.json'
import {
    importServicesOf,
    mergePages,
    serviceImportFailureKey,
    servicePlaylistStateOf,
} from '../serviceImports'
import { fixture } from '@/api/__tests__/fixtures'

function playlist(id: string, canImport = true): ServicePlaylist {
    return fixture({ id, kind: 'Playlist', name: id, canImport })
}

function messageOf(messages: unknown, key: string): unknown {
    return key
        .split('.')
        .reduce<unknown>(
            (node, part) => (node as Record<string, unknown> | undefined)?.[part],
            messages,
        )
}

describe('import from streaming services', () => {
    it('offers the services the profile set up', () => {
        expect(importServicesOf(null)).toEqual([])
        expect(
            importServicesOf({
                spotify: fixture({ status: 'Connected' }),
                appleMusic: { available: true },
            }),
        ).toEqual(['spotify', 'apple-music'])
        expect(
            importServicesOf({
                spotify: fixture({ status: 'NotConnected' }),
                appleMusic: { available: false },
            }),
        ).toEqual([])
        expect(
            importServicesOf({
                spotify: fixture({ status: 'AuthorizationFailed' }),
                appleMusic: { available: true },
            }),
        ).toEqual(['apple-music'])
    })

    it('tells which playlists can be picked and never repeats one of an earlier page', () => {
        const chosen = new Set(['a'])

        expect(servicePlaylistStateOf(playlist('a'), chosen)).toBe('chosen')
        expect(servicePlaylistStateOf(playlist('b'), chosen)).toBe('available')
        expect(servicePlaylistStateOf(playlist('a', false), chosen)).toBe('unavailable')
        expect(
            mergePages([playlist('a'), playlist('b')], [playlist('b'), playlist('c')]).map(
                (item) => item.id,
            ),
        ).toEqual(['a', 'b', 'c'])
    })

    it('has a message in every language for every failure', () => {
        const codes = [
            'streaming.not_configured',
            'streaming.not_connected',
            'streaming.authorization_failed',
            'streaming.restricted',
            'streaming.item_not_found',
            'streaming.rate_limited',
            'playlist.import_empty',
            'playlist.import_too_large',
            'server.error',
            undefined,
        ]

        expect(serviceImportFailureKey('streaming.restricted')).toBe(
            'playlistImport.serviceErrors.restricted',
        )
        expect(serviceImportFailureKey(undefined)).toBe('playlistImport.serviceErrors.unavailable')
        for (const code of codes) {
            const key = serviceImportFailureKey(code)
            expect(messageOf(en, key), key).toBeTruthy()
            expect(messageOf(de, key), key).toBeTruthy()
        }
    })
})
