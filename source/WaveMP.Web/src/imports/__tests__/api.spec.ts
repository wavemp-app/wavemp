import { beforeEach, describe, expect, it, vi } from 'vitest'
import type { Import } from '@/api/generated/schema'
import { ApiError } from '@/api/problems'

const api = vi.hoisted(() => ({
    create: vi.fn(),
    append: vi.fn(),
    get: vi.fn(),
    remove: vi.fn(),
    list: vi.fn(),
}))

vi.mock('@/api/client', async () => {
    const { fakeApiClient } = await import('@/api/__tests__/fakeApiClient')
    return {
        apiClient: fakeApiClient({
            'POST /api/v1/imports/uploads': ({ body }) => api.create(body),
            'PATCH /api/v1/imports/{id}/content': (options) => api.append(options),
            'GET /api/v1/imports/{id}': ({ params }) => api.get(params?.path?.id),
            'DELETE /api/v1/imports/{id}': ({ params }) => api.remove(params?.path?.id),
            'GET /api/v1/imports': ({ params }) => api.list(params?.query),
        }),
    }
})

const { deleteImport, importPartBytes, listImports, uploadImport } = await import('../api')

function item(changes: Partial<Import> = {}): Import {
    return {
        id: 'import-1',
        origin: 'Upload',
        fileName: 'Song.flac',
        kind: 'Audio',
        sizeBytes: 0,
        receivedBytes: 0,
        status: 'Uploading',
        createdAt: '2026-12-17T10:00:00Z',
        updatedAt: '2026-12-17T10:00:00Z',
        ...changes,
    }
}

function file(size: number, name = 'Song.flac'): File {
    return new File([new Uint8Array(size)], name)
}

/** The server: takes every part at the offset it has and completes the import. */
function acceptParts(size: number): void {
    let received = 0
    api.append.mockImplementation(
        async (options: { params: { query: { offset: number } }; body: Blob }) => {
            expect(options.params.query.offset).toBe(received)
            received += options.body.size
            return item({
                sizeBytes: size,
                receivedBytes: received,
                status: received === size ? 'Queued' : 'Uploading',
            })
        },
    )
}

describe('imports api', () => {
    beforeEach(() => {
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('starts the upload with name and size and sends the file in parts with their offsets', async () => {
        const size = importPartBytes * 2 + 10
        api.create.mockResolvedValue(item({ sizeBytes: size }))
        acceptParts(size)
        const progress: number[] = []
        const started = vi.fn()

        const result = await uploadImport(file(size), {
            started,
            progress: (changed) => progress.push(changed.receivedBytes),
        })

        expect(api.create).toHaveBeenCalledWith({ fileName: 'Song.flac', sizeBytes: size })
        expect(started).toHaveBeenCalledWith(expect.objectContaining({ id: 'import-1' }))
        expect(progress).toEqual([importPartBytes, importPartBytes * 2, size])
        expect(result).toEqual({
            kind: 'uploaded',
            item: expect.objectContaining({ status: 'Queued' }),
        })
    })

    it('sends a failed part again from where the server stands', async () => {
        api.create.mockResolvedValue(item({ sizeBytes: 30 }))
        // The first part arrived but its answer was lost; the server has its bytes.
        api.append
            .mockRejectedValueOnce(new TypeError('network'))
            .mockImplementationOnce(async (options: { params: { query: { offset: number } } }) => {
                expect(options.params.query.offset).toBe(30)
                return item({ sizeBytes: 30, receivedBytes: 30, status: 'Queued' })
            })
        api.get.mockResolvedValue(item({ sizeBytes: 30, receivedBytes: 30 }))

        const result = await uploadImport(file(30))

        expect(api.get).toHaveBeenCalledWith('import-1')
        expect(result.kind).toBe('uploaded')
    })

    it('gives up after three failed parts in a row', async () => {
        api.create.mockResolvedValue(item({ sizeBytes: 30 }))
        api.append.mockRejectedValue(new TypeError('network'))
        api.get.mockResolvedValue(item({ sizeBytes: 30, receivedBytes: 10 }))

        const result = await uploadImport(file(30))

        expect(api.append).toHaveBeenCalledTimes(3)
        expect(result).toEqual({
            kind: 'failed',
            item: expect.objectContaining({ receivedBytes: 10 }),
        })
    })

    it.each([
        [new ApiError(415, undefined, { code: 'import.unsupported_format' }), 'unsupportedFormat'],
        [new ApiError(413, undefined, { code: 'import.too_large' }), 'tooLarge'],
        [
            new ApiError(400, undefined, {
                code: 'request.invalid',
                errors: [{ field: 'fileName', code: 'invalid_value' }],
            }),
            'invalidName',
        ],
        [
            new ApiError(400, undefined, {
                code: 'request.invalid',
                errors: [{ field: 'sizeBytes', code: 'out_of_range' }],
            }),
            'empty',
        ],
        [new TypeError('network'), 'error'],
    ])('names why the server did not take a file (%s)', async (error, reason) => {
        api.create.mockRejectedValue(error)

        expect(await uploadImport(file(5, 'notes.txt'))).toEqual({ kind: 'refused', reason })
        expect(api.append).not.toHaveBeenCalled()
    })

    it('stops sending parts once aborted', async () => {
        const abort = new AbortController()
        api.create.mockResolvedValue(item({ sizeBytes: importPartBytes * 3 }))
        api.append.mockImplementation(async () => {
            abort.abort()
            return item({ sizeBytes: importPartBytes * 3, receivedBytes: importPartBytes })
        })

        const result = await uploadImport(file(importPartBytes * 3), { signal: abort.signal })

        expect(api.append).toHaveBeenCalledTimes(1)
        expect(result).toEqual({ kind: 'canceled' })
    })

    it('lists the imports with the query and removes one', async () => {
        api.list.mockResolvedValue({ items: [item()], total: 1, offset: 0, limit: 50 })
        api.remove
            .mockResolvedValueOnce(undefined)
            .mockRejectedValueOnce(new ApiError(409, undefined, { code: 'import.in_progress' }))
            .mockRejectedValueOnce(new ApiError(404, undefined, { code: 'import.not_found' }))

        expect((await listImports({ offset: 0, limit: 50, mine: true }))?.total).toBe(1)
        expect(api.list).toHaveBeenCalledWith({ offset: 0, limit: 50, mine: true })
        expect(await deleteImport('import-1')).toBe('deleted')
        expect(await deleteImport('import-1')).toBe('inProgress')
        expect(await deleteImport('import-1')).toBe('notFound')
    })
})
