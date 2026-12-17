import { afterEach, describe, expect, it, vi } from 'vitest'
import { jsonAnswer, lineOf, problemAnswer, stubServer } from '@/api/__tests__/fakeApiClient'
import {
    deleteTrashedFile,
    emptyTrash,
    getTrashSummary,
    isTrashSort,
    listTrashedFiles,
    restoreTrashedFile,
    trashSorts,
} from '../trashApi'

describe('requests of the trash', () => {
    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('lists, counts and empties the trash, the largest files first when sorted by size', async () => {
        const requests = stubServer((request) =>
            jsonAnswer(
                request.method === 'DELETE'
                    ? { deletedCount: 2, failedCount: 0 }
                    : { items: [], total: 0, offset: 0, limit: 100 },
            ),
        )

        await listTrashedFiles({ offset: 0, limit: 100, sort: 'TrashedAt' })
        await listTrashedFiles({ offset: 100, limit: 100, sort: 'Size' })
        await getTrashSummary()
        expect(await emptyTrash()).toEqual({ deletedCount: 2, failedCount: 0 })

        expect(requests.map(lineOf)).toEqual([
            'GET /api/v1/trash/files?offset=0&limit=100&sort=TrashedAt',
            'GET /api/v1/trash/files?direction=Desc&offset=100&limit=100&sort=Size',
            'GET /api/v1/trash/summary',
            'DELETE /api/v1/trash/files',
        ])
    })

    it('restores a file and tells why it could not', async () => {
        const answers = [
            new Response(null, { status: 204 }),
            problemAnswer(409, 'trash.target_exists'),
            problemAnswer(409, 'trash.file_missing'),
            problemAnswer(409, 'trash.source_unavailable'),
            problemAnswer(404, 'trash.file_not_found'),
            problemAnswer(409, 'trash.not_writable'),
        ]
        const requests = stubServer(() => answers.shift()!)

        const results = []
        for (let index = 0; index < 6; index++) {
            results.push(await restoreTrashedFile('file-1'))
        }

        expect(results).toEqual([
            'restored',
            'targetExists',
            'fileMissing',
            'sourceUnavailable',
            'notFound',
            'error',
        ])
        expect(lineOf(requests[0]!)).toBe('POST /api/v1/trash/files/file-1/restorations')
    })

    it('deletes a file for good and tells why it could not', async () => {
        const answers = [
            new Response(null, { status: 204 }),
            problemAnswer(404, 'trash.file_not_found'),
            problemAnswer(409, 'trash.source_unavailable'),
            problemAnswer(409, 'trash.not_writable'),
        ]
        const requests = stubServer(() => answers.shift()!)

        const results = []
        for (let index = 0; index < 4; index++) {
            results.push(await deleteTrashedFile('file-1'))
        }

        expect(results).toEqual(['deleted', 'notFound', 'sourceUnavailable', 'error'])
        expect(lineOf(requests[0]!)).toBe('DELETE /api/v1/trash/files/file-1')
    })

    it('knows the sort orders of the list', () => {
        expect(trashSorts.map((option) => option.item)).toEqual(['trashed-at', 'path', 'size'])
        expect(isTrashSort('Size')).toBe(true)
        expect(isTrashSort('Name')).toBe(false)
    })
})
