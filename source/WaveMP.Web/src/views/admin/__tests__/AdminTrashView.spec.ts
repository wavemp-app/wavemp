import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { TrashedFile, TrashSummary } from '@/api/generated/schema'

const api = vi.hoisted(() => ({
    listTrashedFiles: vi.fn(),
    getTrashSummary: vi.fn(),
    restoreTrashedFile: vi.fn(),
    deleteTrashedFile: vi.fn(),
    emptyTrash: vi.fn(),
}))

vi.mock('@/admin/trashApi', async (importOriginal) => ({
    ...(await importOriginal<typeof import('@/admin/trashApi')>()),
    ...api,
}))

const { default: AdminTrashView } = await import('../AdminTrashView.vue')
const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')
const { useTrashSettingsStore } = await import('@/stores/trashSettings')

const trashedAt = '2026-12-10T08:00:00Z'

const cover: TrashedFile = {
    id: 'file-1',
    sourceId: 'music',
    sourceName: 'Music',
    originalPath: 'Band/Album/cover.png',
    fileName: 'cover.png',
    directoryPath: 'Band/Album',
    sizeBytes: 2_000_000,
    reason: 'Replaced',
    trashedAt,
    expiresAt: '2027-01-09T08:00:00Z',
}

const song: TrashedFile = {
    ...cover,
    id: 'file-2',
    originalPath: 'Loose.mp3',
    fileName: 'Loose.mp3',
    directoryPath: '',
    sizeBytes: 1_000_000,
    reason: 'Unknown',
}

const summary: TrashSummary = { count: 2, totalSizeBytes: 3_000_000, retentionDays: 30 }

async function mountView() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/admin/trash')
    const settings = useTrashSettingsStore()
    vi.spyOn(settings, 'load').mockImplementation(async () => {
        settings.settings = { retentionDays: 30 }
        settings.status = 'ready'
    })
    const update = vi.spyOn(settings, 'update').mockImplementation(async (changes) => {
        settings.settings = { retentionDays: changes.retentionDays ?? 30 }
        return settings.settings
    })
    const wrapper = mount(AdminTrashView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, update }
}

function button(wrapper: Awaited<ReturnType<typeof mountView>>['wrapper'], text: string) {
    const found = wrapper.findAll('button').find((candidate) => candidate.text() === text)
    expect(found, text).toBeDefined()
    return found!
}

describe('AdminTrashView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.listTrashedFiles.mockReset().mockResolvedValue({ items: [cover, song], total: 2 })
        api.getTrashSummary.mockReset().mockResolvedValue(summary)
        api.restoreTrashedFile.mockReset().mockResolvedValue('restored')
        api.deleteTrashedFile.mockReset().mockResolvedValue('deleted')
        api.emptyTrash.mockReset().mockResolvedValue({ deletedCount: 2, failedCount: 0 })
    })

    afterEach(() => {
        document.body.innerHTML = ''
    })

    it('shows the state of the trash, its files and its settings', async () => {
        const { wrapper } = await mountView()

        expect(wrapper.get('[data-part="view"]').attributes('data-view')).toBe('admin-trash')
        // The trash belongs to the library page, which links to it.
        expect(wrapper.get('[data-part="admin-nav-item"][aria-current="page"]').text()).toBe(
            'Library',
        )
        expect(
            wrapper.findAll('section[data-part="section"]').map((s) => s.attributes('data-item')),
        ).toEqual(['status', 'trash', 'settings'])
        const status = wrapper.get('[data-part="trash-status"]')
        expect(status.attributes('data-state')).toBe('filled')
        expect(status.get('[data-item="files"] [data-part="stat-value"]').text()).toBe('2')
        expect(status.get('[data-item="size"] [data-part="stat-value"]').text()).toBe('3 MB')
        expect(status.get('[data-item="retention"] [data-part="stat-value"]').text()).toBe('30')
        const items = wrapper.findAll('[data-part="trash-item"]')
        expect(items.map((item) => item.attributes('data-kind'))).toEqual(['replaced', 'unknown'])
        expect(items[0]!.get('[data-part="trash-name"]').text()).toBe('cover.png')
        expect(items[0]!.get('[data-part="trash-path"]').text()).toBe('Band/Album')
        expect(items[1]!.get('[data-part="trash-path"]').text()).toBe('/')
        expect(items[0]!.get('[data-part="badge"]').text()).toBe('Replaced')
        expect(items[0]!.get('[data-item="source"]').text()).toBe('Media folder: Music')
        expect(items[0]!.get('[data-item="size"]').text()).toBe('2 MB')
        expect(items[0]!.get('[data-item="expires-at"]').text()).toMatch(/^Deleted for good: Jan/)
        expect(api.listTrashedFiles).toHaveBeenCalledWith({
            offset: 0,
            limit: 100,
            sort: 'TrashedAt',
        })
        expect((wrapper.get('select').element as HTMLSelectElement).value).toBe('30')
        wrapper.unmount()
    })

    it('sorts the files by size', async () => {
        const { wrapper } = await mountView()

        await wrapper
            .get('[data-item="trash-sort"] [data-part="segment"][data-item="size"]')
            .trigger('click')
        await flushPromises()

        expect(api.listTrashedFiles).toHaveBeenLastCalledWith({
            offset: 0,
            limit: 100,
            sort: 'Size',
        })
        wrapper.unmount()
    })

    it('restores a file and loads the trash again', async () => {
        const { wrapper } = await mountView()

        await wrapper.get('[data-part="trash-item"] [data-item="restore-file"]').trigger('click')
        await flushPromises()

        expect(api.restoreTrashedFile).toHaveBeenCalledWith('file-1')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'Band/Album/cover.png is back in its folder. The next scan adds it to the library again.',
        )
        expect(api.listTrashedFiles).toHaveBeenCalledTimes(2)
        expect(api.getTrashSummary).toHaveBeenCalledTimes(2)
        wrapper.unmount()
    })

    it('tells why a file cannot be restored', async () => {
        api.restoreTrashedFile.mockResolvedValue('targetExists')
        const { wrapper } = await mountView()

        await wrapper.get('[data-part="trash-item"] [data-item="restore-file"]').trigger('click')
        await flushPromises()

        const alert = wrapper.get('[data-part="alert"]')
        expect(alert.text()).toBe(
            'Another file is at Band/Album/cover.png. Move or rename it first, then restore again.',
        )
        wrapper.unmount()
    })

    it('deletes a file for good after naming it', async () => {
        const { wrapper } = await mountView()

        await wrapper.findAll('[data-item="delete-file"]')[1]!.trigger('click')
        expect(wrapper.get('[data-part="dialog-title"]').text()).toBe('Delete for good')
        expect(
            wrapper.get('[data-item="delete-trashed-file"] [data-part="dialog-body"]').text(),
        ).toContain('Loose.mp3 (1 MB)')
        await wrapper.get('[data-item="confirm-delete-file"]').trigger('click')
        await flushPromises()

        expect(api.deleteTrashedFile).toHaveBeenCalledWith('file-2')
        expect(wrapper.get('[data-part="alert"]').text()).toBe('Loose.mp3 is deleted for good.')
        wrapper.unmount()
    })

    it('empties the trash after naming how many files and how much is deleted', async () => {
        const { wrapper } = await mountView()

        await wrapper.get('[data-item="empty-trash"][data-part="button"]').trigger('click')
        expect(wrapper.get('[data-item="empty-trash"] [data-part="dialog-body"]').text()).toContain(
            'Files: 2, total size: 3 MB.',
        )
        await button(wrapper, 'Delete all').trigger('click')
        await flushPromises()

        expect(api.emptyTrash).toHaveBeenCalledTimes(1)
        expect(wrapper.get('[data-part="alert"]').text()).toBe('The trash is empty.')
        wrapper.unmount()
    })

    it('shows an empty trash without the button that empties it', async () => {
        api.listTrashedFiles.mockResolvedValue({ items: [], total: 0 })
        api.getTrashSummary.mockResolvedValue({ count: 0, totalSizeBytes: 0, retentionDays: 30 })
        const { wrapper } = await mountView()

        expect(wrapper.get('[data-part="trash-status"]').attributes('data-state')).toBe('empty')
        expect(
            wrapper.get('[data-item="empty-trash"][data-part="button"]').attributes('disabled'),
        ).toBeDefined()
        expect(wrapper.get('[data-part="empty-state"]').text()).toBe('The trash is empty.')
        expect(wrapper.find('[data-part="trash-list"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('saves the days a file is kept', async () => {
        const { wrapper, update } = await mountView()

        await wrapper.get('select').setValue('7')
        await wrapper.get('form').trigger('submit')
        await flushPromises()

        expect(update).toHaveBeenCalledWith({ retentionDays: 7 })
        expect(api.getTrashSummary).toHaveBeenCalledTimes(2)
        wrapper.unmount()
    })

    it('offers to load the trash again after an error', async () => {
        api.getTrashSummary.mockRejectedValueOnce(new Error('offline'))
        api.listTrashedFiles.mockRejectedValueOnce(new Error('offline'))
        const { wrapper } = await mountView()

        expect(wrapper.findAll('[data-part="alert"]')[0]!.text()).toBe(
            'The trash could not be loaded.',
        )
        await wrapper.get('[data-item="status"] [data-item="retry"]').trigger('click')
        await flushPromises()

        expect(wrapper.find('[data-part="trash-status"]').exists()).toBe(true)
        expect(wrapper.findAll('[data-part="trash-item"]')).toHaveLength(2)
        wrapper.unmount()
    })
})
