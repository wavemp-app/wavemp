import { afterEach, describe, expect, it, vi } from 'vitest'
import type { TrackDeletion } from '@/api/generated/schema'
import { jsonAnswer, lineOf, problemAnswer, stubServer } from '@/api/__tests__/fakeApiClient'
import { deleteTrack, previewTrackDeletion } from '../trackDeletionApi'

const deletion: TrackDeletion = {
    trackId: 'song',
    deletesSong: false,
    files: [{ id: 'mp3', relativePath: 'Band/Song.mp3', kind: 'Audio', sizeBytes: 2000 }],
    totalSizeBytes: 2000,
    remainingFileCount: 1,
    playCount: 0,
    ratingCount: 0,
    playlistEntryCount: 0,
    favoriteCount: 0,
}

describe('requests of the deletion of songs', () => {
    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('previews and deletes the whole song or files of it', async () => {
        const requests = stubServer(() => jsonAnswer(deletion))

        expect(await previewTrackDeletion('song')).toEqual({ status: 'done', deletion })
        expect(await previewTrackDeletion('song', ['mp3'])).toEqual({ status: 'done', deletion })
        expect(await deleteTrack('song')).toEqual({ status: 'done', deletion })
        expect(await deleteTrack('song', ['mp3'])).toEqual({ status: 'done', deletion })

        expect(requests.map(lineOf)).toEqual([
            'GET /api/v1/tracks/song/deletion-preview',
            'POST /api/v1/tracks/song/file-deletions/preview',
            'DELETE /api/v1/tracks/song',
            'POST /api/v1/tracks/song/file-deletions',
        ])
        expect(await requests[1]!.json()).toEqual({ fileIds: ['mp3'] })
        expect(await requests[3]!.json()).toEqual({ fileIds: ['mp3'] })
    })

    it('tells why a deletion failed', async () => {
        const answers = [
            problemAnswer(404, 'track.not_found'),
            problemAnswer(404, 'track.file_not_found'),
            problemAnswer(409, 'track.source_unavailable'),
            problemAnswer(409, 'track.not_deletable'),
            problemAnswer(500, 'request.failed'),
        ]
        stubServer(() => answers.shift()!)

        const results = []
        for (let index = 0; index < 5; index++) {
            results.push((await deleteTrack('song', ['mp3'])).status)
        }

        expect(results).toEqual([
            'notFound',
            'fileNotFound',
            'sourceUnavailable',
            'notDeletable',
            'error',
        ])
    })
})
