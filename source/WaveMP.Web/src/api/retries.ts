// Retries of the API client. A request is sent again when the answer did not come from the API
// itself but from the way to it: a reverse proxy or the container while the service restarts
// (502, 503, 504) or a proxy that limits the requests (429), all without the Problem Details of
// the API. An answer of the API with Problem Details is final: it names its reason as a code
// (e.g. lookup.unavailable, lyrics.rate_limited with Retry-After), which the web app shows, and
// sending the request again would only keep the user waiting or ask a limited online service
// once more. Only requests that may be repeated (GET, HEAD, OPTIONS, PUT, DELETE, RFC 9110
// section 9.2.2) are retried; POST and PATCH are sent once.

export interface RetryOptions {
    /** How often a request is sent again at most; 3 by default. */
    readonly retries?: number
    /** Waits the milliseconds unless the request is aborted first; a timer by default. */
    readonly wait?: (milliseconds: number, signal: AbortSignal) => Promise<void>
}

const repeatableMethods = new Set(['GET', 'HEAD', 'OPTIONS', 'PUT', 'DELETE'])
const transientStatuses = new Set([429, 502, 503, 504])

/** The longest wait between two attempts, also if Retry-After names a longer one. */
export const maxRetryDelayMilliseconds = 30_000

function defaultWait(milliseconds: number, signal: AbortSignal): Promise<void> {
    return new Promise((resolve, reject) => {
        const aborted = () => {
            clearTimeout(timer)
            reject(signal.reason)
        }
        const timer = setTimeout(() => {
            signal.removeEventListener('abort', aborted)
            resolve()
        }, milliseconds)
        signal.addEventListener('abort', aborted, { once: true })
    })
}

/** Whether the answer came from the way to the API rather than from the API, see above. */
export function isTransient(response: Response): boolean {
    const type = response.headers.get('Content-Type')?.split(';')[0]?.trim().toLowerCase()
    return transientStatuses.has(response.status) && type !== 'application/problem+json'
}

/**
 * Milliseconds to wait before the attempt after the given one (0 for the first): Retry-After
 * (seconds or a date) if the answer has one, otherwise 1, 2, 4 ... seconds; at most
 * maxRetryDelayMilliseconds.
 */
export function retryDelay(response: Response, attempt: number, now: number = Date.now()): number {
    const header = response.headers.get('Retry-After')?.trim()
    let delay = 1000 * 2 ** attempt

    if (header && /^\d+$/.test(header)) {
        delay = Number(header) * 1000
    } else if (header && !Number.isNaN(Date.parse(header))) {
        delay = Math.max(0, Date.parse(header) - now)
    }

    return Math.min(delay, maxRetryDelayMilliseconds)
}

/** A fetch that sends repeatable requests again after transient answers, see above. */
export function createRetryingFetch(
    send: (request: Request) => Promise<Response>,
    { retries = 3, wait = defaultWait }: RetryOptions = {},
): (request: Request) => Promise<Response> {
    return async (request) => {
        const repeatable = repeatableMethods.has(request.method.toUpperCase())

        for (let attempt = 0; ; attempt++) {
            const last = !repeatable || attempt >= retries
            // The body of a request can be read once; each attempt but the last sends a copy.
            const response = await send(last ? request : request.clone())
            if (last || !isTransient(response)) {
                return response
            }

            await response.body?.cancel()
            request.signal.throwIfAborted()
            await wait(retryDelay(response, attempt), request.signal)
        }
    }
}
