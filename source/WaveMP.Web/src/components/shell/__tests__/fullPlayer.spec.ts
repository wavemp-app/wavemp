import { afterEach, describe, expect, it, vi } from 'vitest'
import { mount, type VueWrapper } from '@vue/test-utils'
import { createPinia } from 'pinia'
import AppTransport from '../AppTransport.vue'
import type { TransportStage, TransportState } from '../transport'
import { createWaveMpI18n } from '@/i18n'
import { doubleTapWindow, seekSeriesWindow } from '@/player/videoSeek'

const playing: TransportState = {
    playback: 'playing',
    position: 0,
    duration: 0,
    shuffle: false,
    repeat: 'off',
    volume: 0.8,
    muted: false,
    trackId: 't1',
    title: 'Song',
    artist: 'Artist',
}

const coverStage: TransportStage = {
    mode: 'Cover',
    view: 'cover',
    hasVideo: true,
    casting: false,
}

let wrapper: VueWrapper | undefined

function mountFullPlayer(stage: TransportStage = coverStage) {
    wrapper = mount(AppTransport, {
        props: { state: playing, expanded: true, stage },
        global: { plugins: [createWaveMpI18n('en'), createPinia()] },
        attachTo: document.body,
    })
    return wrapper
}

afterEach(() => {
    wrapper?.unmount()
    wrapper = undefined
})

describe('full-screen player', () => {
    it('opens and closes the view switch with the cover and title', async () => {
        const player = mountFullPlayer()
        const mini = player.get('[data-part="now-playing-mini"]')
        const viewSwitch = player.get('[data-part="player-view-switch"]')

        expect(mini.attributes('aria-expanded')).toBe('false')
        expect(mini.attributes('aria-controls')).toBe(viewSwitch.attributes('id'))
        expect(mini.get(':scope > [data-part="label"]').text()).toBe('Choose what the player shows')
        expect(viewSwitch.attributes('hidden')).toBeDefined()
        expect(viewSwitch.attributes('data-state')).toBe('closed')

        await mini.trigger('click')
        expect(mini.attributes('aria-expanded')).toBe('true')
        expect(viewSwitch.attributes('hidden')).toBeUndefined()
        expect(viewSwitch.attributes('data-state')).toBe('open')
        expect(player.get('[data-part="transport"]').attributes('data-state')).toBe(
            'playing expanded view-switch',
        )
        expect(player.emitted('expand')).toBeUndefined()

        await mini.trigger('click')
        expect(viewSwitch.attributes('hidden')).toBeDefined()
    })

    it('offers cover, video and visualization and chooses one', async () => {
        const player = mountFullPlayer()
        await player.get('[data-part="now-playing-mini"]').trigger('click')
        const group = player.get('[data-part="player-view-switch"] [data-part="segmented-control"]')

        expect(group.attributes('role')).toBe('radiogroup')
        expect(group.attributes('data-item')).toBe('player-view')
        const segments = group.findAll('[data-part="segment"]')
        expect(segments.map((segment) => segment.attributes('data-item'))).toEqual([
            'cover',
            'video',
            'visualization',
        ])
        expect(segments[0]?.attributes('aria-checked')).toBe('true')

        await segments[1]?.trigger('click')
        expect(player.emitted('selectView')).toEqual([['Video']])
    })

    it('disables the video without one and the visualization while casting', () => {
        const player = mountFullPlayer({ ...coverStage, hasVideo: false, casting: true })
        const segments = player.findAll('[data-part="player-view-switch"] [data-part="segment"]')

        expect(segments[0]?.attributes('disabled')).toBeUndefined()
        expect(segments[1]?.attributes('disabled')).toBeDefined()
        expect(segments[2]?.attributes('disabled')).toBeDefined()
    })

    it('shows the chosen video on the cover and hands its element to the player', async () => {
        const player = mountFullPlayer({ ...coverStage, mode: 'Video' })
        await player.vm.$nextTick()
        const media = player.get('[data-part="player-media"]')

        expect(media.find('[data-part="cover"]').exists()).toBe(true)
        expect(media.find('[data-part="player-video"]').exists()).toBe(true)
        expect(media.attributes('data-state')).toBe('cover loading')
        expect(player.emitted('attachVideo')).toHaveLength(1)

        await player.setProps({
            stage: { ...coverStage, mode: 'Video', view: 'video' },
        })
        expect(media.attributes('data-state')).toBe('video')

        await player.setProps({ expanded: false })
        expect(media.find('[data-part="player-video"]').exists()).toBe(false)
        expect(player.emitted('detachVideo')).toHaveLength(1)
        expect(media.attributes('data-state')).toBe('cover')
    })

    describe('seeking on the video', () => {
        const videoStage: TransportStage = { ...coverStage, mode: 'Video', view: 'video' }

        async function showVideo(stage: TransportStage = videoStage) {
            vi.useFakeTimers()
            const player = mountFullPlayer(stage)
            await player.setProps({ state: { ...playing, position: 60, duration: 200 } })
            const video = player.get('[data-part="player-video"]')
            vi.spyOn(video.element, 'getBoundingClientRect').mockReturnValue({
                left: 0,
                top: 0,
                width: 300,
                height: 500,
                right: 300,
                bottom: 500,
                x: 0,
                y: 0,
                toJSON: () => ({}),
            })
            return { player, video }
        }

        afterEach(() => {
            vi.useRealTimers()
            vi.restoreAllMocks()
        })

        it('jumps with a double tap on the left or right half of the video', async () => {
            const { player, video } = await showVideo({ ...videoStage, seekSeconds: 5 })
            const notice = player.get('[data-part="player-media"] > [data-part="video-seek"]')
            expect(notice.attributes('aria-hidden')).toBe('true')

            await video.trigger('click', { detail: 1, clientX: 40 })
            await video.trigger('click', { detail: 1, clientX: 40 })
            await video.trigger('click', { detail: 1, clientX: 40 })
            expect(notice.attributes('data-state')).toBe('active')
            expect(notice.get('[data-part="label"]').text()).toBe('−10 s')
            vi.advanceTimersByTime(seekSeriesWindow)
            expect(player.emitted('seek')).toEqual([[50]])

            await video.trigger('click', { detail: 1, clientX: 260 })
            await video.trigger('click', { detail: 1, clientX: 260 })
            vi.advanceTimersByTime(seekSeriesWindow)
            expect(player.emitted('seek')).toEqual([[50], [65]])
            expect(player.get('[data-part="player-view-switch"]').attributes('data-state')).toBe(
                'closed',
            )
        })

        it('opens the view switch with a single tap once the time for a second has passed', async () => {
            const { player, video } = await showVideo()
            const viewSwitch = player.get('[data-part="player-view-switch"]')

            await video.trigger('click', { detail: 1, clientX: 40 })
            expect(viewSwitch.attributes('data-state')).toBe('closed')
            vi.advanceTimersByTime(doubleTapWindow)
            await player.vm.$nextTick()
            expect(viewSwitch.attributes('data-state')).toBe('open')
            expect(player.emitted('seek')).toBeUndefined()

            // Taps beside the video, on the title, keep switching at once.
            await player.get('[data-part="now-playing-mini"]').trigger('click')
            expect(viewSwitch.attributes('data-state')).toBe('closed')
        })

        it('keeps the taps of the cover as they are', async () => {
            const { player } = await showVideo({ ...videoStage, view: 'cover' })
            const media = player.get('[data-part="player-media"]')

            await media.get('[data-part="player-video"]').trigger('click', { detail: 1 })
            expect(player.get('[data-part="player-view-switch"]').attributes('data-state')).toBe(
                'open',
            )
        })
    })

    it('lays the ambient light of the profile behind the video', async () => {
        const videoStage: TransportStage = {
            ...coverStage,
            mode: 'Video',
            view: 'video',
        }
        const player = mountFullPlayer(videoStage)
        await player.vm.$nextTick()
        const media = player.get('[data-part="player-media"]')
        const ambient = media.get(':scope > [data-part="video-ambient"]')

        // A span between the cover and the video: the player lies in a button.
        expect(ambient.element.tagName).toBe('SPAN')
        expect(ambient.attributes('aria-hidden')).toBe('true')
        const order = [...media.element.children].map((child) => child.getAttribute('data-part'))
        expect(order.indexOf('video-ambient')).toBeGreaterThan(order.indexOf('cover'))
        expect(order.indexOf('video-ambient')).toBeLessThan(order.indexOf('player-video'))
        expect(ambient.findAll('[data-part="video-ambient-canvas"]')).toHaveLength(2)
        // On until the video has a picture; switched off by the profile, it stays off.
        expect(ambient.attributes('data-state')).toBe('waiting')

        await player.setProps({ stage: { ...videoStage, ambient: false } })
        expect(ambient.attributes('data-state')).toBe('off')

        // Without the video, the ambient light goes with it.
        await player.setProps({ stage: coverStage })
        expect(media.find('[data-part="video-ambient"]').exists()).toBe(false)
    })

    it('starts with a closed view switch every time it opens', async () => {
        const player = mountFullPlayer()
        await player.get('[data-part="now-playing-mini"]').trigger('click')
        await player.setProps({ expanded: false })
        await player.setProps({ expanded: true })

        expect(player.get('[data-part="player-view-switch"]').attributes('data-state')).toBe(
            'closed',
        )
    })

    it('puts title and artist in a marquee', () => {
        const player = mountFullPlayer()

        expect(player.get('[data-part="now-playing-title"] > [data-part="marquee"]').text()).toBe(
            'Song',
        )
        expect(player.get('[data-part="now-playing-artist"] > [data-part="marquee"]').text()).toBe(
            'Artist',
        )
    })

    it('has a grip to swipe it down', () => {
        const grip = mountFullPlayer().get('[data-part="transport"] > [data-part="swipe-grip"]')

        expect(grip.attributes('aria-hidden')).toBe('true')
    })
})
