import { describe, expect, it } from 'vitest'
import { defineComponent, h } from 'vue'
import { mount } from '@vue/test-utils'
import { createWaveMpI18n } from '@/i18n'
import { useRetryMessage } from '../useRetryMessage'

/** The message of the key with the wait, as the composable gives it in the language. */
function messageOf(locale: string, key: string, seconds: number | undefined): string {
    let message = ''
    mount(
        defineComponent({
            setup() {
                message = useRetryMessage()(key, seconds)
                return () => h('div')
            },
        }),
        { global: { plugins: [createWaveMpI18n(locale)] } },
    ).unmount()
    return message
}

describe('useRetryMessage', () => {
    it('names the wait the server sent when the message has a variant with it', () => {
        expect(messageOf('en', 'onlineMetadata.rateLimited', 125)).toBe(
            'MusicBrainz is limiting requests right now. Try again in 3 minutes.',
        )
        expect(messageOf('de', 'onlineMetadata.rateLimited', 45)).toBe(
            'MusicBrainz begrenzt gerade die Anfragen. Versuche es in 45 Sekunden erneut.',
        )
        expect(messageOf('en', 'trackLyrics.errors.rateLimited', 1)).toBe(
            'LRCLIB refuses requests for a while. Try again in 1 second.',
        )
    })

    it('keeps the message without a wait when the server named none', () => {
        expect(messageOf('en', 'onlineMetadata.rateLimited', undefined)).toBe(
            'MusicBrainz is limiting requests right now. Try again in a few minutes.',
        )
    })

    it('keeps messages that have no variant with the wait', () => {
        expect(messageOf('en', 'onlineMetadata.unavailable', 30)).toBe(
            messageOf('en', 'onlineMetadata.unavailable', undefined),
        )
    })
})
