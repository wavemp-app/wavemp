import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import type {
    LibraryCleanup,
    LibraryCleanupCategorySummary,
    LibraryCleanupFile,
} from '@/api/generated/schema'
import {
    getLibraryCleanup,
    listLibraryCleanupFiles,
    removeLibraryCleanupFiles,
} from '@/admin/libraryCleanupApi'
import { createWaveMpI18n } from '@/i18n'
import LibraryCleanupDialog from '../LibraryCleanupDialog.vue'

vi.mock('@/admin/libraryCleanupApi', () => ({
    getLibraryCleanup: vi.fn(),
    listLibraryCleanupFiles: vi.fn(),
    removeLibraryCleanupFiles: vi.fn(),
}))

function category(
    name: LibraryCleanupCategorySummary['category'],
    fileCount: number,
    totalSizeBytes: number,
    removals: LibraryCleanupCategorySummary['removals'] = ['Trash'],
): LibraryCleanupCategorySummary {
    return {
        category: name,
        fileCount,
        totalSizeBytes,
        isPreselected: name !== 'UnknownFiles',
        removals,
    }
}

const overview: LibraryCleanup = {
    categories: [
        category('UnusedPictures', 2, 2048),
        category('UnusedLyrics', 0, 0),
        category('Cache', 3, 3000, ['Clear']),
        category('UnknownFiles', 1, 500),
    ],
    fileCount: 6,
    totalSizeBytes: 5548,
    checkedAt: '2026-12-20T10:00:00Z',
}

function file(path: string): LibraryCleanupFile {
    return {
        path,
        sourceId: 'source',
        sourceName: 'Music',
        sizeBytes: 1024,
        modifiedAt: '2026-12-01T10:00:00Z',
        removal: 'Trash',
    }
}

let wrapper: VueWrapper | null = null

async function mountDialog() {
    wrapper = mount(LibraryCleanupDialog, {
        props: { open: false },
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

function categoryItem(view: VueWrapper, token: string) {
    return view.get(`[data-part="cleanup-category"][data-item="${token}"]`)
}

describe('LibraryCleanupDialog', () => {
    beforeEach(() => {
        vi.mocked(getLibraryCleanup).mockResolvedValue(overview)
    })

    afterEach(() => {
        wrapper?.unmount()
        wrapper = null
        vi.clearAllMocks()
    })

    it('lists every category with its files and size and selects what the server preselects', async () => {
        const view = await mountDialog()

        expect(view.get('[data-part="dialog"]').attributes('data-state')).toBe('select')
        expect(view.get('[data-part="cleanup-total"]').text()).toContain('Files: 6, 5.5 kB')
        expect(
            view
                .findAll('[data-part="cleanup-category"]')
                .map((item) => [item.attributes('data-item'), item.attributes('data-state')]),
        ).toEqual([
            ['unused-pictures', 'selected'],
            ['unused-lyrics', undefined],
            ['cache', 'selected'],
            ['unknown-files', undefined],
        ])
        const pictures = categoryItem(view, 'unused-pictures')
        expect(pictures.get('[data-part="label"][data-item="amount"]').text()).toBe(
            'Files: 2, 2 kB',
        )
        expect(pictures.get('[data-item="removals"]').text()).toBe('Into the trash')
        const lyrics = categoryItem(view, 'unused-lyrics')
        expect(lyrics.attributes('data-empty')).toBe('true')
        expect(lyrics.get('input').attributes('disabled')).toBeDefined()
        expect(lyrics.find('[data-item="toggle-files"]').exists()).toBe(false)
    })

    it('expands a category to its files and loads the next page on demand', async () => {
        vi.mocked(listLibraryCleanupFiles)
            .mockResolvedValueOnce({ items: [file('A/1.jpg')], offset: 0, limit: 50, total: 2 })
            .mockResolvedValueOnce({ items: [file('A/2.jpg')], offset: 1, limit: 50, total: 2 })
        const view = await mountDialog()
        const pictures = categoryItem(view, 'unused-pictures')

        await pictures.get('[data-item="toggle-files"]').trigger('click')
        await flushPromises()

        const toggle = pictures.get('[data-item="toggle-files"]')
        expect(toggle.attributes('aria-expanded')).toBe('true')
        expect(pictures.get('[data-part="cleanup-files"]').attributes('id')).toBe(
            toggle.attributes('aria-controls'),
        )
        expect(pictures.get('[data-part="cleanup-file"] [data-item="source"]').text()).toBe(
            'Media folder: Music',
        )
        await pictures.get('[data-item="more-files"]').trigger('click')
        await flushPromises()

        expect(vi.mocked(listLibraryCleanupFiles).mock.calls).toEqual([
            ['UnusedPictures', 0, 50],
            ['UnusedPictures', 1, 50],
        ])
        expect(
            pictures
                .findAll('[data-part="cleanup-file"] [data-part="file-path"]')
                .map((p) => p.text()),
        ).toEqual(['A/1.jpg', 'A/2.jpg'])
        expect(pictures.find('[data-item="more-files"]').exists()).toBe(false)
    })

    it('removes only the selected categories after the confirmation and shows what went', async () => {
        vi.mocked(removeLibraryCleanupFiles).mockResolvedValue({
            status: 'done',
            result: {
                categories: [
                    {
                        category: 'UnusedPictures',
                        removedCount: 1,
                        removedSizeBytes: 1024,
                        failedCount: 1,
                    },
                    {
                        category: 'UnknownFiles',
                        removedCount: 1,
                        removedSizeBytes: 500,
                        failedCount: 0,
                    },
                ],
                removedCount: 2,
                removedSizeBytes: 1524,
                failedCount: 1,
            },
        })
        const view = await mountDialog()
        await categoryItem(view, 'cache').get('input').setValue(false)
        await categoryItem(view, 'unknown-files').get('input').setValue(true)

        await view.get('[data-item="continue-cleanup"]').trigger('click')

        expect(view.get('[data-part="dialog"]').attributes('data-state')).toBe('confirm')
        expect(
            view
                .findAll('[data-part="cleanup-summary-item"]')
                .map((item) => item.get('[data-item="category"]').text()),
        ).toEqual(['Unused pictures', 'Unknown files'])
        expect(removeLibraryCleanupFiles).not.toHaveBeenCalled()

        await view.get('[data-item="confirm-cleanup"]').trigger('click')
        await flushPromises()

        expect(removeLibraryCleanupFiles).toHaveBeenCalledWith(['UnusedPictures', 'UnknownFiles'])
        expect(view.get('[data-part="dialog"]').attributes('data-state')).toBe('result')
        expect(
            view
                .findAll('[data-part="cleanup-result"]')
                .map((item) => [item.attributes('data-item'), item.attributes('data-state')]),
        ).toEqual([
            ['unused-pictures', 'partial'],
            ['unknown-files', 'done'],
        ])
        expect(view.get('[data-item="failed"]').text()).toBe('Not removed: 1')
        expect(view.emitted('removed')).toHaveLength(1)
    })

    it('offers no removal without a selected category', async () => {
        const view = await mountDialog()
        await categoryItem(view, 'unused-pictures').get('input').setValue(false)
        await categoryItem(view, 'cache').get('input').setValue(false)

        expect(view.get('[data-item="continue-cleanup"]').attributes('disabled')).toBeDefined()
    })

    it('stays on the confirmation with the reason while a scan runs', async () => {
        vi.mocked(removeLibraryCleanupFiles).mockResolvedValue({ status: 'busy' })
        const view = await mountDialog()
        await view.get('[data-item="continue-cleanup"]').trigger('click')

        await view.get('[data-item="confirm-cleanup"]').trigger('click')
        await flushPromises()

        expect(view.get('[data-part="dialog"]').attributes('data-state')).toBe('confirm')
        expect(view.get('[data-part="alert"]').text()).toContain(
            'A scan or a move of files is running',
        )
        expect(view.emitted('removed')).toBeUndefined()
    })

    it('offers to try again when the folders could not be looked at', async () => {
        vi.mocked(getLibraryCleanup).mockRejectedValueOnce(new Error('offline'))
        const view = await mountDialog()

        expect(view.get('[data-part="dialog"]').attributes('data-state')).toBe('error')
        await view.get('[data-item="retry-cleanup"]').trigger('click')
        await flushPromises()

        expect(view.get('[data-part="dialog"]').attributes('data-state')).toBe('select')
    })
})
