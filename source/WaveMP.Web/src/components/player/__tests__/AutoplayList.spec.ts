import { describe, expect, it, vi } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import type { Track } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import type { AutoplayEntry } from '@/player/autoplay'
import { personalStation, stationOf, type RadioChoice } from '@/player/radio'
import type { QueueItem } from '@/player/queue'
import { useContextMenuStore } from '@/stores/contextMenu'
import AutoplayList from '../AutoplayList.vue'
import PlayQueue from '../PlayQueue.vue'
import { fixture } from '@/api/__tests__/fixtures'

vi.mock('@/library/api', () => ({ fetchAlbumCover: vi.fn(), fetchTrackCover: vi.fn() }))

function track(id: string, extra: Partial<Track> = {}): Track {
    return fixture({
        id,
        title: id.toUpperCase(),
        hasAudio: true,
        hasCover: true,
        durationMilliseconds: 185_000,
        artist: { id: 'band', name: 'Band' },
        ...extra,
    })
}

const entries: AutoplayEntry[] = [
    { key: 'a-x', track: track('x') },
    { key: 'a-y', track: track('y', { hasAudio: false, hasVideo: true }) },
]

function mountList(props: {
    entries: readonly AutoplayEntry[]
    loading: boolean
    radio?: RadioChoice | null
    remoteDevice?: string | null
}) {
    return mount(AutoplayList, {
        props,
        global: { plugins: [createPinia(), createWaveMpI18n('en')] },
        attachTo: document.body,
    })
}

describe('AutoplayList', () => {
    it('shows the songs autoplay plays next, under its title and hint', () => {
        const wrapper = mountList({ entries, loading: false })

        const section = wrapper.get('[data-part="autoplay"]')
        expect(section.attributes('data-state')).toBe('ready')
        expect(section.get('[data-part="section-title"]').text()).toBe('Autoplay')
        expect(section.get('[data-part="autoplay-hint"]').text()).toBe(
            'Plays similar songs when the queue ends.',
        )
        const items = wrapper.findAll('[data-part="autoplay-item"]')
        expect(items.map((item) => item.get('[data-part="autoplay-item-title"]').text())).toEqual([
            'X',
            'Y',
        ])
        expect(items[0]!.get('[data-part="autoplay-item-artist"]').text()).toBe('Band')
        expect(items[0]!.get('[data-part="autoplay-item-duration"]').text()).toBe('3:05')
        expect(items[0]!.attributes('data-state')).toBeUndefined()
        expect(items[1]!.attributes('data-state')).toBe('video-only')
        expect(wrapper.find('[data-part="autoplay-status"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('plays, removes and turns off', async () => {
        const wrapper = mountList({ entries, loading: false })

        await wrapper.findAll('[data-part="autoplay-item-info"]')[1]!.trigger('click')
        await wrapper.findAll('[data-item="remove"]')[0]!.trigger('click')
        await wrapper.get('[data-item="turn-off-autoplay"]').trigger('click')

        expect(wrapper.emitted('play')).toEqual([['a-y']])
        expect(wrapper.emitted('remove')).toEqual([['a-x']])
        expect(wrapper.emitted('turnOff')).toHaveLength(1)
        expect(
            wrapper.findAll('[data-part="autoplay-item-info"]')[0]!.attributes('aria-label'),
        ).toBe('Play X now')
        wrapper.unmount()
    })

    it('shows while songs are chosen and when none is left', () => {
        const loading = mountList({ entries: [], loading: true })
        const section = loading.get('[data-part="autoplay"]')
        expect(section.attributes('data-state')).toBe('loading')
        expect(section.attributes('aria-busy')).toBe('true')
        expect(loading.get('[data-part="autoplay-status"]').text()).toBe('Finding similar songs…')
        expect(loading.find('[data-part="autoplay-list"]').exists()).toBe(false)
        loading.unmount()

        const empty = mountList({ entries: [], loading: false })
        expect(empty.get('[data-part="autoplay"]').attributes('data-state')).toBe('empty')
        expect(empty.get('[data-part="autoplay-status"]').text()).toContain('No similar songs left')
        empty.unmount()
    })

    it('shows the next songs of a radio, names it and stops it', async () => {
        const wrapper = mountList({
            entries,
            loading: false,
            radio: { station: stationOf('Genre', 'g1'), name: 'Rock' },
        })

        const section = wrapper.get('[data-part="autoplay"]')
        expect(section.attributes('data-mode')).toBe('radio')
        expect(section.attributes('data-station')).toBe('genre')
        expect(section.get('[data-part="section-title"]').text()).toBe('Radio: Rock')
        expect(wrapper.find('[data-item="turn-off-autoplay"]').exists()).toBe(false)
        expect(wrapper.findAll('[data-item="remove"]')[0]!.text()).toBe('Remove from radio')

        await wrapper.get('[data-item="stop-radio"]').trigger('click')
        expect(wrapper.emitted('stopRadio')).toHaveLength(1)
        expect(wrapper.emitted('turnOff')).toBeUndefined()

        await wrapper.setProps({ entries: [], loading: true, radio: { station: personalStation } })
        expect(section.attributes('data-station')).toBe('personal')
        expect(section.get('[data-part="section-title"]').text()).toBe('Your radio')
        expect(wrapper.get('[data-part="autoplay-status"]').text()).toBe('Picking the next songs…')
        wrapper.unmount()
    })

    it('shows why the radio chose each song, translated, with the code for themes', () => {
        const wrapper = mountList({
            entries: [
                { key: 'a-x', track: track('x'), reason: 'CloseGenre' },
                { key: 'a-y', track: track('y'), reason: 'NoCloserSongs' },
                { key: 'a-z', track: track('z') },
            ],
            loading: false,
            radio: { station: stationOf('Artist', 'band'), name: 'Band' },
        })

        const items = wrapper.findAll('[data-part="autoplay-item"]')
        const reason = items[0]!.get('[data-part="autoplay-item-info"] [data-part="radio-reason"]')
        expect(reason.attributes('data-reason')).toBe('CloseGenre')
        expect(reason.get('[data-part="label"]').text()).toBe('Similar genre')
        expect(reason.attributes('title')).toBe('Why this song')
        expect(items[1]!.get('[data-part="radio-reason"]').text()).toBe(
            'Unknown genre, no closer songs left',
        )
        expect(items[2]!.find('[data-part="radio-reason"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('lets a screen reader hear the reason with the button that plays the song', () => {
        const wrapper = mountList({
            entries: [
                { key: 'a-x', track: track('x'), reason: 'CloseGenre' },
                { key: 'a-z', track: track('z') },
            ],
            loading: false,
            radio: { station: stationOf('Artist', 'band'), name: 'Band' },
        })

        const buttons = wrapper.findAll('[data-part="autoplay-item-info"]')
        const reason = buttons[0]!.get('[data-part="radio-reason"]')
        expect(reason.attributes('id')).toBeTruthy()
        expect(buttons[0]!.attributes('aria-describedby')).toBe(reason.attributes('id'))
        expect(buttons[1]!.attributes('aria-describedby')).toBeUndefined()
        wrapper.unmount()
    })

    it('shows the reason of a song of the radio in the queue', () => {
        const wrapper = mount(PlayQueue, {
            props: {
                items: [
                    { key: 'q-a', track: track('a') },
                    { key: 'q-b', track: track('b'), autoplay: true, reason: 'SameArtist' },
                ],
                currentIndex: 1,
            },
            global: { plugins: [createPinia(), createWaveMpI18n('en')] },
        })

        const items = wrapper.findAll('[data-part="queue-item"]')
        expect(items[0]!.find('[data-part="radio-reason"]').exists()).toBe(false)
        expect(
            items[1]!.get('[data-part="queue-item-info"] [data-part="radio-reason"]').text(),
        ).toBe('Same artist')
        const buttons = wrapper.findAll('[data-part="queue-item-info"]')
        expect(buttons[0]!.attributes('aria-describedby')).toBeUndefined()
        expect(buttons[1]!.attributes('aria-describedby')).toBe(
            buttons[1]!.get('[data-part="radio-reason"]').attributes('id'),
        )
        wrapper.unmount()
    })

    it('shows on a remote the radio of the device that plays it before its songs arrive', async () => {
        const wrapper = mountList({
            entries: [],
            loading: true,
            radio: { station: stationOf('Genre', 'rock'), name: 'Rock' },
            remoteDevice: 'Living room',
        })

        const section = wrapper.get('[data-part="autoplay"]')
        expect(section.attributes('data-state')).toBe('remote')
        expect(section.attributes('data-mode')).toBe('radio')
        expect(section.attributes('data-station')).toBe('genre')
        expect(section.attributes('aria-busy')).toBeUndefined()
        expect(section.get('[data-part="section-title"]').text()).toBe('Radio: Rock')
        expect(wrapper.find('[data-part="autoplay-list"]').exists()).toBe(false)
        expect(wrapper.find('[data-part="autoplay-device"]').exists()).toBe(false)
        expect(wrapper.get('[data-part="autoplay-status"]').text()).toBe(
            'The next songs are picked on Living room while it plays.',
        )

        await wrapper.get('[data-item="stop-radio"]').trigger('click')
        expect(wrapper.emitted('stopRadio')).toHaveLength(1)

        await wrapper.setProps({ remoteDevice: '' })
        expect(wrapper.get('[data-part="autoplay-status"]').text()).toBe(
            'The next songs are picked on the device that plays.',
        )
        wrapper.unmount()
    })

    it('lists on a remote the waiting songs of the radio of the device that plays it', async () => {
        const wrapper = mountList({
            entries,
            loading: false,
            radio: { station: stationOf('Genre', 'rock'), name: 'Rock' },
            remoteDevice: 'Living room',
        })

        const section = wrapper.get('[data-part="autoplay"]')
        expect(section.attributes('data-state')).toBe('ready')
        expect(section.attributes('data-mode')).toBe('radio')
        expect(wrapper.get('[data-part="autoplay-device"]').text()).toBe(
            'The next songs are picked on Living room while it plays.',
        )
        expect(wrapper.find('[data-part="autoplay-status"]').exists()).toBe(false)
        const items = wrapper.findAll('[data-part="autoplay-item"]')
        expect(items).toHaveLength(entries.length)

        await items[1]!.get('[data-part="autoplay-item-info"]').trigger('click')
        await items[0]!.get('[data-item="remove"]').trigger('click')
        expect(wrapper.emitted('play')).toEqual([[entries[1]!.key]])
        expect(wrapper.emitted('remove')).toEqual([[entries[0]!.key]])
        wrapper.unmount()
    })

    it('lists on a remote the waiting songs of autoplay of the device that plays', async () => {
        const wrapper = mountList({ entries, loading: false, remoteDevice: 'Living room' })

        const section = wrapper.get('[data-part="autoplay"]')
        expect(section.attributes('data-state')).toBe('ready')
        expect(section.attributes('data-mode')).toBe('autoplay')
        expect(section.get('[data-part="section-title"]').text()).toBe('Autoplay')
        expect(wrapper.get('[data-part="autoplay-device"]').text()).toBe(
            'The next songs are picked on Living room while it plays.',
        )
        const items = wrapper.findAll('[data-part="autoplay-item"]')
        expect(items).toHaveLength(entries.length)

        await items[1]!.get('[data-part="autoplay-item-info"]').trigger('click')
        await items[0]!.get('[data-item="remove"]').trigger('click')
        await wrapper.get('[data-item="turn-off-autoplay"]').trigger('click')
        expect(wrapper.emitted('play')).toEqual([[entries[1]!.key]])
        expect(wrapper.emitted('remove')).toEqual([[entries[0]!.key]])
        expect(wrapper.emitted('turnOff')).toHaveLength(1)

        // Once the device has no more songs waiting, it still names who picks them.
        await wrapper.setProps({ entries: [] })
        expect(section.attributes('data-state')).toBe('remote')
        expect(wrapper.get('[data-part="autoplay-status"]').text()).toBe(
            'The next songs are picked on Living room while it plays.',
        )
        wrapper.unmount()
    })

    it('marks autoplay apart from a radio', () => {
        const wrapper = mountList({ entries, loading: false })

        expect(wrapper.get('[data-part="autoplay"]').attributes('data-mode')).toBe('autoplay')
        expect(wrapper.get('[data-part="autoplay"]').attributes('data-station')).toBeUndefined()
        wrapper.unmount()
    })

    it('opens the menu of a song, whose "play" plays it like choosing it', async () => {
        const wrapper = mountList({ entries, loading: false })
        const menu = useContextMenuStore()

        await wrapper.findAll('[data-part="autoplay-item"]')[1]!.trigger('contextmenu', {
            clientX: 3,
            clientY: 4,
        })
        expect(menu.request).toMatchObject({
            target: { type: 'song', tracks: [entries[1]!.track] },
            x: 3,
            y: 4,
        })
        const target = menu.request?.target
        if (target?.type === 'song') {
            target.playFrom?.()
        }

        expect(wrapper.emitted('play')).toEqual([['a-y']])
        wrapper.unmount()
    })
})

describe('PlayQueue with autoplay', () => {
    it('marks the songs autoplay added and shows autoplay after the list', () => {
        const items: QueueItem[] = [
            { key: 'k-a', track: track('a') },
            { key: 'k-x', track: track('x'), autoplay: true },
            { key: 'k-y', track: track('y'), autoplay: true },
        ]
        const wrapper = mount(PlayQueue, {
            props: { items, currentIndex: 1 },
            slots: { default: '<section data-part="autoplay" />' },
            global: { plugins: [createPinia(), createWaveMpI18n('en')] },
        })

        expect(
            wrapper
                .findAll('[data-part="queue-item"]')
                .map((item) => item.attributes('data-state')),
        ).toEqual(['played', 'current autoplay', 'autoplay'])
        expect(wrapper.find('[data-part="queue-list"] + [data-part="autoplay"]').exists()).toBe(
            true,
        )
    })
})
