// Errors of the API client. Every answer outside 2xx rejects with an ApiError (see client.ts): it
// carries the status code, the headers and the members of the Problem Details (RFC 9457) of the
// server, among them the machine-readable code. Network errors carry none of them.

import {
    problemCodeValues,
    validationErrorCodeValues,
    type ProblemCode,
    type ValidationError,
    type ValidationErrorCode,
    type ValidationProblem,
} from './generated/schema'

const problemCodes = new Set<string>(problemCodeValues)
const validationErrorCodes = new Set<string>(validationErrorCodeValues)
const problemContentTypes = new Set(['application/problem+json', 'application/json'])

/**
 * A failed request: the status code and the headers of the answer and, if the answer had a JSON
 * body, its members (code, errors, title ...). The message is an internal text for logs only.
 */
export class ApiError extends Error {
    /** Members of the Problem Details, e.g. code and errors of a validation problem. */
    readonly [member: string]: unknown

    constructor(
        readonly status: number,
        readonly headers: Headers = new Headers(),
        problem: Readonly<Record<string, unknown>> | null = null,
    ) {
        super(
            `The API answered ${status}${typeof problem?.code === 'string' ? ` (${problem.code})` : ''}.`,
        )
        this.name = 'ApiError'
        if (problem) {
            for (const [member, value] of Object.entries(problem)) {
                if (!(member in this)) {
                    Object.defineProperty(this, member, { value, enumerable: true })
                }
            }
        }
    }

    /** The error of a failed answer, with the members of its JSON body if it has one. */
    static async fromResponse(response: Response): Promise<ApiError> {
        const type = response.headers.get('Content-Type')?.split(';')[0]?.trim().toLowerCase()
        let problem: Record<string, unknown> | null = null

        if (type && problemContentTypes.has(type)) {
            try {
                const body: unknown = await response.json()
                problem = isRecord(body) ? body : null
            } catch {
                problem = null
            }
        }

        return new ApiError(response.status, response.headers, problem)
    }
}

function isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value)
}

/** Machine-readable code of a Problem Details error, or undefined. */
export function problemCodeOf(error: unknown): ProblemCode | undefined {
    const code = (error as { code?: unknown } | null | undefined)?.code
    return typeof code === 'string' && problemCodes.has(code) ? (code as ProblemCode) : undefined
}

/** HTTP status code of a failed request, or undefined for network errors. */
export function statusOf(error: unknown): number | undefined {
    const status = (error as { status?: unknown } | null | undefined)?.status
    return typeof status === 'number' ? status : undefined
}

/**
 * Seconds of the Retry-After header of a failed request, or undefined without a usable header: a
 * lockout after wrong PINs, or an online service that limits the requests (*.rate_limited).
 */
export function retryAfterSecondsOf(error: unknown): number | undefined {
    const headers = (error as { headers?: unknown } | null | undefined)?.headers
    if (!(headers instanceof Headers)) {
        return undefined
    }

    const raw = headers.get('Retry-After')?.trim() ?? ''
    const seconds = raw === '' ? Number.NaN : Number(raw)
    return Number.isInteger(seconds) && seconds >= 0 ? seconds : undefined
}

/** True if the server rejected the session token. */
export function isUnauthorized(error: unknown): boolean {
    return statusOf(error) === 401 || problemCodeOf(error) === 'auth.unauthorized'
}

/** A field error of a validation problem with a known code; unknown codes become invalid_value. */
export interface FieldError {
    /** JSON name of the member or name of the query parameter; empty for the body as a whole. */
    readonly field: string
    readonly code: ValidationErrorCode
    readonly min?: number
    readonly max?: number
}

/**
 * The errors of a validation problem (400, request.invalid): field, code and limits. The server
 * sends no texts; validationMessage (src/i18n/validation.ts) translates the codes.
 */
export function validationErrorsOf(error: unknown): FieldError[] {
    const errors = (error as Partial<ValidationProblem> | null | undefined)?.errors
    if (!Array.isArray(errors)) {
        return []
    }

    return errors.filter(isFieldError).map((item) => ({
        field: item.field,
        code:
            typeof item.code === 'string' && validationErrorCodes.has(item.code)
                ? item.code
                : 'invalid_value',
        ...(typeof item.min === 'number' ? { min: item.min } : {}),
        ...(typeof item.max === 'number' ? { max: item.max } : {}),
    }))
}

/**
 * The top-level member of a field, e.g. "audioExtensions" for "audioExtensions[2]" or "name" for
 * "name.first".
 */
export function memberOf(field: string): string {
    return field.split(/[.[]/, 1)[0] ?? ''
}

/** The top-level members of a validation problem that have errors, each once. */
export function fieldErrorsOf(error: unknown): string[] {
    return [...new Set(validationErrorsOf(error).map((item) => memberOf(item.field)))]
}

function isFieldError(item: unknown): item is ValidationError {
    return typeof (item as ValidationError | null | undefined)?.field === 'string'
}
