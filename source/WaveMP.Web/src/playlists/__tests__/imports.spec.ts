import { describe, expect, it } from 'vitest'
import type {
    PlaylistFileFormat,
    PlaylistImportPreview,
    PreviewedSong,
} from '@/api/generated/schema'
import en from '@/locales/en.json'
import {
    artistsText,
    formatLabelKey,
    importBodyOf,
    importCountsOf,
    importFailureKey,
    initialChoices,
    nameProblemOf,
    previewFailureKey,
    songStateOf,
    updatesPlaylist,
} from '../imports'
import { fixture } from '@/api/__tests__/fixtures'

const inLibrary: PreviewedSong = {
    title: 'Blood in the Cut',
    artists: ['K.Flay'],
    album: 'Solutions',
    durationMilliseconds: 215_000,
    status: 'InLibrary',
    trackId: 'track-1',
    possibleMatchCount: 0,
}
const wanted: PreviewedSong = {
    title: 'Nowhere',
    artists: ['Nobody', ' '],
    status: 'Missing',
    path: 'Nobody/Nowhere.mp3',
    possibleMatchCount: 2,
}
const alreadyWanted: PreviewedSong = fixture({ title: 'Again', artists: [], status: 'Wanted' })

const preview: PlaylistImportPreview = {
    format: 'AppleMusicLibrary',
    playlists: [
        {
            name: 'Road Trip',
            songs: [inLibrary, wanted, alreadyWanted],
            songCount: 3,
            inLibraryCount: 1,
            wantedCount: 2,
            possibleMatchCount: 1,
        },
        fixture({ name: 'x'.repeat(120), songs: [inLibrary] }),
        fixture({ name: 'Empty', songs: [] }),
    ],
}

describe('import of playlists', () => {
    it('tells what happens to each song and shows the counts of the server per playlist', () => {
        expect(songStateOf(inLibrary)).toBe('in-library')
        expect(songStateOf(wanted)).toBe('wanted')
        expect(songStateOf(alreadyWanted)).toBe('wanted')
        expect(importCountsOf(preview.playlists![0]!)).toEqual({
            songs: 3,
            inLibrary: 1,
            wanted: 2,
            possibleMatches: 1,
        })
        expect(importCountsOf(preview.playlists![2]!)).toEqual({
            songs: 0,
            inLibrary: 0,
            wanted: 0,
            possibleMatches: 0,
        })
        expect(artistsText(wanted)).toBe('Nobody')
    })

    it('chooses every playlist under its name, cut to the longest name', () => {
        const choices = initialChoices(preview)

        expect(choices.map((choice) => choice.include)).toEqual([true, true, true])
        expect(choices[1]!.name).toHaveLength(100)
        expect(nameProblemOf({ include: true, name: '  ' })).toBe('required')
        expect(nameProblemOf({ include: false, name: '' })).toBeUndefined()
        expect(nameProblemOf({ include: true, name: 'y'.repeat(101) })).toBe('tooLong')
        expect(nameProblemOf({ include: true, name: ' Mix ' })).toBeUndefined()
    })

    it('sends the chosen playlists with their names and every song, but no empty playlist', () => {
        const body = importBodyOf(preview, [
            { include: true, name: '  Summer ' },
            { include: false, name: 'Left out' },
            { include: true, name: 'Empty' },
        ])

        expect(body).toEqual({
            playlists: [
                {
                    name: 'Summer',
                    source: null,
                    songs: [
                        {
                            title: 'Blood in the Cut',
                            artists: ['K.Flay'],
                            album: 'Solutions',
                            durationMilliseconds: 215_000,
                            path: null,
                            isrc: null,
                        },
                        {
                            title: 'Nowhere',
                            artists: ['Nobody', ' '],
                            album: null,
                            durationMilliseconds: null,
                            path: 'Nobody/Nowhere.mp3',
                            isrc: null,
                        },
                        {
                            title: 'Again',
                            artists: [],
                            album: null,
                            durationMilliseconds: null,
                            path: null,
                            isrc: null,
                        },
                    ],
                },
            ],
        })
    })

    it('names the saved songs of a service and passes the source and the ISRCs on', () => {
        const fromSpotify: PlaylistImportPreview = {
            format: 'Spotify',
            playlists: [
                fixture({
                    name: '',
                    source: { service: 'Spotify', id: 'liked-songs' },
                    sourceKind: 'LikedSongs',
                    songs: [{ ...inLibrary, isrc: 'USAB12600001' }],
                }),
                fixture({
                    name: 'Road Trip',
                    source: { service: 'Spotify', id: 'p1' },
                    sourceKind: 'Playlist',
                    existingPlaylistId: 'playlist-1',
                    songs: [inLibrary],
                }),
            ],
        }

        const choices = initialChoices(fromSpotify, 'Liked Songs')
        const body = importBodyOf(fromSpotify, choices)

        expect(choices.map((choice) => choice.name)).toEqual(['Liked Songs', 'Road Trip'])
        expect(updatesPlaylist(fromSpotify.playlists![0]!)).toBe(false)
        expect(updatesPlaylist(fromSpotify.playlists![1]!)).toBe(true)
        expect(body.playlists.map((playlist) => playlist.source)).toEqual([
            { service: 'Spotify', id: 'liked-songs' },
            { service: 'Spotify', id: 'p1' },
        ])
        expect(body.playlists[0]!.songs[0]!.isrc).toBe('USAB12600001')
        expect(formatLabelKey('Spotify')).toBe('playlistImport.formats.spotify')
        expect(formatLabelKey('AppleMusic')).toBe('playlistImport.formats.appleMusic')
        expect(en.playlistImport.formats.spotify).toBeTruthy()
    })

    it('names the format and the failures by their codes', () => {
        expect(formatLabelKey('Csv')).toBe('playlistImport.formats.csv')
        expect(formatLabelKey('AppleMusicLibrary')).toBe('playlistImport.formats.musicLibrary')
        expect(formatLabelKey(undefined)).toBe('playlistImport.formats.m3u')
        expect(formatLabelKey('Xspf')).toBe('playlistImport.formats.xspf')
        expect(previewFailureKey('playlist.upload_not_found')).toBe(
            'playlistImport.errors.uploadExpired',
        )
        expect(previewFailureKey('playlist.import_mapping_invalid')).toBe(
            'playlistImport.errors.mappingInvalid',
        )
        expect(previewFailureKey('playlist.import_unrecognized')).toBe(
            'playlistImport.errors.unrecognized',
        )
        expect(previewFailureKey('playlist.import_empty')).toBe('playlistImport.errors.empty')
        expect(previewFailureKey('playlist.import_too_large')).toBe(
            'playlistImport.errors.tooLarge',
        )
        expect(previewFailureKey(undefined)).toBe('playlistImport.errors.previewFailed')
        expect(importFailureKey('playlist.full')).toBe('playlistImport.errors.full')
        expect(importFailureKey('server.error')).toBe('playlistImport.errors.importFailed')
    })

    it('has a text for every format the server reads', () => {
        const formats: PlaylistFileFormat[] = [
            'M3u',
            'Csv',
            'AppleMusicLibrary',
            'Tsv',
            'Json',
            'Wpl',
            'Asx',
            'Pls',
            'B4s',
            'Zpl',
            'Xspf',
            'Jspf',
        ]
        for (const format of formats) {
            const key = formatLabelKey(format).replace('playlistImport.formats.', '')
            expect((en.playlistImport.formats as Record<string, string>)[key], format).toBeTruthy()
        }
    })
})
