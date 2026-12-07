import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import type { RadioStations } from '@/api/generated/models'
import { createWaveMpI18n } from '@/i18n'
import { emptyQueue } from '@/player/queue'
import { personalStation, stationOf, type RadioChoice } from '@/player/radio'
import { usePlayerStore } from '@/stores/player'

const playerApi = vi.hoisted(() => ({
    getAutoplayTracks: vi.fn(),
    getPlayback: vi.fn(),
    getVideoPlayback: vi.fn(),
    getRadioTracks: vi.fn(),
    listRadioStations: vi.fn(),
    recordPlay: vi.fn(),
    recordSkip: vi.fn(),
    reportNowPlaying: vi.fn(),
}))

vi.mock('@/player/api', () => playerApi)
vi.mock('@/lyrics/api', () => ({ getLyrics: vi.fn().mockResolvedValue(null) }))

const HomeRadio = (await import('../HomeRadio.vue')).default

const stations: RadioStations = {
    genres: [
        { kind: 'Genre', id: 'g1', name: 'Rock', trackCount: 4 },
        { kind: 'Genre', id: 'g2', name: 'Jazz', trackCount: 2 },
    ],
    moods: [],
    artists: [{ kind: 'Artist', id: 'a1', name: 'Alpha Band', trackCount: 3 }],
}

/** The radio picks its first songs until finish answers with them. */
function pickSlowly(): (items: unknown[]) => void {
    let finish: (items: unknown[]) => void = () => undefined
    playerApi.getRadioTracks.mockReturnValue(
        new Promise((resolve) => {
            finish = (items) => resolve({ items })
        }),
    )
    return (items) => finish(items)
}

/** The player plays the radio, as after a reload with it. */
function playRadio(player: ReturnType<typeof usePlayerStore>, radio: RadioChoice): void {
    player.restore({ queue: emptyQueue, repeat: 'off', position: 0, source: null, radio })
}

async function mountRadio(props: Record<string, unknown> = {}) {
    const wrapper = mount(HomeRadio, {
        props,
        global: { plugins: [createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

describe('HomeRadio', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(playerApi)) {
            mock.mockReset()
        }
    })

    afterEach(() => {
        document.body.innerHTML = ''
    })

    it('loads the radios of the profile and shows a row per kind that has some', async () => {
        playerApi.listRadioStations.mockResolvedValue(stations)

        const wrapper = await mountRadio()

        expect(playerApi.listRadioStations).toHaveBeenCalledTimes(1)
        const radio = wrapper.get('[data-part="radio"]')
        expect(radio.attributes('data-state')).toBe('idle')
        expect(radio.get('[data-part="radio-title"]').text()).toBe('Your radio')
        expect(wrapper.findAll('[data-part="radio-signal-bar"]')).toHaveLength(4)
        expect(wrapper.get('[data-part="radio-status"]').text()).toBe('')
        expect(wrapper.get('[data-item="start-radio"]').attributes('aria-pressed')).toBe('false')

        const nav = wrapper.get('[data-part="radio-stations"]')
        expect(nav.attributes('data-state')).toBe('ready')
        const groups = wrapper.findAll('[data-part="radio-group"]')
        expect(groups.map((group) => group.attributes('data-kind'))).toEqual(['genre', 'artist'])
        expect(groups[0]!.get('[data-part="radio-group-title"]').text()).toBe('Genre radios')
        expect(groups[0]!.findAll('[data-part="chip"]').map((chip) => chip.text())).toEqual([
            'Rock',
            'Jazz',
        ])
        const chip = groups[0]!.get('[data-part="chip"]')
        expect(chip.element.tagName).toBe('BUTTON')
        expect(chip.attributes('data-state')).toBe('idle')
        expect(chip.attributes('aria-pressed')).toBe('false')
        expect(chip.attributes('title')).toBe('Start the Rock radio')
        expect(chip.get('[data-part="icon"]').attributes('data-icon')).toBe('radio')
        wrapper.unmount()
    })

    it('shows given radios without loading them and leaves out the rows without any', async () => {
        const wrapper = await mountRadio({ stations: { genres: [], moods: [], artists: [] } })

        expect(playerApi.listRadioStations).not.toHaveBeenCalled()
        expect(wrapper.find('[data-part="radio-stations"]').exists()).toBe(false)
        expect(wrapper.find('[data-part="radio-personal"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('keeps the personal radio when the radios cannot be loaded', async () => {
        playerApi.listRadioStations.mockRejectedValue(new Error('offline'))

        const wrapper = await mountRadio()

        expect(wrapper.find('[data-part="radio-stations"]').exists()).toBe(false)
        expect(wrapper.get('[data-part="radio-personal"]').attributes('data-state')).toBe('idle')
        wrapper.unmount()
    })

    it('starts the personal radio and stops it while it plays', async () => {
        const wrapper = await mountRadio({ stations })
        const player = usePlayerStore()
        const start = vi.spyOn(player, 'startRadio').mockImplementation(() => {})
        const stop = vi.spyOn(player, 'stopRadio').mockImplementation(() => {})

        await wrapper.get('[data-item="start-radio"]').trigger('click')
        expect(start).toHaveBeenCalledWith({ station: personalStation })

        playRadio(player, { station: personalStation })
        await flushPromises()
        const personal = wrapper.get('[data-part="radio-personal"]')
        expect(personal.attributes('data-state')).toBe('playing')
        expect(wrapper.get('[data-part="radio-status"]').text()).toBe('On air')
        const button = wrapper.get('[data-item="stop-radio"]')
        expect(button.attributes('aria-pressed')).toBe('true')
        expect(button.text()).toBe('Stop radio')

        await button.trigger('click')
        expect(stop).toHaveBeenCalledTimes(1)
        wrapper.unmount()
    })

    it('marks the chip of the playing radio and shows why a radio did not start', async () => {
        const wrapper = await mountRadio({ stations })
        const player = usePlayerStore()
        const start = vi.spyOn(player, 'startRadio')
        const chips = () => wrapper.findAll('[data-part="chip"]')
        const finish = pickSlowly()

        await chips()[0]!.trigger('click')
        expect(start).toHaveBeenCalledWith({ station: stationOf('Genre', 'g1'), name: 'Rock' })

        await flushPromises()
        expect(player.radioStarting).toBe(true)
        expect(chips()[0]!.attributes('data-state')).toBe('starting')
        expect(chips()[1]!.attributes('data-state')).toBe('idle')

        finish([])
        await flushPromises()
        expect(chips()[0]!.attributes('data-state')).toBe('empty')
        expect(wrapper.get('[data-part="radio-personal"]').attributes('data-state')).toBe('idle')

        player.radioFailure = null
        playRadio(player, { station: stationOf('Artist', 'a1'), name: 'Alpha Band' })
        await flushPromises()
        expect(chips()[0]!.attributes('data-state')).toBe('idle')
        expect(chips()[2]!.attributes('data-state')).toBe('playing')
        expect(chips()[2]!.attributes('aria-pressed')).toBe('true')
        wrapper.unmount()
    })

    it('shows that the personal radio is starting or has no songs', async () => {
        const wrapper = await mountRadio({ stations })
        const finish = pickSlowly()

        await wrapper.get('[data-item="start-radio"]').trigger('click')
        await flushPromises()
        expect(wrapper.get('[data-part="radio"]').attributes('data-state')).toBe('starting')
        expect(wrapper.get('[data-item="start-radio"]').attributes('disabled')).toBeDefined()
        expect(wrapper.get('[data-part="radio-status"]').text()).toBe('Picking songs…')

        finish([])
        await flushPromises()
        expect(wrapper.get('[data-part="radio"]').attributes('data-state')).toBe('empty')
        expect(wrapper.get('[data-part="radio-status"]').text()).toBe(
            'There are no songs for this radio yet.',
        )
        wrapper.unmount()
    })
})
