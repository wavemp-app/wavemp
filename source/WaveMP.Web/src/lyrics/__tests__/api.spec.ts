import { afterEach, describe, expect, it, vi } from 'vitest'
import { jsonAnswer, lineOf, problemAnswer, stubServer } from '@/api/__tests__/fakeApiClient'
import { chooseLyrics, downloadLyrics, searchLyrics } from '../api'

describe('requests to the online lyrics service', () => {
    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('are never repeated by the client, the server already answered with the wait', async () => {
        const requests = stubServer(() =>
            problemAnswer(503, 'lyrics.rate_limited', { 'Retry-After': '30' }),
        )

        for (const request of [
            () => downloadLyrics('song'),
            () => searchLyrics('song'),
            () => chooseLyrics('song', 42),
        ]) {
            await expect(request()).rejects.toMatchObject({ status: 503 })
        }

        expect(requests.map(lineOf)).toEqual([
            'POST /api/v1/tracks/song/lyrics/download',
            'GET /api/v1/tracks/song/lyrics/online-matches',
            'PUT /api/v1/tracks/song/lyrics/online-match',
        ])
    })

    it('search with the trimmed names and choose a match by its id', async () => {
        const requests = stubServer((request) =>
            jsonAnswer(request.method === 'GET' ? { items: [] } : {}),
        )

        await searchLyrics('song', { title: ' Title ', artist: ' Artist ' })
        await chooseLyrics('song', 42).catch(() => undefined)

        expect(requests.map(lineOf)).toEqual([
            'GET /api/v1/tracks/song/lyrics/online-matches?title=Title&artist=Artist',
            'PUT /api/v1/tracks/song/lyrics/online-match',
        ])
        expect(await requests[1]!.json()).toEqual({ matchId: 42 })
    })
})
