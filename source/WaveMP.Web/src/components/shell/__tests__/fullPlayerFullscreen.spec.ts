import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils'
import { createPinia } from 'pinia'
import AppTransport from '../AppTransport.vue'
import type { TransportStage, TransportState } from '../transport'
import { createWaveMpI18n } from '@/i18n'
import type { FullscreenContext } from '@/menus/targets'
import { shortcutRegistry } from '@/shortcuts/defaults'
import { visualizationDependencies } from '@/visualization/modules'
import { FakeClock, FakeModule } from '@/visualization/__tests__/fakes'

// The full screen of the full-screen player (phones): its button, the key F and the entry of the
// song menu show its video or visualization in full screen, in a video-stage or visualization of
// its own; jsdom has no Fullscreen API, like the iPhone, so it takes the own full screen.

const playing: TransportState = {
    playback: 'playing',
    position: 12,
    duration: 200,
    shuffle: false,
    repeat: 'off',
    volume: 0.8,
    muted: false,
    trackId: 't1',
    title: 'Song',
    artist: 'Artist',
}

const videoStage: TransportStage = {
    mode: 'Video',
    view: 'video',
    hasVideo: true,
    casting: false,
}

const visualizationStage: TransportStage = {
    ...videoStage,
    mode: 'Visualization',
    view: 'visualization',
}

let wrapper: VueWrapper | undefined

function mountFullPlayer(stage: TransportStage, expanded = true) {
    wrapper = mount(AppTransport, {
        props: { state: playing, expanded, stage },
        global: { plugins: [createWaveMpI18n('en'), createPinia()] },
        attachTo: document.body,
    })
    return wrapper
}

function button(player: VueWrapper) {
    return player.find('[data-part="btn-player-fullscreen"]')
}

/** The video-stage or visualization of the full screen, directly in the transport. */
function fullscreenOf(player: VueWrapper) {
    return player.find(
        '[data-part="transport"] > :is([data-part="video-stage"], [data-part="visualization"])',
    )
}

function keydown(event: KeyboardEvent): void {
    shortcutRegistry.handle(event)
}

function press(key: string): void {
    document.body.dispatchEvent(
        new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true }),
    )
}

describe('full screen of the full-screen player', () => {
    const original = { ...visualizationDependencies }

    beforeEach(() => {
        visualizationDependencies.module = () => new FakeModule()
        visualizationDependencies.clock = new FakeClock()
        visualizationDependencies.devicePixelRatio = () => 1
        document.addEventListener('keydown', keydown)
    })

    afterEach(() => {
        wrapper?.unmount()
        wrapper = undefined
        document.removeEventListener('keydown', keydown)
        Object.assign(visualizationDependencies, original)
        document.body.innerHTML = ''
    })

    it('offers its button only while it shows the video or the visualization', async () => {
        const player = mountFullPlayer({ ...videoStage, mode: 'Cover', view: 'cover' })
        expect(button(player).exists()).toBe(false)

        await player.setProps({ stage: videoStage })
        expect(button(player).attributes('aria-label') ?? button(player).text()).toContain(
            'Full screen',
        )
        await player.setProps({ stage: visualizationStage })
        expect(button(player).exists()).toBe(true)

        await player.setProps({ expanded: false })
        expect(button(player).exists()).toBe(false)
    })

    it('shows the video in full screen with the button and hands its element to the player', async () => {
        const player = mountFullPlayer(videoStage)
        await flushPromises()
        const attached = player.emitted('attachVideo')?.length ?? 0

        await button(player).trigger('click')
        await flushPromises()

        const stage = fullscreenOf(player)
        expect(stage.attributes('data-part')).toBe('video-stage')
        expect(stage.attributes('data-fullscreen')).toBe('own')
        expect(player.emitted('attachVideo')).toHaveLength(attached + 1)
        expect(player.emitted('attachVideo')?.at(-1)?.[0]).toBe(stage.get('video').element)

        // Its own video loads after it took over: the full-screen player shows the cover for a
        // moment, and the full screen stays.
        await player.setProps({ stage: { ...videoStage, view: 'cover' } })
        await flushPromises()
        expect(fullscreenOf(player).attributes('data-fullscreen')).toBe('own')
        await player.setProps({ stage: videoStage })

        await stage.get('[data-part="btn-fullscreen-close"]').trigger('click')
        await flushPromises()

        expect(fullscreenOf(player).exists()).toBe(false)
        expect(player.emitted('detachVideo')?.at(-1)?.[0]).toBe(
            stage.element.querySelector('video'),
        )
        // The full-screen player stays open with its own video.
        expect(player.emitted('collapse')).toBeUndefined()
        expect(player.find('[data-part="player-video"]').exists()).toBe(true)
    })

    it('shows the visualization in full screen with the key F and leaves with Escape', async () => {
        const player = mountFullPlayer(visualizationStage)

        press('f')
        await flushPromises()
        const visualization = fullscreenOf(player)
        expect(visualization.attributes('data-part')).toBe('visualization')
        expect(visualization.attributes('data-fullscreen')).toBe('own')
        // The visualization of the player rests meanwhile.
        expect(player.get('[data-part="player-visualization"]').attributes('data-state')).not.toBe(
            'running',
        )

        press('Escape')
        await flushPromises()
        expect(fullscreenOf(player).exists()).toBe(false)
        expect(player.emitted('collapse')).toBeUndefined()

        press('f')
        await flushPromises()
        expect(fullscreenOf(player).exists()).toBe(true)
        press('f')
        await flushPromises()
        expect(fullscreenOf(player).exists()).toBe(false)
    })

    it('hands the full screen to the song menu', async () => {
        const player = mountFullPlayer(videoStage)

        await player
            .get('[data-part="now-playing-actions"] [data-part="btn-item-menu"]')
            .trigger('click')
        const context = player.emitted('menu')?.at(-1)?.[2] as FullscreenContext | undefined
        expect(context).toMatchObject({ available: true, active: false })

        context?.toggle()
        await flushPromises()
        expect(fullscreenOf(player).attributes('data-fullscreen')).toBe('own')

        await player.setProps({ stage: { ...videoStage, mode: 'Cover', view: 'cover' } })
        await player
            .get('[data-part="now-playing-actions"] [data-part="btn-item-menu"]')
            .trigger('click')
        expect(player.emitted('menu')?.at(-1)?.[2]).toMatchObject({ available: false })
    })

    it('leaves the full screen when the view changes or the player closes', async () => {
        const player = mountFullPlayer(videoStage)
        await button(player).trigger('click')
        await flushPromises()

        await player.setProps({ stage: { ...videoStage, mode: 'Cover', view: 'cover' } })
        await flushPromises()
        expect(fullscreenOf(player).exists()).toBe(false)

        await player.setProps({ stage: videoStage })
        await button(player).trigger('click')
        await flushPromises()
        expect(fullscreenOf(player).exists()).toBe(true)
        await player.setProps({ expanded: false })
        await flushPromises()
        expect(fullscreenOf(player).exists()).toBe(false)
        expect(document.querySelector('[data-fullscreen]')).toBeNull()
    })

    it('gives the menu of the bar no full screen', async () => {
        const player = mountFullPlayer(videoStage, false)

        await player
            .get('[data-part="now-playing-actions"] [data-part="btn-item-menu"]')
            .trigger('click')

        expect(player.emitted('menu')?.at(-1)).toHaveLength(2)
    })
})

vi.mock('@/library/api', () => ({ fetchAlbumCover: vi.fn(), fetchTrackCover: vi.fn() }))
