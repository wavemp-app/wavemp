// The API client of the web app: openapi-fetch with the types that openapi-typescript generates
// from the OpenAPI document (src/api/generated/schema.ts, npm run generate:api). Every request of
// the web app goes through it, so this is the one place of
// - the base URL: the web app is served by the WaveMP service itself, so the API lives on the same
//   origin,
// - the session token (auth.ts),
// - failed answers: every answer outside 2xx rejects with an ApiError that carries the status, the
//   headers and the members of the Problem Details (problems.ts), so callers only see the data,
// - retries of answers the API did not give itself (retries.ts).

import createClient, { type Client, type Middleware } from 'openapi-fetch'
import { sessionAuthentication, sessionTokens, type SessionTokens } from './auth'
import type { operations, paths } from './generated/schema'
import { ApiError } from './problems'
import { createRetryingFetch, type RetryOptions } from './retries'

export type ApiClient = Client<paths>

/** The query parameters of an operation of the API, by its operationId (e.g. 'ListTracks'). */
export type QueryOf<Operation extends keyof operations> = NonNullable<
    operations[Operation]['parameters']['query']
>

export interface ApiClientOptions extends RetryOptions {
    /** Origin of the API; the origin of the page by default. */
    readonly baseUrl?: string
    /** Token of the session; the one of the session store by default. */
    readonly tokens?: SessionTokens
    /** Sends a request; the fetch of the browser by default (looked up for every request). */
    readonly fetch?: (request: Request) => Promise<Response>
}

/** Rejects every answer outside 2xx with an ApiError. */
const failedAnswers: Middleware = {
    async onResponse({ response }) {
        if (!response.ok) {
            throw await ApiError.fromResponse(response)
        }

        return undefined
    },
}

/** Creates the API client generated from the OpenAPI document (see the top of this file). */
export function createApiClient(options: ApiClientOptions = {}): ApiClient {
    const baseUrl = options.baseUrl ?? window.location.origin
    const send = options.fetch ?? ((request: Request) => globalThis.fetch(request))
    const client = createClient<paths>({
        baseUrl,
        fetch: createRetryingFetch(send, options),
    })

    // The answers pass the middleware in the reverse order: the session sees a 401 before it
    // becomes an error.
    client.use(failedAnswers, sessionAuthentication(baseUrl, options.tokens ?? sessionTokens))
    return client
}

export const apiClient = createApiClient()
