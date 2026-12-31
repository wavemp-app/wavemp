import { describe, expect, it } from 'vitest'
import type { MediaServer, ServicePlaylist, StreamingServices } from '@/api/generated/schema'
import en from '@/locales/en.json'
import de from '@/locales/de.json'
import {
    importServicesOf,
    likedSongsNameKey,
    mergePages,
    nextServicePage,
    serviceImportFailureKey,
    serviceNameKey,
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

    it('offers YouTube Music once the Google account of the profile is connected', () => {
        const services: StreamingServices = {
            spotify: { status: 'NotConnected' },
            appleMusic: { available: false },
        }

        expect(importServicesOf(services, { status: 'Connected', accountName: 'Anna' })).toEqual([
            'youtube',
        ])
        expect(importServicesOf(services, { status: 'AuthorizationFailed' })).toEqual([])
        expect(importServicesOf(services, { status: 'NotConfigured' })).toEqual([])
        expect(importServicesOf(null, null)).toEqual([])
        for (const lang of [en, de]) {
            expect(messageOf(lang, serviceNameKey('youtube'))).toBeTruthy()
            expect(messageOf(lang, likedSongsNameKey('youtube'))).toBeTruthy()
        }
        expect(likedSongsNameKey('spotify')).toBe('playlistImport.likedSongs')
    })

    it('offers every connected media server after the streaming services', () => {
        const server = (kind: MediaServer['kind'], status: MediaServer['status']): MediaServer => ({
            kind,
            status,
            offersRatings: kind === 'Plex' || kind === 'Subsonic',
            offersPlayCounts: true,
        })

        expect(
            importServicesOf(
                { spotify: { status: 'Connected' }, appleMusic: { available: false } },
                null,
                [
                    server('Plex', 'Connected'),
                    server('Jellyfin', 'AuthorizationFailed'),
                    server('Emby', 'NotConnected'),
                    server('Subsonic', 'Connected'),
                ],
            ),
        ).toEqual(['spotify', 'plex', 'subsonic'])
        for (const service of ['plex', 'jellyfin', 'emby', 'subsonic'] as const) {
            for (const lang of [en, de]) {
                expect(messageOf(lang, serviceNameKey(service)), service).toBeTruthy()
            }
        }
    })

    it('pages Spotify and Apple Music by offset and YouTube by the token of the page', () => {
        expect(nextServicePage({ nextOffset: 50 })).toEqual({ offset: 50 })
        expect(nextServicePage({ nextOffset: null, nextPageToken: 'page1' })).toEqual({
            pageToken: 'page1',
        })
        expect(nextServicePage({ nextOffset: null, nextPageToken: null })).toBeNull()
        expect(nextServicePage(undefined)).toBeNull()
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
            'request.too_many_requests',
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
