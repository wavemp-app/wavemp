// Authentication of the API client with the token of the current session. The session store
// sets the token; every request to the own server sends it as bearer token. A 401 answer to a
// request with the current token means that the session has ended (switched on another device,
// profile deleted, expired), so the session store is told to forget it.

import type { Middleware } from 'openapi-fetch'

export interface SessionTokens {
    /** Bearer token of the current session; null without a selected profile. */
    current: string | null
    /** Called when the server rejects the current token. */
    onUnauthorized: (() => void) | null
}

/** Token of the current session, shared by the API client and the session store. */
export const sessionTokens: SessionTokens = { current: null, onUnauthorized: null }

const bearerPrefix = /^Bearer\s+/i

/**
 * Middleware of the API client that sends the session token, but only to the origin of the API,
 * and reports a rejected token to the session store.
 */
export function sessionAuthentication(
    baseUrl: string,
    tokens: SessionTokens = sessionTokens,
): Middleware {
    const origin = new URL(baseUrl).origin

    return {
        onRequest({ request }) {
            if (tokens.current && new URL(request.url).origin === origin) {
                request.headers.set('Authorization', `Bearer ${tokens.current}`)
            }

            return request
        },
        onResponse({ request, response }) {
            const sent = request.headers.get('Authorization')?.replace(bearerPrefix, '')

            // Only the current token ends the session: a late answer to a request with an old
            // token (e.g. sent before switching the profile) must not end the new session.
            if (response.status === 401 && sent && sent === tokens.current) {
                tokens.onUnauthorized?.()
            }

            return undefined
        },
    }
}
