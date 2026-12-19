import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TrackMerge, TrackSplit } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import { jsonAnswer, lineOf, problemAnswer, stubServer } from '@/api/__tests__/fakeApiClient'
import {
    listTrackDistinctions,
    listTrackDuplicates,
    markTracksDistinct,
    mergeTracks,
    previewTrackMerge,
    previewTrackSplit,
    splitTrack,
    unmarkTracksDistinct,
} from '../trackMergeApi'

const merge = fixture<TrackMerge>({
    trackId: 'video',
    kind: 'AudioAndVideo',
    tracks: [],
    files: [],
})
const split = fixture<TrackSplit>({ baseName: 'Song (Video)', files: [] })

describe('requests of merging and splitting songs', () => {
    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('previews and merges songs with the files to keep', async () => {
        const requests = stubServer(() => jsonAnswer(merge))

        expect(await previewTrackMerge({ trackIds: ['audio', 'video'] })).toEqual({
            status: 'done',
            merge,
        })
        expect(
            await mergeTracks({
                trackIds: ['audio', 'video'],
                audioFileId: 'mp3',
                videoFileId: 'mkv',
            }),
        ).toEqual({ status: 'done', merge })

        expect(requests.map(lineOf)).toEqual([
            'POST /api/v1/track-merges/preview',
            'POST /api/v1/track-merges',
        ])
        expect(await requests[0]!.json()).toEqual({
            trackIds: ['audio', 'video'],
            audioFileId: null,
            videoFileId: null,
        })
        expect(await requests[1]!.json()).toEqual({
            trackIds: ['audio', 'video'],
            audioFileId: 'mp3',
            videoFileId: 'mkv',
        })
    })

    it('tells why a merge failed', async () => {
        const answers = [
            problemAnswer(400, 'request.invalid'),
            problemAnswer(404, 'track.not_found'),
            problemAnswer(404, 'track.file_not_found'),
            problemAnswer(409, 'track.sources_differ'),
            problemAnswer(409, 'track.source_unavailable'),
            problemAnswer(409, 'track.name_taken'),
            problemAnswer(409, 'track.not_movable'),
            problemAnswer(500, 'request.failed'),
        ]
        stubServer(() => answers.shift()!)

        const results = []
        for (let index = 0; index < 8; index++) {
            results.push((await mergeTracks({ trackIds: ['a', 'b'] })).status)
        }

        expect(results).toEqual([
            'invalid',
            'notFound',
            'fileNotFound',
            'sourcesDiffer',
            'sourceUnavailable',
            'nameTaken',
            'notMovable',
            'error',
        ])
    })

    it('previews and splits a song with the chosen files and name', async () => {
        const requests = stubServer(() => jsonAnswer(split))

        expect(await previewTrackSplit('song', { fileIds: [] })).toEqual({ status: 'done', split })
        expect(await splitTrack('song', { fileIds: ['mkv'], baseName: 'Song (Live)' })).toEqual({
            status: 'done',
            split,
        })

        expect(requests.map(lineOf)).toEqual([
            'POST /api/v1/tracks/song/splits/preview',
            'POST /api/v1/tracks/song/splits',
        ])
        expect(await requests[0]!.json()).toEqual({ fileIds: [], baseName: null })
        expect(await requests[1]!.json()).toEqual({ fileIds: ['mkv'], baseName: 'Song (Live)' })
    })

    it('tells why a split failed', async () => {
        const answers = [
            problemAnswer(400, 'request.invalid'),
            problemAnswer(409, 'track.split_needs_media'),
            problemAnswer(409, 'track.name_taken'),
            problemAnswer(404, 'track.not_found'),
        ]
        stubServer(() => answers.shift()!)

        const results = []
        for (let index = 0; index < 4; index++) {
            results.push((await splitTrack('song', { fileIds: ['mkv'] })).status)
        }

        expect(results).toEqual(['invalidName', 'needsMedia', 'nameTaken', 'notFound'])
    })

    it('lists duplicates and marks songs as not the same song', async () => {
        const requests = stubServer((request) =>
            request.method === 'GET'
                ? jsonAnswer({ items: [], offset: 0, limit: 100, total: 0 })
                : new Response(null, { status: 204 }),
        )

        await listTrackDuplicates('song', { offset: 0, limit: 100 })
        await listTrackDistinctions('song', { offset: 0, limit: 100 })
        await markTracksDistinct('song', 'other')
        await unmarkTracksDistinct('song', 'other')

        expect(requests.map(lineOf)).toEqual([
            'GET /api/v1/tracks/song/duplicates?offset=0&limit=100',
            'GET /api/v1/tracks/song/distinctions?offset=0&limit=100',
            'PUT /api/v1/tracks/song/distinctions/other',
            'DELETE /api/v1/tracks/song/distinctions/other',
        ])
    })
})
