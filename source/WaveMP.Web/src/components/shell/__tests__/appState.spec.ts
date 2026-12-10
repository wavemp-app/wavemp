// The states of the app part (THEMING.md, "data-state"): sidebar-collapsed lets themes change the
// header beside the collapsed sidebar without :has() on the whole app.
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'

vi.mock('@/library/api', () => ({ fetchAlbumCover: vi.fn(), fetchTrackCover: vi.fn() }))
vi.mock('@/player/api', () => ({
    getPlayback: vi.fn(),
    getVideoPlayback: vi.fn(),
    recordPlay: vi.fn(),
    recordSkip: vi.fn(() => Promise.resolve()),
    getRadioTracks: vi.fn(),
    reportNowPlaying: vi.fn(),
    getPlaybackState: vi.fn(() => Promise.resolve(null)),
    savePlaybackState: vi.fn(() => Promise.resolve()),
    clearPlaybackState: vi.fn(() => Promise.resolve()),
}))

const { default: AppShell } = await import('../AppShell.vue')
const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')
const { useHealthStore } = await import('@/stores/health')
const { useSessionStore } = await import('@/stores/session')

function stubDesktop(desktop: boolean): void {
    vi.stubGlobal(
        'matchMedia',
        (query: string) =>
            ({
                matches: query === '(width >= 64rem)' && desktop,
                addEventListener: () => undefined,
                removeEventListener: () => undefined,
            }) as unknown as MediaQueryList,
    )
}

/** The shell on a page, its areas replaced by empty stand-ins. */
async function mountShell(path: string) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push(path)
    useHealthStore().check = vi.fn(() => Promise.resolve())
    const wrapper = mount(AppShell, {
        global: {
            plugins: [router, createWaveMpI18n('en')],
            stubs: {
                AppHeader: true,
                AppToolbar: true,
                AppSidebar: true,
                AppTransport: true,
                AppBottomNav: true,
                ContextMenuHost: true,
                ShortcutOverview: true,
                CompactPlayer: true,
            },
        },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, router }
}

describe('state of the app', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
    })

    afterEach(() => {
        vi.unstubAllGlobals()
        document.body.innerHTML = ''
    })

    it('names the collapsed sidebar on the desktop', async () => {
        stubDesktop(true)
        useSessionStore().sidebarCollapsed = true
        const { wrapper } = await mountShell('/library')

        expect(wrapper.get('[data-part="app"]').attributes('data-state')).toBe('sidebar-collapsed')
    })

    it('has no state while the sidebar is expanded and on phones', async () => {
        stubDesktop(true)
        const { wrapper } = await mountShell('/library')
        expect(wrapper.get('[data-part="app"]').attributes('data-state')).toBeUndefined()
        wrapper.unmount()

        stubDesktop(false)
        useSessionStore().sidebarCollapsed = true
        const phone = await mountShell('/library')
        expect(phone.wrapper.get('[data-part="app"]').attributes('data-state')).toBeUndefined()
    })
})
