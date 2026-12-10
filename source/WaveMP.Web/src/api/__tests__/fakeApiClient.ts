import { vi } from 'vitest'

/** The options of a request as the code under test passes them to the API client. */
export interface FakeRequestOptions {
    readonly params?: {
        readonly path?: Readonly<Record<string, unknown>>
        readonly query?: Readonly<Record<string, unknown>>
    }
    readonly body?: unknown
    readonly [option: string]: unknown
}

/** Answers a request with its data; throws (or rejects) to fail it like a failed answer. */
export type FakeRoute = (options: FakeRequestOptions) => unknown

type Method = 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE'

/**
 * A stand-in for the API client for tests of the code that uses it: each route answers the
 * requests of one operation, keyed like 'GET /api/v1/tracks/{id}'. The client resolves to the
 * data of the route as openapi-fetch does; a request without route fails the test.
 */
export function fakeApiClient(routes: Readonly<Record<string, FakeRoute>>) {
    const method = (name: Method) =>
        vi.fn(async (path: string, options: FakeRequestOptions = {}) => {
            const route = routes[`${name} ${path}`]
            if (!route) {
                throw new Error(`No fake route for ${name} ${path}.`)
            }

            return { data: await route(options), response: new Response(null, { status: 200 }) }
        })

    return {
        GET: method('GET'),
        POST: method('POST'),
        PUT: method('PUT'),
        PATCH: method('PATCH'),
        DELETE: method('DELETE'),
    }
}

/**
 * Lets the real API client send its requests to the answer instead of the network (until
 * vi.unstubAllGlobals) and returns the requests it sent, for tests of what goes over the wire.
 */
export function stubServer(answer: (request: Request) => Response | Promise<Response>): Request[] {
    const requests: Request[] = []
    vi.stubGlobal(
        'fetch',
        vi.fn(async (request: Request) => {
            requests.push(request.clone())
            return answer(request)
        }),
    )
    return requests
}

/** An answer of the API with Problem Details. */
export function problemAnswer(
    status: number,
    code: string,
    headers: Readonly<Record<string, string>> = {},
): Response {
    return new Response(JSON.stringify({ status, code }), {
        status,
        headers: { 'Content-Type': 'application/problem+json', ...headers },
    })
}

/** A JSON answer of the API. */
export function jsonAnswer(body: unknown, status = 200): Response {
    return new Response(JSON.stringify(body), {
        status,
        headers: { 'Content-Type': 'application/json; charset=utf-8' },
    })
}

/** Method, path and query of a request, e.g. 'GET /api/v1/tracks?offset=0'. */
export function lineOf(request: Request): string {
    const url = new URL(request.url)
    return `${request.method} ${url.pathname}${url.search}`
}
