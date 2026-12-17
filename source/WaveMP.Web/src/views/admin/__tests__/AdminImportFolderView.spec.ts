import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ImportFolderSettings, ImportFolderStatus } from '@/api/generated/schema'

const api = vi.hoisted(() => ({
    getImportFolder: vi.fn(),
    checkImportFolder: vi.fn(),
}))

vi.mock('@/admin/importFolderApi', () => api)

const { default: AdminImportFolderView } = await import('../AdminImportFolderView.vue')
const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')
const { useImportFolderSettingsStore } = await import('@/stores/importFolderSettings')

const watching: ImportFolderStatus = {
    path: '/import',
    state: 'Watching',
    fileEvents: true,
    waitingCount: 2,
    failedCount: 1,
    lastCheckedAt: '2026-12-17T10:00:00Z',
}

const saved: ImportFolderSettings = {
    enabled: true,
    pollingIntervalSeconds: 60,
    duplicateHandling: 'Review',
}

async function mountView() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/admin/import-folder')
    const settings = useImportFolderSettingsStore()
    vi.spyOn(settings, 'load').mockImplementation(async () => {
        settings.settings = { ...saved }
        settings.status = 'ready'
    })
    const update = vi.spyOn(settings, 'update').mockImplementation(async (changes) => {
        settings.settings = { ...saved, ...changes } as ImportFolderSettings
        return settings.settings
    })
    const wrapper = mount(AdminImportFolderView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, update }
}

function stat(wrapper: Awaited<ReturnType<typeof mountView>>['wrapper'], item: string) {
    return wrapper
        .get(`[data-part="stat-item"][data-item="${item}"] [data-part="stat-value"]`)
        .text()
}

describe('AdminImportFolderView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.getImportFolder.mockReset().mockResolvedValue(watching)
        api.checkImportFolder.mockReset().mockResolvedValue(undefined)
    })

    afterEach(() => {
        document.body.innerHTML = ''
    })

    it('shows the state of the import folder and its settings', async () => {
        const { wrapper } = await mountView()

        expect(wrapper.get('[data-part="view"]').attributes('data-view')).toBe(
            'admin-import-folder',
        )
        // The import folder belongs to the library page, which links to it.
        expect(wrapper.get('[data-part="admin-nav-item"][aria-current="page"]').text()).toBe(
            'Library',
        )
        const status = wrapper.get('[data-part="import-folder-status"]')
        expect(status.attributes('data-state')).toBe('watching')
        expect(status.get('[data-part="badge"]').text()).toBe('Watching')
        expect(stat(wrapper, 'path')).toBe('/import')
        expect(stat(wrapper, 'detection')).toBe('Reported at once')
        expect(stat(wrapper, 'waiting')).toBe('2')
        expect(stat(wrapper, 'failed')).toBe('1')
        expect(wrapper.get('[data-item="open-imports"]').attributes('href')).toBe('/import')
        expect(
            (wrapper.get('[data-field="import-folder-enabled"] input').element as HTMLInputElement)
                .checked,
        ).toBe(true)
        expect(
            (
                wrapper.get('[data-field="import-folder-interval"] select')
                    .element as HTMLSelectElement
            ).value,
        ).toBe('60')
        expect(
            wrapper
                .get('[data-item="import-duplicates"] [aria-checked="true"]')
                .attributes('data-item'),
        ).toBe('review')
    })

    it('tells what to do when the folder is not mounted', async () => {
        api.getImportFolder.mockResolvedValue({
            ...watching,
            state: 'Missing',
            fileEvents: false,
            lastCheckedAt: null,
        })

        const { wrapper } = await mountView()

        const status = wrapper.get('[data-part="import-folder-status"]')
        expect(status.attributes('data-state')).toBe('missing')
        expect(status.get('[data-item="hint"]').text()).toContain('/import does not exist')
        expect(stat(wrapper, 'last-check')).toBe('Not yet')
        expect(
            wrapper.get('[data-item="check-import-folder"]').attributes('disabled'),
        ).toBeDefined()
    })

    it('has the server look into the folder now', async () => {
        const { wrapper } = await mountView()
        api.getImportFolder.mockResolvedValue({ ...watching, waitingCount: 3 })

        await wrapper.get('[data-item="check-import-folder"]').trigger('click')
        await flushPromises()

        expect(api.checkImportFolder).toHaveBeenCalledOnce()
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'WaveMP looks into the import folder now.',
        )
        expect(stat(wrapper, 'waiting')).toBe('3')
    })

    it('reports a state that cannot be loaded', async () => {
        api.getImportFolder.mockRejectedValue(new Error('offline'))

        const { wrapper } = await mountView()

        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The state of the import folder could not be loaded.',
        )
        api.getImportFolder.mockResolvedValue(watching)
        await wrapper.get('[data-item="retry"]').trigger('click')
        await flushPromises()
        expect(wrapper.find('[data-part="import-folder-status"]').exists()).toBe(true)
    })

    it('saves only the changed settings and loads the state again', async () => {
        const { wrapper, update } = await mountView()

        await wrapper.get('[data-item="import-duplicates"] [data-item="skip"]').trigger('click')
        await wrapper.get('[data-field="import-folder-interval"] select').setValue('300')
        await wrapper.get('form').trigger('submit')
        await flushPromises()

        expect(update).toHaveBeenCalledWith({
            pollingIntervalSeconds: 300,
            duplicateHandling: 'Skip',
        })
        expect(wrapper.get('[data-part="form"] [data-part="alert"]').text()).toBe(
            'The settings of the import folder are saved.',
        )
        expect(api.getImportFolder).toHaveBeenCalledTimes(2)
    })

    it('marks a rejected interval', async () => {
        const { wrapper, update } = await mountView()
        update.mockRejectedValue({
            status: 400,
            code: 'request.invalid',
            errors: [{ field: 'pollingIntervalSeconds', code: 'out_of_range', min: 10, max: 3600 }],
        })

        await wrapper.get('[data-field="import-folder-enabled"] input').setValue(false)
        await wrapper.get('form').trigger('submit')
        await flushPromises()

        expect(update).toHaveBeenCalledWith({ enabled: false })
        expect(
            wrapper.get('[data-field="import-folder-interval"] [data-part="field-error"]').text(),
        ).toBe('Choose an interval between 10 seconds and one hour.')
    })
})
