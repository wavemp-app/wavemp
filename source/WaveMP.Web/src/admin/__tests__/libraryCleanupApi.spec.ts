import { afterEach, describe, expect, it, vi } from 'vitest'
import { jsonAnswer, lineOf, problemAnswer, stubServer } from '@/api/__tests__/fakeApiClient'
import {
    getLibraryCleanup,
    listLibraryCleanupFiles,
    removeLibraryCleanupFiles,
} from '../libraryCleanupApi'

const result = {
    categories: [{ category: 'Cache', removedCount: 3, removedSizeBytes: 300, failedCount: 0 }],
    removedCount: 3,
    removedSizeBytes: 300,
    failedCount: 0,
}

describe('requests of the clean-up of the library', () => {
    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('counts the categories, pages their files and removes the selected ones', async () => {
        const requests = stubServer((request) =>
            jsonAnswer(
                request.method === 'POST'
                    ? result
                    : request.url.includes('/files')
                      ? { items: [], total: 0, offset: 50, limit: 50 }
                      : { categories: [], fileCount: 0, totalSizeBytes: 0, checkedAt: '' },
            ),
        )

        await getLibraryCleanup()
        await listLibraryCleanupFiles('UnusedPictures', 50, 50)
        expect(await removeLibraryCleanupFiles(['UnusedPictures', 'Cache'])).toEqual({
            status: 'done',
            result,
        })

        expect(requests.map(lineOf)).toEqual([
            'GET /api/v1/library-cleanup',
            'GET /api/v1/library-cleanup/files?category=UnusedPictures&offset=50&limit=50',
            'POST /api/v1/library-cleanup/removals',
        ])
        expect(await requests[2]!.json()).toEqual({ categories: ['UnusedPictures', 'Cache'] })
    })

    it('tells a removal refused while a scan runs from other failures', async () => {
        stubServer(() => problemAnswer(409, 'cleanup.busy'))
        expect(await removeLibraryCleanupFiles(['Cache'])).toEqual({ status: 'busy' })

        stubServer(() => problemAnswer(400, 'request.invalid'))
        expect(await removeLibraryCleanupFiles(['Cache'])).toEqual({ status: 'error' })
    })
})
