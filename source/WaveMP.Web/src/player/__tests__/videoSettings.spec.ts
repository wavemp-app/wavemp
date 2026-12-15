import { describe, expect, it } from 'vitest'
import {
    applyVideoSettingsChange,
    defaultVideoSettings,
    isVideoSeekChoice,
    toVideoSettings,
    videoSeekChoices,
} from '../videoSettings'

describe('video settings', () => {
    it('show the ambient light, skip intro and outro and jump 10 s until loaded, like the server', () => {
        expect(defaultVideoSettings).toEqual({
            ambientMode: true,
            skipIntroAndOutro: true,
            seekSeconds: 10,
        })
    })

    it('are read from an answer of the server', () => {
        expect(
            toVideoSettings({ ambientMode: false, skipIntroAndOutro: false, seekSeconds: 15 }),
        ).toEqual({
            ambientMode: false,
            skipIntroAndOutro: false,
            seekSeconds: 15,
        })
        expect(toVideoSettings({ ambientMode: true, other: 1 })).toEqual({
            ambientMode: true,
            skipIntroAndOutro: true,
            seekSeconds: 10,
        })
    })

    it('jump 10 s when the server sends no jump or one the app does not offer', () => {
        expect(toVideoSettings({ ambientMode: true, seekSeconds: 7 })?.seekSeconds).toBe(10)
        expect(toVideoSettings({ ambientMode: true, seekSeconds: '5' })?.seekSeconds).toBe(10)
        expect(toVideoSettings({ ambientMode: true, seekSeconds: 5 })?.seekSeconds).toBe(5)
    })

    it('offer 5, 10 and 15 seconds to jump', () => {
        expect([...videoSeekChoices]).toEqual([5, 10, 15])
        expect(videoSeekChoices.every((seconds) => isVideoSeekChoice(seconds))).toBe(true)
        expect(isVideoSeekChoice(0)).toBe(false)
        expect(isVideoSeekChoice(20)).toBe(false)
        expect(isVideoSeekChoice('10')).toBe(false)
    })

    it('are left out when the answer is incomplete', () => {
        expect(toVideoSettings(undefined)).toBeNull()
        expect(toVideoSettings(null)).toBeNull()
        expect(toVideoSettings({})).toBeNull()
        expect(toVideoSettings({ ambientMode: 'false' })).toBeNull()
    })

    it('apply a change like the server: missing values stay', () => {
        const settings = { ambientMode: true, skipIntroAndOutro: true, seekSeconds: 10 }
        expect(applyVideoSettingsChange(settings, { ambientMode: false })).toEqual({
            ambientMode: false,
            skipIntroAndOutro: true,
            seekSeconds: 10,
        })
        expect(applyVideoSettingsChange(settings, { skipIntroAndOutro: false })).toEqual({
            ambientMode: true,
            skipIntroAndOutro: false,
            seekSeconds: 10,
        })
        expect(applyVideoSettingsChange(settings, { seekSeconds: 5 })).toEqual({
            ambientMode: true,
            skipIntroAndOutro: true,
            seekSeconds: 5,
        })
        expect(
            applyVideoSettingsChange(
                { ambientMode: false, skipIntroAndOutro: false, seekSeconds: 15 },
                { ambientMode: null, skipIntroAndOutro: null, seekSeconds: null },
            ),
        ).toEqual({ ambientMode: false, skipIntroAndOutro: false, seekSeconds: 15 })
    })
})
