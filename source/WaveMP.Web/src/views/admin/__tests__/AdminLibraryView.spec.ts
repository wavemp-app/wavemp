import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import AdminJobsView from '../AdminJobsView.vue'
import AdminLibraryView from '../AdminLibraryView.vue'
import type { Scan } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import { useJobsStore } from '@/stores/jobs'
import { useLibrarySettingsStore } from '@/stores/librarySettings'
import { useMediaSourcesStore } from '@/stores/mediaSources'
import { useScansStore } from '@/stores/scans'
import { fixture } from '@/api/__tests__/fixtures'

vi.mock('@/lyrics/lookupApi', () => ({
    getLyricsLookupSummary: vi.fn().mockResolvedValue({
        notFoundCount: 2,
        instrumentalCount: 1,
        lookUpAgainAfterMinutes: 43_200,
    }),
    forgetLyricsLookups: vi.fn(),
}))

vi.mock('@/library/onlineMetadata', () => ({
    getOnlineMetadataSettings: vi.fn().mockResolvedValue({
        enabled: false,
        musicBrainzUrl: 'https://musicbrainz.org',
        coverArtArchiveUrl: 'https://coverartarchive.org',
        musicBrainzRequestIntervalMilliseconds: 1000,
    }),
    updateOnlineMetadataSettings: vi.fn(),
}))

vi.mock('@/library/artistPictureApi', () => ({
    getArtistPictureSettings: vi.fn().mockResolvedValue({
        onlineLookupEnabled: false,
        fanartTvApiKeySet: false,
    }),
    updateArtistPictureSettings: vi.fn(),
}))

vi.mock('@/searchLinks/api', () => ({
    getSearchServiceSettings: vi.fn().mockResolvedValue({
        services: [{ service: 'YouTube', hidden: false }],
    }),
    updateSearchServiceSettings: vi.fn(),
}))

vi.mock('@/admin/organizeApi', () => ({
    getOrganizingSettings: vi.fn().mockResolvedValue({
        layoutTemplate: '{AlbumArtist}/{Album}/{TrackNumber:00} {Title}',
    }),
    previewLayoutTemplate: vi.fn().mockResolvedValue({ isValid: true, errors: [], paths: [] }),
    updateOrganizingSettings: vi.fn(),
}))

const finished: Scan = fixture({
    id: 'done',
    status: 'Succeeded',
    trigger: 'Manual',
    queuedAt: new Date(Date.UTC(2026, 10, 11, 9, 30)).toISOString(),
    statistics: fixture({ filesFound: 12, tracksTotal: 4 }),
    issues: [],
})
const running: Scan = fixture({
    id: 'run',
    status: 'Running',
    progress: fixture({ phase: 'Discovering' }),
})

async function mountView(component: unknown, path: string) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push(path)
    const settings = useLibrarySettingsStore()
    vi.spyOn(settings, 'load').mockImplementation(async () => {
        settings.settings = fixture({ scanIntervalMinutes: 360, fileWatcherEnabled: true })
        settings.status = 'ready'
    })
    const sources = useMediaSourcesStore()
    vi.spyOn(sources, 'load').mockImplementation(async () => {
        sources.sources = [
            fixture({
                id: 'media',
                name: 'Media',
                path: '/media',
                followsMediaPath: true,
                isActive: true,
                isAvailable: true,
                isWatched: true,
                trackCount: 4,
                fileCount: 12,
            }),
        ]
        sources.status = 'ready'
    })
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    const wrapper = mount(component as any, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('AdminLibraryView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        vi.useFakeTimers()
    })

    afterEach(() => {
        vi.useRealTimers()
    })

    it('shows the scan, the last result, the history and the settings', async () => {
        const scans = useScansStore()
        vi.spyOn(scans, 'loadCurrent').mockResolvedValue(null)
        vi.spyOn(scans, 'loadHistory').mockImplementation(async () => {
            scans.history = [finished]
            scans.historyTotal = 1
            scans.status = 'ready'
        })

        const wrapper = await mountView(AdminLibraryView, '/admin/library')

        expect(
            wrapper.get('[data-view="admin-library"]').find('[data-part="admin-nav"]').exists(),
        ).toBe(true)
        expect(wrapper.findAll('[data-part="section-title"]').map((title) => title.text())).toEqual(
            [
                'Media folders',
                'Scan',
                'History',
                'Settings',
                'File layout',
                'Lyrics lookup',
                'Services and keys',
                'Online search for album info',
                'Artist pictures online',
                'Search on services',
                'Clean up unused files',
                'Trash',
                'Import folder',
            ],
        )
        expect(
            wrapper.get('[data-item="services"] a[data-item="open-services"]').attributes('href'),
        ).toBe('/admin/services')
        expect(
            wrapper.get('[data-item="trash"] a[data-item="open-trash"]').attributes('href'),
        ).toBe('/admin/trash')
        expect(
            wrapper
                .get('[data-item="import-folder"] a[data-item="open-import-folder"]')
                .attributes('href'),
        ).toBe('/admin/import-folder')
        expect(wrapper.get('[data-part="scan-status"]').attributes('data-state')).toBe('idle')
        expect(wrapper.find('[data-part="stat-list"]').exists()).toBe(true)
        expect(wrapper.findAll('[data-part="run-item"]')).toHaveLength(1)
        expect(wrapper.get('[data-part="source-item"]').attributes('data-state')).toBe(
            'active watched media-path',
        )
        expect(wrapper.find('form[data-part="form"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('starts a scan, follows it and shows the result when it has finished', async () => {
        const scans = useScansStore()
        const loadCurrent = vi.spyOn(scans, 'loadCurrent').mockImplementationOnce(async () => {
            scans.current = null
            return null
        })
        vi.spyOn(scans, 'loadHistory').mockImplementation(async () => {
            scans.status = 'ready'
        })
        vi.spyOn(scans, 'start').mockImplementation(async () => {
            scans.current = running
            return 'started'
        })
        const wrapper = await mountView(AdminLibraryView, '/admin/library')

        await wrapper.get('[data-part="scan-status"] button').trigger('click')
        await flushPromises()
        expect(wrapper.get('[data-part="scan-status"]').attributes('data-state')).toBe('running')

        loadCurrent.mockImplementation(async () => {
            scans.current = null
            return null
        })
        await vi.advanceTimersByTimeAsync(1100)
        await flushPromises()

        expect(wrapper.get('[data-part="scan-status"]').attributes('data-state')).toBe('idle')
        expect(scans.loadHistory).toHaveBeenCalledTimes(3)
        wrapper.unmount()
    })

    it('follows the scan the server starts after a media folder was switched on', async () => {
        const scans = useScansStore()
        const loadCurrent = vi.spyOn(scans, 'loadCurrent').mockResolvedValue(null)
        vi.spyOn(scans, 'loadHistory').mockResolvedValue()
        const sources = useMediaSourcesStore()
        const update = vi.spyOn(sources, 'update').mockResolvedValue(
            fixture({
                id: 'media',
                name: 'Media',
                isActive: false,
            }),
        )
        const wrapper = await mountView(AdminLibraryView, '/admin/library')

        await wrapper.get('[data-part="source-actions"] [data-item="toggle"]').trigger('click')
        await flushPromises()

        expect(update).toHaveBeenCalledWith('media', { isActive: false })
        expect(wrapper.text()).toContain('Media is switched off. Its songs stay in the library.')
        expect(loadCurrent).toHaveBeenCalledTimes(2)
        wrapper.unmount()
    })

    it('reports a scan that is already running', async () => {
        const scans = useScansStore()
        vi.spyOn(scans, 'loadCurrent').mockResolvedValue(null)
        vi.spyOn(scans, 'loadHistory').mockResolvedValue()
        vi.spyOn(scans, 'start').mockResolvedValue('alreadyRunning')
        const wrapper = await mountView(AdminLibraryView, '/admin/library')

        await wrapper.get('[data-part="scan-status"] button').trigger('click')
        await flushPromises()

        expect(wrapper.text()).toContain('A scan is already running.')
        wrapper.unmount()
    })
})

describe('AdminJobsView', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
    })

    it('lists the jobs and runs one', async () => {
        const jobs = useJobsStore()
        vi.spyOn(jobs, 'load').mockImplementation(async () => {
            jobs.jobs = [{ id: 'library-scan', state: 'Idle', intervalMinutes: 360 }]
            jobs.status = 'ready'
        })
        const run = vi.spyOn(jobs, 'run').mockResolvedValue('alreadyRunning')

        const wrapper = await mountView(AdminJobsView, '/admin/jobs')
        await wrapper.get('[data-part="job-actions"] button').trigger('click')
        await flushPromises()

        expect(wrapper.find('[data-part="admin-nav"]').exists()).toBe(true)
        expect(wrapper.get('[data-part="job-name"]').text()).toBe('Library scan')
        expect(run).toHaveBeenCalledWith('library-scan')
        expect(wrapper.text()).toContain('This job is already running.')
        wrapper.unmount()
    })
})
