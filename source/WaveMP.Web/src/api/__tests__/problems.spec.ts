import { describe, expect, it } from 'vitest'
import {
    ApiError,
    fieldErrorsOf,
    isUnauthorized,
    memberOf,
    problemCodeOf,
    retryAfterSecondsOf,
    statusOf,
    validationErrorsOf,
} from '../problems'

describe('ApiError', () => {
    it('carries status, headers and the members of the Problem Details of the answer', async () => {
        const error = await ApiError.fromResponse(
            new Response(JSON.stringify({ code: 'user.name_taken', status: 409, title: 'Taken' }), {
                status: 409,
                headers: { 'Content-Type': 'application/problem+json', 'X-Test': 'yes' },
            }),
        )

        expect(error).toBeInstanceOf(Error)
        expect(error.status).toBe(409)
        expect(error.headers.get('X-Test')).toBe('yes')
        expect(error.code).toBe('user.name_taken')
        expect(error.title).toBe('Taken')
        expect(problemCodeOf(error)).toBe('user.name_taken')
        expect(statusOf(error)).toBe(409)
    })

    it('keeps its own status and headers over members of the body', async () => {
        const error = await ApiError.fromResponse(
            new Response(JSON.stringify({ status: 'nope', headers: 'nope', message: 'nope' }), {
                status: 422,
                headers: { 'Content-Type': 'application/json; charset=utf-8' },
            }),
        )

        expect(error.status).toBe(422)
        expect(error.headers).toBeInstanceOf(Headers)
        expect(error.message).not.toBe('nope')
    })

    it('has no members without a JSON body', async () => {
        const answers = [
            new Response('<html>Bad gateway</html>', {
                status: 502,
                headers: { 'Content-Type': 'text/html' },
            }),
            new Response('{ broken', {
                status: 500,
                headers: { 'Content-Type': 'application/problem+json' },
            }),
            new Response(null, { status: 404 }),
        ]

        for (const answer of answers) {
            const error = await ApiError.fromResponse(answer)
            expect(error.status).toBe(answer.status)
            expect(error.code).toBeUndefined()
        }
    })
})

describe('retryAfterSecondsOf', () => {
    const withRetryAfter = (value: string) =>
        new ApiError(503, new Headers({ 'Retry-After': value }), { code: 'lookup.rate_limited' })

    it('reads the seconds of the Retry-After header', () => {
        expect(retryAfterSecondsOf(withRetryAfter('297'))).toBe(297)
        expect(retryAfterSecondsOf(withRetryAfter(' 125 '))).toBe(125)
        expect(retryAfterSecondsOf({ headers: new Headers({ 'retry-after': '60' }) })).toBe(60)
    })

    it('is undefined without a usable header', () => {
        expect(retryAfterSecondsOf(undefined)).toBeUndefined()
        expect(retryAfterSecondsOf(new Error('offline'))).toBeUndefined()
        expect(retryAfterSecondsOf(new ApiError(503))).toBeUndefined()
        expect(retryAfterSecondsOf({ headers: { 'retry-after': '60' } })).toBeUndefined()
        for (const value of ['soon', '', '-5', '1.5', 'Wed, 21 Oct 2026 07:28:00 GMT']) {
            expect(retryAfterSecondsOf(withRetryAfter(value))).toBeUndefined()
        }
    })
})

describe('problemCodeOf', () => {
    it('returns known problem codes', () => {
        expect(problemCodeOf({ code: 'user.name_taken' })).toBe('user.name_taken')
        expect(problemCodeOf({ code: 'auth.unauthorized', status: 401 })).toBe('auth.unauthorized')
    })

    it('returns undefined for anything else', () => {
        expect(problemCodeOf({ code: 'unknown.code' })).toBeUndefined()
        expect(problemCodeOf({ code: 42 })).toBeUndefined()
        expect(problemCodeOf(new TypeError('Failed to fetch'))).toBeUndefined()
        expect(problemCodeOf(null)).toBeUndefined()
        expect(problemCodeOf(undefined)).toBeUndefined()
    })
})

describe('statusOf', () => {
    it('returns the status code of failed requests', () => {
        expect(statusOf({ status: 409 })).toBe(409)
    })

    it('returns undefined for network errors', () => {
        expect(statusOf(new TypeError('Failed to fetch'))).toBeUndefined()
        expect(statusOf(null)).toBeUndefined()
    })
})

describe('isUnauthorized', () => {
    it('detects a rejected session token', () => {
        expect(isUnauthorized({ status: 401 })).toBe(true)
        expect(isUnauthorized({ code: 'auth.unauthorized' })).toBe(true)
    })

    it('ignores other errors', () => {
        expect(isUnauthorized({ status: 403, code: 'auth.forbidden' })).toBe(false)
        expect(isUnauthorized(new TypeError('Failed to fetch'))).toBe(false)
    })
})

describe('validationErrorsOf', () => {
    it('returns field, code and limits of a validation problem', () => {
        const error = {
            code: 'request.invalid',
            errors: [
                { field: 'scanIntervalMinutes', code: 'out_of_range', min: 15, max: 1440 },
                { field: '', code: 'required', min: null, max: null },
            ],
        }

        expect(validationErrorsOf(error)).toEqual([
            { field: 'scanIntervalMinutes', code: 'out_of_range', min: 15, max: 1440 },
            { field: '', code: 'required' },
        ])
    })

    it('treats unknown codes as invalid values and skips errors without a field', () => {
        const error = { errors: [{ field: 'name', code: 'too_fancy' }, { code: 'required' }, null] }

        expect(validationErrorsOf(error)).toEqual([{ field: 'name', code: 'invalid_value' }])
    })

    it('returns nothing for other errors', () => {
        expect(validationErrorsOf(new Error('offline'))).toEqual([])
        expect(validationErrorsOf({ errors: { name: ['Required'] } })).toEqual([])
        expect(validationErrorsOf(undefined)).toEqual([])
    })
})

describe('memberOf', () => {
    it('returns the top-level member of a field', () => {
        expect(memberOf('audioExtensions[2]')).toBe('audioExtensions')
        expect(memberOf('name.first')).toBe('name')
        expect(memberOf('year')).toBe('year')
        expect(memberOf('')).toBe('')
    })
})

describe('fieldErrorsOf', () => {
    it('returns the members of a validation problem with errors, each once', () => {
        const error = {
            code: 'request.invalid',
            errors: [
                { field: 'audioExtensions[1]', code: 'invalid_format' },
                { field: 'audioExtensions', code: 'max_items', max: 50 },
                { field: 'scanIntervalMinutes', code: 'out_of_range', min: 15, max: 1440 },
            ],
        }

        expect(fieldErrorsOf(error)).toEqual(['audioExtensions', 'scanIntervalMinutes'])
    })

    it('returns nothing for other errors', () => {
        expect(fieldErrorsOf(new Error('offline'))).toEqual([])
        expect(fieldErrorsOf(undefined)).toEqual([])
    })
})
