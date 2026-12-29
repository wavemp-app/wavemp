import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { PlayerViewMode, Track } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import { fullscreenControlsDuration } from '@/composables/useFullscreen'
import { createWaveMpI18n } from '@/i18n'
import type { StageView } from '@/player/videoSync'
import { createRoutes } from '@/router/routes'
import { shortcutRegistry } from '@/shortcuts/defaults'
import { useContextMenuStore } from '@/stores/contextMenu'
import { visualizationDependencies } from '@/visualization/modules'
import { FakeClock, FakeModule, fakeAnalyser } from '@/visualization/__tests__/fakes'
import NowPlayingStage from '../NowPlayingStage.vue'

// The full screen of the video and the visualization on the stage of Now Playing: entered with
// their buttons, the song menu, the key F or a double click; left with the close button of its
// controls, Escape, F, another view or a song without a video. jsdom has no Fullscreen API, like
// the iPhone, so the stage takes the own full screen of the app.

vi.mock('@/library/api', () => ({ fetchAlbumCover: vi.fn(), fetchTrackCover: vi.fn() }))

function track(hasVideo: boolean, id = 'a'): Track {
    return fixture({
        id,
        title: 'A',
        hasAudio: true,
        hasVideo,
        hasCover: false,
        artist: { id: 'band', name: 'Band' },
    })
}

function mountStage(props: {
    track: Track
    mode: PlayerViewMode
    view: StageView
    covered?: boolean
}) {
    const pinia = createPinia()
    setActivePinia(pinia)
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    return mount(NowPlayingStage, {
        props: { audio: fakeAnalyser(), ...props },
        global: { plugins: [pinia, createWaveMpI18n('en'), router] },
        attachTo: document.body,
    })
}

type Wrapper = ReturnType<typeof mountStage>

function container(wrapper: Wrapper, part: 'video-stage' | 'visualization') {
    return wrapper.get(`[data-part="${part}"]`)
}

function controls(wrapper: Wrapper) {
    return wrapper.find('[data-part="fullscreen-controls"]')
}

function press(key: string): KeyboardEvent {
    const event = new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true })
    document.body.dispatchEvent(event)
    return event
}

function keydown(event: KeyboardEvent): void {
    shortcutRegistry.handle(event)
}

describe('full screen on the stage of Now Playing', () => {
    const original = { ...visualizationDependencies }
    let module: FakeModule

    beforeEach(() => {
        vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] })
        module = new FakeModule()
        visualizationDependencies.module = () => module
        visualizationDependencies.clock = new FakeClock()
        visualizationDependencies.devicePixelRatio = () => 1
        document.addEventListener('keydown', keydown)
    })

    afterEach(() => {
        document.removeEventListener('keydown', keydown)
        Object.assign(visualizationDependencies, original)
        vi.useRealTimers()
        document.body.innerHTML = ''
    })

    it('shows the video in the own full screen with its button and leaves with the close button', async () => {
        const wrapper = mountStage({ track: track(true), mode: 'Video', view: 'video' })
        const stage = container(wrapper, 'video-stage')
        expect(stage.attributes('data-fullscreen')).toBeUndefined()
        expect(controls(wrapper).exists()).toBe(false)

        await stage.get('[data-part="btn-fullscreen"]').trigger('click')
        await flushPromises()

        expect(stage.attributes()).toMatchObject({
            'data-state': 'fullscreen',
            'data-fullscreen': 'own',
            'data-controls': 'shown',
        })
        expect(controls(wrapper).attributes('data-state')).toBe('shown')
        // The button of the stage gives way to the controls of the full screen.
        expect(stage.get('[data-part="btn-fullscreen"]').attributes('hidden')).toBeDefined()

        await controls(wrapper).get('[data-part="btn-fullscreen-close"]').trigger('click')
        await flushPromises()

        expect(stage.attributes('data-fullscreen')).toBeUndefined()
        expect(stage.attributes('data-state')).toBeUndefined()
        expect(controls(wrapper).exists()).toBe(false)
        wrapper.unmount()
    })

    it('hides the controls after a few seconds and shows them again with a tap', async () => {
        const wrapper = mountStage({ track: track(true), mode: 'Video', view: 'video' })
        const stage = container(wrapper, 'video-stage')
        await stage.get('[data-part="btn-fullscreen"]').trigger('click')
        await flushPromises()

        vi.advanceTimersByTime(fullscreenControlsDuration)
        await flushPromises()
        expect(controls(wrapper).attributes('data-state')).toBe('hidden')
        expect(stage.attributes('data-controls')).toBe('hidden')

        await stage.get('[data-part="video"]').trigger('pointerdown', { pointerType: 'touch' })
        expect(controls(wrapper).attributes('data-state')).toBe('shown')

        vi.advanceTimersByTime(fullscreenControlsDuration)
        await flushPromises()
        expect(controls(wrapper).attributes('data-state')).toBe('hidden')

        // A touch that moves does not count, a mouse that moves does.
        await stage.trigger('pointermove', { pointerType: 'touch' })
        expect(controls(wrapper).attributes('data-state')).toBe('hidden')
        await stage.trigger('pointermove', { pointerType: 'mouse' })
        expect(controls(wrapper).attributes('data-state')).toBe('shown')
        wrapper.unmount()
    })

    it('enters and leaves with the key F and leaves with Escape', async () => {
        const wrapper = mountStage({ track: track(true), mode: 'Video', view: 'video' })
        const stage = container(wrapper, 'video-stage')

        press('f')
        await flushPromises()
        expect(stage.attributes('data-fullscreen')).toBe('own')
        press('f')
        await flushPromises()
        expect(stage.attributes('data-fullscreen')).toBeUndefined()

        press('f')
        await flushPromises()
        expect(stage.attributes('data-fullscreen')).toBe('own')
        expect(press('Escape').defaultPrevented).toBe(true)
        await flushPromises()
        expect(stage.attributes('data-fullscreen')).toBeUndefined()
        wrapper.unmount()
    })

    it('enters with the entry of the song menu, which waits behind the full screen', async () => {
        const wrapper = mountStage({ track: track(true), mode: 'Video', view: 'video' })
        const menu = useContextMenuStore()

        await wrapper.get('[data-part="stage-views"]').trigger('contextmenu')
        const target = menu.request?.target
        expect(target?.type === 'song' && target.nowPlaying?.fullscreen).toMatchObject({
            available: true,
            active: false,
        })
        if (target?.type === 'song') {
            target.nowPlaying?.fullscreen.toggle()
        }
        await flushPromises()
        expect(container(wrapper, 'video-stage').attributes('data-fullscreen')).toBe('own')

        // In full screen the menu would lie behind the picture: it does not open.
        const sequence = menu.request?.sequence
        await wrapper.get('[data-part="stage-views"]').trigger('contextmenu')
        expect(menu.request?.sequence).toBe(sequence)
        wrapper.unmount()
    })

    it('leaves the full screen when the view changes or the song has no video', async () => {
        const wrapper = mountStage({ track: track(true), mode: 'Video', view: 'video' })
        await container(wrapper, 'video-stage').get('[data-part="btn-fullscreen"]').trigger('click')
        await flushPromises()

        // The next song with a video stays in full screen.
        await wrapper.setProps({ track: track(true, 'b') })
        await flushPromises()
        expect(container(wrapper, 'video-stage').attributes('data-fullscreen')).toBe('own')

        await wrapper.setProps({ view: 'cover' })
        await flushPromises()
        expect(container(wrapper, 'video-stage').attributes('data-fullscreen')).toBeUndefined()

        await wrapper.setProps({ view: 'video' })
        await container(wrapper, 'video-stage').get('[data-part="btn-fullscreen"]').trigger('click')
        await flushPromises()
        await wrapper.setProps({ track: track(false, 'c'), view: 'cover' })
        await flushPromises()
        expect(wrapper.find('[data-part="video-stage"]').exists()).toBe(false)
        expect(document.querySelector('[data-fullscreen]')).toBeNull()
        wrapper.unmount()
    })

    it('shows the visualization in full screen with its button, a double click and F', async () => {
        const wrapper = mountStage({
            track: track(false),
            mode: 'Visualization',
            view: 'visualization',
        })
        await module.finishLoad()
        await flushPromises()
        const visualization = container(wrapper, 'visualization')

        await wrapper
            .get('[data-part="visualization-controls"] [data-part="btn-fullscreen"]')
            .trigger('click')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBe('own')
        expect(visualization.attributes('data-state')).toContain('fullscreen')
        expect(controls(wrapper).find('[data-part="btn-system-fullscreen"]').exists()).toBe(false)

        // A double click on the close button closes once, not twice.
        await controls(wrapper).get('[data-part="btn-fullscreen-close"]').trigger('dblclick')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBe('own')
        await controls(wrapper).get('[data-part="btn-fullscreen-close"]').trigger('click')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBeUndefined()

        await visualization.trigger('dblclick')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBe('own')
        await visualization.trigger('dblclick')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBeUndefined()

        press('f')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBe('own')
        press('Escape')
        await flushPromises()
        expect(visualization.attributes('data-fullscreen')).toBeUndefined()
        wrapper.unmount()
    })

    it('hands the key F on while the full-screen player covers the stage', async () => {
        const wrapper = mountStage({
            track: track(false),
            mode: 'Visualization',
            view: 'visualization',
            covered: true,
        })

        expect(press('f').defaultPrevented).toBe(false)
        await flushPromises()

        expect(container(wrapper, 'visualization').attributes('data-fullscreen')).toBeUndefined()
        wrapper.unmount()
    })
})
