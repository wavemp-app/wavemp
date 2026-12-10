import { describe, expect, it, vi } from 'vitest'
import type { SessionTokens } from '../auth'
import { createApiClient } from '../client'
import { ApiError } from '../problems'

const baseUrl = 'http://localhost:8081'

function tokens(current: string | null = null): SessionTokens {
    return { current, onUnauthorized: vi.fn() }
}

/** A client whose server answers every request with the status, recording what it was sent. */
function clientAnswering(state: SessionTokens, status = 200, onRequest?: () => void) {
    const requests: Request[] = []
    const fetch = vi.fn(async (request: Request) => {
        requests.push(request)
        onRequest?.()
        return new Response(status === 200 ? '{}' : null, {
            status,
            headers: { 'Content-Type': 'application/json' },
        })
    })
    const client = createApiClient({ baseUrl, tokens: state, fetch, retries: 0 })
    return { client, requests, fetch }
}

describe('the session token', () => {
    it('is sent as bearer token of the current session', async () => {
        const state = tokens('abc')
        const { client, requests } = clientAnswering(state)

        await client.GET('/api/v1/users')
        state.current = 'def'
        await client.GET('/api/v1/users')

        expect(requests.map((request) => request.headers.get('Authorization'))).toEqual([
            'Bearer abc',
            'Bearer def',
        ])
    })

    it('is not sent without a session', async () => {
        const { client, requests } = clientAnswering(tokens())

        await client.GET('/api/v1/users')

        expect(requests[0]!.headers.has('Authorization')).toBe(false)
    })

    it('is never sent to another origin', async () => {
        const { client, requests } = clientAnswering(tokens('abc'))

        for (const other of [
            'http://example.com',
            'http://localhost:9999',
            'https://localhost:8081',
        ]) {
            await client.GET('/api/v1/users', { baseUrl: other })
        }

        expect(requests.map((request) => request.headers.has('Authorization'))).toEqual([
            false,
            false,
            false,
        ])
    })
})

describe('a 401 answer', () => {
    it('ends the current session', async () => {
        const state = tokens('abc')
        const { client } = clientAnswering(state, 401)

        await expect(client.GET('/api/v1/users')).rejects.toBeInstanceOf(ApiError)

        expect(state.onUnauthorized).toHaveBeenCalledOnce()
    })

    it('to an older token is ignored', async () => {
        const state = tokens('old')
        const { client } = clientAnswering(state, 401, () => {
            state.current = 'new'
        })

        await expect(client.GET('/api/v1/users')).rejects.toMatchObject({ status: 401 })

        expect(state.onUnauthorized).not.toHaveBeenCalled()
    })

    it('to a request without token is ignored', async () => {
        const state = tokens()
        const { client } = clientAnswering(state, 401)

        await expect(client.GET('/api/v1/users')).rejects.toMatchObject({ status: 401 })

        expect(state.onUnauthorized).not.toHaveBeenCalled()
    })

    it('is the only status that ends the session', async () => {
        const state = tokens('abc')

        for (const status of [403, 404, 500]) {
            const { client } = clientAnswering(state, status)
            await expect(client.GET('/api/v1/users')).rejects.toMatchObject({ status })
        }

        expect(state.onUnauthorized).not.toHaveBeenCalled()
    })
})
