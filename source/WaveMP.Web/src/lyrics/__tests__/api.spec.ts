import { describe, expect, it, vi } from 'vitest'
import { RetryHandlerOptions } from '@microsoft/kiota-http-fetchlibrary'

const client = vi.hoisted(() => {
    const get = vi.fn().mockResolvedValue(undefined)
    const post = vi.fn().mockResolvedValue(undefined)
    const put = vi.fn().mockResolvedValue(undefined)
    const lyrics = { download: { post }, onlineMatches: { get }, onlineMatch: { put } }
    return {
        get,
        post,
        put,
        apiClient: { api: { v1: { tracks: { byId: () => ({ lyrics }) } } } },
    }
})

vi.mock('@/api/client', () => ({ apiClient: client.apiClient }))
import { chooseLyrics, downloadLyrics, searchLyrics } from '../api'

describe('requests to the online lyrics service', () => {
    it('are never repeated by the client, the server already answered with the wait', async () => {
        await downloadLyrics('song')
        await searchLyrics('song')
        await searchLyrics('song', { title: ' Title ', artist: ' Artist ' })
        await chooseLyrics('song', 42)

        const configurations = [
            ...client.post.mock.calls.map((call) => call[0]),
            ...client.get.mock.calls.map((call) => call[0]),
            ...client.put.mock.calls.map((call) => call[1]),
        ]
        expect(configurations).toHaveLength(4)
        for (const configuration of configurations) {
            const retry = configuration.options[0]
            expect(retry).toBeInstanceOf(RetryHandlerOptions)
            expect(retry.maxRetries).toBe(0)
        }
        expect(client.get.mock.calls[1]![0].queryParameters).toEqual({
            title: 'Title',
            artist: 'Artist',
        })
        expect(client.put.mock.calls[0]![0]).toEqual({ matchId: 42 })
    })
})
