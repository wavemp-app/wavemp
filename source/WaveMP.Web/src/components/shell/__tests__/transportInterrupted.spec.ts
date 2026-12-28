import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import AppTransport from '../AppTransport.vue'
import { transportStateTokens, type TransportState } from '../transport'
import { miniPlayerStateTokens } from '@/player/miniPlayer'
import { createWaveMpI18n } from '@/i18n'

// The sound was interrupted (for example by the system on iPhone and iPad) and could not be
// restored by itself: the transport bar shows it as a state of its own with a notice, never as
// playing.

const interrupted: TransportState = {
    playback: 'paused',
    trackId: 'track',
    title: 'Song',
    artist: 'Artist',
    position: 42,
    duration: 200,
    shuffle: false,
    repeat: 'off',
    volume: 0.8,
    muted: false,
    message: 'interrupted',
}

function mountTransport(locale: 'en' | 'de') {
    return mount(AppTransport, {
        props: { state: interrupted, devices: null, stage: null, expanded: false },
        global: { plugins: [createWaveMpI18n(locale), createPinia()] },
    })
}

describe('transport while the sound could not be restored', () => {
    it('adds the state token interrupted', () => {
        expect(transportStateTokens('paused', false, false, { interrupted: true })).toBe(
            'paused interrupted',
        )
        expect(miniPlayerStateTokens('paused', false, false, false, true)).toBe(
            'paused interrupted',
        )
    })

    it('shows the state and explains it in English and German', () => {
        const english = mountTransport('en')
        expect(english.get('[data-part="transport"]').attributes('data-state')).toBe(
            'paused interrupted',
        )
        const message = english.get('[data-part="transport-message"]')
        expect(message.attributes('data-state')).toBe('interrupted')
        expect(message.text()).toBe(
            'The sound was interrupted and could not be restored by itself. Press play to continue.',
        )
        expect(english.get('[data-part="btn-play"]').attributes('data-state')).toBe('paused')

        const german = mountTransport('de')
        expect(german.get('[data-part="transport-message"]').text()).toBe(
            'Der Ton wurde unterbrochen und ließ sich nicht von selbst wiederherstellen. ' +
                'Starte die Wiedergabe, um weiterzuhören.',
        )
    })
})
