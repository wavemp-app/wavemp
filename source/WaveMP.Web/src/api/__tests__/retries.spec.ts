import { describe, expect, it, vi } from 'vitest'
import { createRetryingFetch, isTransient, maxRetryDelayMilliseconds, retryDelay } from '../retries'

const url = 'https://wavemp.test/api/v1/tracks'

function answer(status: number, headers: Record<string, string> = {}): Response {
    return new Response(status === 204 ? null : 'answer', { status, headers })
}

/** A fetch that gives the answers in turn, recording the requests and the waits. */
function sending(...answers: Response[]) {
    const requests: Request[] = []
    const waits: number[] = []
    const send = vi.fn(async (request: Request) => {
        requests.push(request)
        return answers.shift() ?? answer(200)
    })
    const fetch = createRetryingFetch(send, {
        wait: async (milliseconds) => {
            waits.push(milliseconds)
        },
    })
    return { fetch, requests, waits }
}

describe('a transient answer', () => {
    it('comes from the way to the API, without Problem Details', () => {
        for (const status of [429, 502, 503, 504]) {
            expect(isTransient(answer(status))).toBe(true)
            expect(isTransient(answer(status, { 'Content-Type': 'text/html' }))).toBe(true)
        }
    })

    it('is no answer of the API itself or another status', () => {
        const problem = { 'Content-Type': 'application/problem+json; charset=utf-8' }

        expect(isTransient(answer(503, problem))).toBe(false)
        expect(isTransient(answer(429, problem))).toBe(false)
        for (const status of [200, 400, 401, 404, 409, 500]) {
            expect(isTransient(answer(status))).toBe(false)
        }
    })
})

describe('the wait before the next attempt', () => {
    it('doubles from one second', () => {
        expect([0, 1, 2].map((attempt) => retryDelay(answer(503), attempt))).toEqual([
            1000, 2000, 4000,
        ])
    })

    it('follows Retry-After in seconds or as a date', () => {
        const now = Date.parse('2026-10-21T07:28:00Z')

        expect(retryDelay(answer(429, { 'Retry-After': '7' }), 0)).toBe(7000)
        expect(
            retryDelay(answer(503, { 'Retry-After': 'Wed, 21 Oct 2026 07:28:05 GMT' }), 0, now),
        ).toBe(5000)
        expect(
            retryDelay(answer(503, { 'Retry-After': 'Wed, 21 Oct 2026 07:27:00 GMT' }), 0, now),
        ).toBe(0)
    })

    it('is never longer than the limit', () => {
        expect(retryDelay(answer(429, { 'Retry-After': '3600' }), 0)).toBe(
            maxRetryDelayMilliseconds,
        )
        expect(retryDelay(answer(503), 10)).toBe(maxRetryDelayMilliseconds)
    })
})

describe('the retrying fetch', () => {
    it('sends a repeatable request again after transient answers', async () => {
        const { fetch, requests, waits } = sending(answer(503), answer(502), answer(200))

        const response = await fetch(new Request(url))

        expect(response.status).toBe(200)
        expect(requests).toHaveLength(3)
        expect(waits).toEqual([1000, 2000])
    })

    it('gives up after three retries with the last answer', async () => {
        const { fetch, requests } = sending(answer(504), answer(504), answer(504), answer(504))

        const response = await fetch(new Request(url))

        expect(response.status).toBe(504)
        expect(requests).toHaveLength(4)
    })

    it('sends the body of a repeated PUT with every attempt', async () => {
        const { fetch, requests } = sending(answer(503), answer(204))

        await fetch(new Request(url, { method: 'PUT', body: '{"name":"Mix"}' }))

        expect(await Promise.all(requests.map((request) => request.text()))).toEqual([
            '{"name":"Mix"}',
            '{"name":"Mix"}',
        ])
    })

    it('sends POST and PATCH once', async () => {
        for (const method of ['POST', 'PATCH']) {
            const { fetch, requests } = sending(answer(503))

            const response = await fetch(new Request(url, { method, body: '{}' }))

            expect(response.status).toBe(503)
            expect(requests).toHaveLength(1)
        }
    })

    it('takes an answer of the API with Problem Details as final', async () => {
        const problem = answer(503, { 'Content-Type': 'application/problem+json' })
        const { fetch, requests } = sending(problem)

        const response = await fetch(new Request(url))

        expect(response.status).toBe(503)
        expect(requests).toHaveLength(1)
    })

    it('stops waiting when the request is aborted', async () => {
        const controller = new AbortController()
        const send = vi.fn(async () => answer(503))
        const fetch = createRetryingFetch(send)

        const pending = fetch(new Request(url, { signal: controller.signal }))
        await vi.waitFor(() => expect(send).toHaveBeenCalledOnce())
        controller.abort()

        await expect(pending).rejects.toMatchObject({ name: 'AbortError' })
        expect(send).toHaveBeenCalledOnce()
    })
})
