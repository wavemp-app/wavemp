import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { createPinia } from 'pinia'
import AppTransport from '../AppTransport.vue'
import { transportStateTokens, type TransportState } from '../transport'
import { miniPlayerStateTokens } from '@/player/miniPlayer'
import { createWaveMpI18n } from '@/i18n'

// The browser refused to start the song by itself: the transport bar shows it as a state of its own
// with a notice, not as a plain pause.

const blocked: TransportState = {
    playback: 'paused',
    trackId: 'track',
    title: 'Song',
    artist: 'Artist',
    position: 0,
    duration: 200,
    shuffle: false,
    repeat: 'off',
    volume: 0.8,
    muted: false,
    message: 'blocked',
}

function mountTransport(locale: 'en' | 'de', state: Partial<TransportState> = {}) {
    return mount(AppTransport, {
        props: { state: { ...blocked, ...state }, devices: null, stage: null, expanded: false },
        global: { plugins: [createWaveMpI18n(locale), createPinia()] },
    })
}

describe('transport while the browser refused to start the song', () => {
    it('adds the state token blocked', () => {
        expect(transportStateTokens('paused', false, false, { blocked: true })).toBe(
            'paused blocked',
        )
        expect(transportStateTokens('paused', false, false, { blocked: false })).toBe('paused')
        expect(miniPlayerStateTokens('paused', false, false, true)).toBe('paused blocked')
        expect(miniPlayerStateTokens('paused', false, false)).toBe('paused')
    })

    it('shows the state and explains it in English and German', () => {
        const english = mountTransport('en')
        expect(english.get('[data-part="transport"]').attributes('data-state')).toBe(
            'paused blocked',
        )
        const message = english.get('[data-part="transport-message"]')
        expect(message.attributes('data-state')).toBe('blocked')
        expect(message.text()).toBe(
            'The browser did not let the song start by itself. Press play to continue.',
        )
        expect(english.get('[data-part="btn-play"]').attributes('data-state')).toBe('paused')

        const german = mountTransport('de')
        expect(german.get('[data-part="transport-message"]').text()).toBe(
            'Der Browser hat den Titel nicht von selbst starten lassen. ' +
                'Starte die Wiedergabe, um weiterzuhören.',
        )
    })

    it('shows a plain pause without the state and the notice', () => {
        const paused = mountTransport('en', { message: null })
        expect(paused.get('[data-part="transport"]').attributes('data-state')).toBe('paused')
        expect(paused.get('[data-part="transport-message"]').attributes('data-state')).toBe('empty')
    })
})
