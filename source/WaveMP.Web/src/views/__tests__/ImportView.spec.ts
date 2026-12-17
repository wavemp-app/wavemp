import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Import } from '@/api/generated/schema'

const api = vi.hoisted(() => ({
    listImports: vi.fn(),
    deleteImport: vi.fn(),
    uploadImport: vi.fn(),
}))

vi.mock('@/imports/api', async (importOriginal) => ({
    ...(await importOriginal<typeof import('@/imports/api')>()),
    ...api,
}))

const { default: ImportView } = await import('../ImportView.vue')
const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')
const { useDevicesStore } = await import('@/stores/devices')
const { useSessionStore } = await import('@/stores/session')

function item(id: string, changes: Partial<Import> = {}): Import {
    return {
        id,
        origin: 'Upload',
        userId: 'anna',
        fileName: `${id}.flac`,
        kind: 'Audio',
        sizeBytes: 10,
        receivedBytes: 10,
        status: 'Imported',
        createdAt: '2026-12-17T10:00:00Z',
        updatedAt: '2026-12-17T10:00:00Z',
        ...changes,
    }
}

async function mountView(role: 'Admin' | 'User' = 'User') {
    useSessionStore().$patch({
        token: 'token',
        sessionId: 'session',
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        profile: {
            id: 'anna',
            name: 'Anna',
            initials: 'A',
            color: '#2e7d32',
            role,
            isBuiltIn: false,
            hasPin: false,
            avatarVersion: null,
            avatarPresetId: null,
        },
        permissions: ['ImportFiles'],
    })
    const devices = useDevicesStore()
    let listener: ((changed: Import) => void) | null = null
    const stop = vi.fn()
    vi.spyOn(devices, 'onImportChanged').mockImplementation((callback) => {
        listener = callback
        return stop
    })
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/import')
    const wrapper = mount(ImportView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, change: (changed: Import) => listener?.(changed), stop }
}

describe('ImportView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.listImports.mockResolvedValue({ items: [item('old')], total: 1, offset: 0, limit: 50 })
    })

    it('lists the imports and follows their changes live', async () => {
        const { wrapper, change, stop } = await mountView()

        expect(wrapper.get('[data-part="view"]').attributes('data-view')).toBe('media-import')
        expect(wrapper.find('[data-item="import-scope"]').exists()).toBe(false)
        expect(
            wrapper.findAll('[data-part="media-import-name"]').map((name) => name.text()),
        ).toEqual(['old.flac'])

        change(item('old', { status: 'Rejected', errorCode: 'unreadable' }))
        await flushPromises()

        expect(wrapper.get('[data-part="media-import-item"]').attributes('data-state')).toBe(
            'rejected',
        )
        wrapper.unmount()
        expect(stop).toHaveBeenCalled()
    })

    it('uploads chosen files and names the files the server did not take', async () => {
        api.uploadImport
            .mockResolvedValueOnce({ kind: 'uploaded', item: item('song', { status: 'Queued' }) })
            .mockResolvedValueOnce({ kind: 'refused', reason: 'unsupportedFormat' })
        const { wrapper } = await mountView()
        const input = wrapper.get('[data-part="media-import-drop"] input[type="file"]')
        const files = [new File(['a'], 'song.flac'), new File(['b'], 'notes.txt')]
        Object.defineProperty(input.element, 'files', { value: files })

        await input.trigger('change')
        await flushPromises()

        expect(api.uploadImport.mock.calls.map((call) => (call[0] as File).name)).toEqual([
            'song.flac',
            'notes.txt',
        ])
        expect(
            wrapper.findAll('[data-part="media-import-name"]').map((name) => name.text()),
        ).toEqual(['song.flac', 'old.flac'])
        const refusal = wrapper.get('[data-part="media-import-refusal"]')
        expect(refusal.text()).toContain(
            'notes.txt: This is not an audio or video file WaveMP plays.',
        )
        await refusal.get('[data-item="dismiss"]').trigger('click')
        expect(wrapper.find('[data-part="media-import-refusals"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('tells when an import cannot be removed while the server works on it', async () => {
        api.deleteImport.mockResolvedValue('inProgress')
        const { wrapper } = await mountView()

        await wrapper.get('[data-item="remove-import"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="alert"]').text()).toContain(
            'old.flac is being imported right now and cannot be removed.',
        )
        wrapper.unmount()
    })

    it('links admins only to the import folder', async () => {
        const { wrapper } = await mountView()

        expect(wrapper.find('[data-item="open-import-folder"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('lets admins choose between the imports of every profile and their own', async () => {
        const { wrapper } = await mountView('Admin')

        expect(
            wrapper
                .get('[data-item="import-folder"] a[data-item="open-import-folder"]')
                .attributes('href'),
        ).toBe('/admin/import-folder')
        await wrapper.get('[data-item="import-scope"] [data-item="mine"]').trigger('click')
        await flushPromises()

        expect(api.listImports).toHaveBeenLastCalledWith({ offset: 0, limit: 50, mine: true })
        wrapper.unmount()
    })

    it('shows an empty list and a failed load', async () => {
        api.listImports.mockResolvedValueOnce({ items: [], total: 0, offset: 0, limit: 50 })
        const { wrapper } = await mountView()
        expect(wrapper.get('[data-part="empty-state"]').text()).toBe('No imports yet.')
        wrapper.unmount()

        setActivePinia(createPinia())
        api.listImports.mockRejectedValueOnce(new Error('offline'))
        const failed = await mountView()
        expect(failed.wrapper.get('[data-part="empty-state"]').text()).toContain(
            'The imports could not be loaded.',
        )
        failed.wrapper.unmount()
    })
})
