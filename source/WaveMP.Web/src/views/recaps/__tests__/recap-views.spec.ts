import type { Component } from 'vue'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ListeningStatistics } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import RecapView from '../RecapView.vue'
import StatisticsView from '../StatisticsView.vue'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    getStatistics: vi.fn(),
    listRecapShares: vi.fn(),
    shareRecap: vi.fn(),
    stopSharingRecap: vi.fn(),
}))

vi.mock('@/recaps/api', () => api)

const statistics: ListeningStatistics = fixture({
    from: '2026-10-21',
    to: '2026-11-20',
    totals: fixture({
        plays: 3,
        tracks: 2,
        artists: 1,
        listeningMilliseconds: 360_000,
        activeDays: 1,
    }),
    topTracks: [
        fixture({
            plays: 2,
            track: fixture({ id: 't1', title: 'First Song', artist: { id: 'a', name: 'Nova' } }),
        }),
        fixture({
            plays: 1,
            track: fixture({ id: 't2', title: 'Second Song', artist: { id: 'a', name: 'Nova' } }),
        }),
    ],
    topArtists: [
        { plays: 3, tracks: 2, artist: { id: 'a', name: 'Nova' }, listeningMilliseconds: 0 },
    ],
    hours: [{ hour: 20, plays: 3, listeningMilliseconds: 0 }],
})

async function mountView(path: string, component: Component) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes([]) })
    await router.push(path)
    const wrapper = mount(component, {
        global: { plugins: [router, createPinia(), createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('recap pages', () => {
    const warnings: string[] = []

    beforeEach(() => {
        warnings.length = 0
        vi.spyOn(console, 'warn').mockImplementation((message: unknown) => {
            warnings.push(String(message))
        })
        api.getStatistics.mockResolvedValue(statistics)
        api.listRecapShares.mockResolvedValue({ items: [], total: 0 })
    })

    afterEach(() => {
        vi.restoreAllMocks()
        document.body.innerHTML = ''
    })

    it('shows the story of the period once', async () => {
        const wrapper = await mountView('/recap', RecapView)

        expect(api.getStatistics).toHaveBeenCalledTimes(1)
        expect(wrapper.find("[data-view='recap']").attributes('data-state')).toBe('ready')
        const slide = wrapper.find("[data-part='recap-slide']")
        expect(slide.attributes('data-kind')).toBe('intro')
        expect(wrapper.findAll("[data-part='recap-progress-segment']").length).toBeGreaterThan(3)
        expect(warnings.filter((warning) => warning.includes('recursive'))).toEqual([])
        wrapper.unmount()
    })

    it('shows the statistics with tables and charts', async () => {
        const wrapper = await mountView('/recap/statistics', StatisticsView)

        expect(api.getStatistics).toHaveBeenCalledTimes(1)
        expect(wrapper.find("[data-part='stat-item'][data-item='plays']").text()).toContain('3')
        expect(wrapper.findAll("[data-part='chart']").length).toBeGreaterThan(0)
        expect(
            wrapper.findAll("[data-item='top-tracks'] [data-part='stats-table-row']"),
        ).toHaveLength(3)
        expect(warnings.filter((warning) => warning.includes('recursive'))).toEqual([])
        wrapper.unmount()
    })
})
