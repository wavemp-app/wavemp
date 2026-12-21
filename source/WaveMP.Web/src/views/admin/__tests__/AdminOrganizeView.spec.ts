import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { OrganizeAvailability } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    getOrganizeAvailability: vi.fn(),
    getOrganizeOperation: vi.fn(),
    listOrganizeOperations: vi.fn(),
    createOrganizePreview: vi.fn(),
    createOrganizeUndoPreview: vi.fn(),
    getOrganizingSettings: vi.fn(),
    listOrganizeItems: vi.fn(),
    cancelOrganizeOperation: vi.fn(),
    listOwnAlbums: vi.fn(),
    listAutoOrganizeQueue: vi.fn(),
    clearAutoOrganizeQueue: vi.fn(),
}))

vi.mock('@/admin/organizeApi', () => ({
    ...api,
    applyOrganizeOperation: vi.fn(),
    discardOrganizeOperation: vi.fn(),
}))

vi.mock('@/admin/ownAlbumApi', () => ({
    listOwnAlbums: api.listOwnAlbums,
}))

const { default: AdminOrganizeView } = await import('../AdminOrganizeView.vue')

async function mountView() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/admin/organize')
    const wrapper = mount(AdminOrganizeView, {
        attachTo: document.body,
        global: { plugins: [router, createWaveMpI18n('en')] },
    })
    await flushPromises()
    return wrapper
}

function availability(
    statuses: string[],
    activeOperationId: string | null = null,
): OrganizeAvailability {
    return {
        activeOperationId,
        sources: statuses.map((status, index) => ({
            sourceId: `s${index}`,
            name: `Source ${index + 1}`,
            status,
        })),
    } as OrganizeAvailability
}

describe('AdminOrganizeView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.listOrganizeOperations.mockResolvedValue({ items: [], total: 0 })
        api.listOwnAlbums.mockResolvedValue({ items: [], total: 0 })
        api.getOrganizingSettings.mockResolvedValue({ layoutTemplate: '{Artist}/{Title}' })
        api.listAutoOrganizeQueue.mockResolvedValue({ items: [], total: 0 })
        const dialogPrototype = HTMLDialogElement.prototype as Partial<HTMLDialogElement>
        dialogPrototype.showModal = function (this: HTMLDialogElement) {
            this.setAttribute('open', '')
        }
        dialogPrototype.close = function (this: HTMLDialogElement) {
            this.removeAttribute('open')
        }
    })

    afterEach(() => {
        const dialogPrototype = HTMLDialogElement.prototype as Partial<HTMLDialogElement>
        delete dialogPrototype.showModal
        delete dialogPrototype.close
        document.body.innerHTML = ''
    })

    it('offers own albums, the preview of the library and the log while the folder can be written', async () => {
        api.getOrganizeAvailability.mockResolvedValue(availability(['Available']))
        const wrapper = await mountView()

        expect(wrapper.get('[data-part="organize-availability"]').attributes('data-state')).toBe(
            'available',
        )
        expect(
            wrapper.find('[data-part="organize-availability"] [data-part="alert"]').exists(),
        ).toBe(false)
        expect(wrapper.findAll('[data-part="section-title"]').map((title) => title.text())).toEqual(
            ['Own albums', 'Reorganize the library', 'Automatic organizing', 'Log'],
        )
        expect(wrapper.get('[data-item="layout-template"] [data-part="path-segment"]').text()).toBe(
            '{Artist}/{Title}',
        )
        expect(
            wrapper.get('button[data-item="preview-library"]').attributes('disabled'),
        ).toBeUndefined()
        expect(wrapper.find('[data-field="organize-source"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it.each([
        ['ReadOnly', 'read-only', 'read-only'],
        ['Missing', 'missing', 'does not exist'],
        ['Inactive', 'inactive', 'switched off'],
    ])('disables organizing with the reason for a %s media folder', async (status, state, text) => {
        api.getOrganizeAvailability.mockResolvedValue(availability([status]))
        const wrapper = await mountView()

        const notice = wrapper.get('[data-part="organize-availability"]')
        expect(notice.attributes('data-state')).toBe(state)
        expect(notice.get('[data-part="alert"]').text()).toContain(text)
        expect(
            wrapper.get('button[data-item="preview-library"]').attributes('disabled'),
        ).toBeDefined()
        wrapper.unmount()
    })

    it('is busy and shows the progress while files are moved', async () => {
        api.getOrganizeAvailability.mockResolvedValue(availability(['Available'], 'run'))
        api.getOrganizeOperation.mockResolvedValue({
            id: 'run',
            kind: 'Library',
            status: 'Running',
            totalItems: 10,
            doneItems: 4,
        })
        const wrapper = await mountView()

        expect(wrapper.get('[data-part="organize-availability"]').attributes('data-state')).toBe(
            'busy',
        )
        const progress = wrapper.get('[data-part="organize-progress"]')
        expect(progress.attributes('data-state')).toBe('running')
        expect(
            wrapper.get('button[data-item="preview-library"]').attributes('disabled'),
        ).toBeDefined()

        api.cancelOrganizeOperation.mockResolvedValue({ id: 'run', status: 'Running' })
        await progress.get('button[data-item="stop"]').trigger('click')
        await flushPromises()
        expect(api.cancelOrganizeOperation).toHaveBeenCalledWith('run')
        expect(progress.attributes('data-state')).toBe('running stopping')
        wrapper.unmount()
    })

    it('names the sources that cannot be organized and lets the admin choose one', async () => {
        api.getOrganizeAvailability.mockResolvedValue(availability(['Available', 'ReadOnly']))
        const wrapper = await mountView()

        expect(wrapper.get('[data-part="organize-availability"]').attributes('data-state')).toBe(
            'available',
        )
        expect(wrapper.get('[data-part="organize-availability"]').text()).toContain('Source 2')
        const select = wrapper.get('[data-field="organize-source"] select')
        const options = select.findAll('option')
        expect(options.map((option) => option.attributes('disabled'))).toEqual([
            undefined,
            undefined,
            '',
        ])
        wrapper.unmount()
    })

    it('reports an error while loading the availability', async () => {
        api.getOrganizeAvailability.mockRejectedValue(new Error('offline'))
        const wrapper = await mountView()

        expect(wrapper.get('[data-part="organize-availability"]').attributes('data-state')).toBe(
            'error',
        )
        expect(
            wrapper.find('[data-part="organize-availability"] [data-part="alert"]').exists(),
        ).toBe(true)
        wrapper.unmount()
    })

    it('opens the preview of the library once it is computed', async () => {
        vi.useFakeTimers()
        try {
            api.getOrganizeAvailability.mockResolvedValue(availability(['Available']))
            api.createOrganizePreview.mockResolvedValue({
                id: 'p',
                kind: 'Library',
                status: 'Planning',
            })
            api.getOrganizeOperation.mockResolvedValue({
                id: 'p',
                kind: 'Library',
                status: 'Previewed',
                totalItems: 0,
            })
            api.listOrganizeItems.mockResolvedValue({ items: [], total: 0 })
            const wrapper = await mountView()

            await wrapper.get('button[data-item="preview-library"]').trigger('click')
            await flushPromises()
            expect(wrapper.get('[data-part="organize-progress"]').attributes('data-state')).toBe(
                'planning',
            )

            await vi.advanceTimersByTimeAsync(1000)
            await flushPromises()

            const dialog = wrapper.get('dialog[data-item="organize-preview"]')
            expect(dialog.attributes('open')).toBeDefined()
            expect(api.listOrganizeItems).toHaveBeenCalledWith('p', {
                filter: 'All',
                offset: 0,
                limit: 100,
            })
            wrapper.unmount()
        } finally {
            vi.useRealTimers()
        }
    })

    it('lists the songs waiting for automatic organizing and why they wait', async () => {
        api.getOrganizeAvailability.mockResolvedValue(availability(['Available']))
        api.getOrganizingSettings.mockResolvedValue({
            layoutTemplate: '{Artist}/{Title}',
            automaticOrganizing: true,
        })
        api.listAutoOrganizeQueue.mockResolvedValue({
            items: [
                {
                    trackId: 't1',
                    title: 'Song',
                    artist: { id: 'a1', name: 'Band' },
                    sourceId: 's0',
                    sourceName: 'Music',
                    directoryPath: 'Inbox',
                    baseName: 'Song',
                    trigger: 'MetadataEdit',
                    wait: 'Playing',
                    queuedAt: '2026-12-20T10:00:00Z',
                    changedAt: '2026-12-20T10:00:00Z',
                    dueAt: '2026-12-20T10:00:05Z',
                },
            ],
            total: 1,
        })
        api.clearAutoOrganizeQueue.mockResolvedValue(undefined)
        const wrapper = await mountView()

        const queue = wrapper.get('[data-part="auto-organize"]')
        expect(queue.attributes('data-state')).toBe('on')
        expect(queue.get('[data-item="auto-organize-setting"]').text()).toContain('is on')
        expect(api.listAutoOrganizeQueue).toHaveBeenCalledWith({ offset: 0, limit: 50 })
        const entry = queue.get('[data-part="auto-organize-entry"]')
        expect(entry.attributes('data-state')).toBe('playing')
        expect(entry.attributes('data-trigger')).toBe('metadata-edit')
        expect(entry.get('[data-part="auto-organize-entry-title"]').text()).toContain('Song')
        expect(entry.get('[data-field="artist"]').text()).toBe('Band')
        expect(entry.get('[data-part="badge"]').text()).toBe('Playing')
        expect(entry.get('[data-field="trigger"]').text()).toBe('Metadata edited')
        expect(entry.get('[data-field="path"]').text()).toBe('Inbox/Song')

        await queue.get('button[data-item="clear-auto-organize-queue"]').trigger('click')
        await flushPromises()

        expect(api.clearAutoOrganizeQueue).toHaveBeenCalledTimes(1)
        expect(wrapper.find('[data-part="auto-organize-entry"]').exists()).toBe(false)
        expect(
            wrapper.get('[data-item="auto-organize-queue"][data-part="empty-state"]').text(),
        ).toBe('No song is waiting.')
        expect(
            wrapper.get('button[data-item="clear-auto-organize-queue"]').attributes('disabled'),
        ).toBeDefined()
        wrapper.unmount()
    })

    it('loads the log again when songs left the queue', async () => {
        vi.useFakeTimers()
        try {
            api.getOrganizeAvailability.mockResolvedValue(availability(['Available']))
            api.getOrganizingSettings.mockResolvedValue({
                layoutTemplate: '{Artist}/{Title}',
                automaticOrganizing: false,
            })
            api.listAutoOrganizeQueue.mockResolvedValueOnce({
                items: [
                    {
                        trackId: 't1',
                        title: 'Song',
                        sourceName: 'Music',
                        directoryPath: '',
                        baseName: 'Song',
                        trigger: 'Review',
                        wait: 'Disabled',
                    },
                ],
                total: 1,
            })
            const wrapper = await mountView()
            expect(wrapper.get('[data-part="auto-organize"]').attributes('data-state')).toBe('off')
            const before = api.listOrganizeOperations.mock.calls.length

            await vi.advanceTimersByTimeAsync(5000)
            await flushPromises()

            expect(api.listAutoOrganizeQueue).toHaveBeenCalledTimes(2)
            expect(api.listOrganizeOperations.mock.calls.length).toBe(before + 1)
            wrapper.unmount()
        } finally {
            vi.useRealTimers()
        }
    })
})
