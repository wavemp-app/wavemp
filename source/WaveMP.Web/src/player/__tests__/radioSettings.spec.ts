import { describe, expect, it } from 'vitest'
import { applyRadioSettingsChange, defaultRadioSettings, toRadioSettings } from '../radioSettings'

describe('radio settings', () => {
    it('skip a song of the radio after a thumbs down until loaded, like the server', () => {
        expect(defaultRadioSettings).toEqual({ skipDisliked: true })
    })

    it('are read from an answer of the server', () => {
        expect(toRadioSettings({ skipDisliked: false })).toEqual({ skipDisliked: false })
        expect(toRadioSettings({ skipDisliked: true, other: 1 })).toEqual({ skipDisliked: true })
    })

    it('are left out when the answer is incomplete, e.g. of an older server', () => {
        expect(toRadioSettings(undefined)).toBeNull()
        expect(toRadioSettings(null)).toBeNull()
        expect(toRadioSettings({})).toBeNull()
        expect(toRadioSettings({ skipDisliked: 'false' })).toBeNull()
    })

    it('apply a change like the server: missing values stay', () => {
        expect(applyRadioSettingsChange({ skipDisliked: true }, { skipDisliked: false })).toEqual({
            skipDisliked: false,
        })
        expect(applyRadioSettingsChange({ skipDisliked: false }, {})).toEqual({
            skipDisliked: false,
        })
        expect(applyRadioSettingsChange({ skipDisliked: false }, { skipDisliked: null })).toEqual({
            skipDisliked: false,
        })
    })
})
