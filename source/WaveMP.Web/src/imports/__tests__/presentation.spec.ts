import { describe, expect, it } from 'vitest'
import {
    importErrorCodeValues,
    importStageValues,
    importStatusValues,
} from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import {
    importErrorKey,
    importRefusalKey,
    importStageKey,
    importStatusPresentation,
    isImportRunning,
    uploadedShare,
} from '../presentation'

describe('import presentation', () => {
    const i18n = createWaveMpI18n('en')

    it('has a token and a text for every status, step and error code of the API', () => {
        for (const status of importStatusValues) {
            expect(importStatusPresentation(status).token).not.toBe('unknown')
            expect(i18n.global.te(importStatusPresentation(status).labelKey)).toBe(true)
        }
        for (const stage of importStageValues) {
            expect(i18n.global.te(importStageKey(stage)!)).toBe(true)
        }
        for (const code of importErrorCodeValues) {
            expect(importErrorKey(code)).toEqual(
                code === 'unexpected'
                    ? 'imports.errors.unexpected'
                    : expect.not.stringMatching(/unexpected/),
            )
            expect(i18n.global.te(importErrorKey(code)!)).toBe(true)
        }
    })

    it('falls back for values a newer server may send', () => {
        expect(importStatusPresentation('Paused').token).toBe('unknown')
        expect(importStageKey('Converting')).toBeNull()
        expect(importErrorKey('codec_missing')).toBe('imports.errors.unexpected')
        expect(importErrorKey(null)).toBeNull()
    })

    it('names the refusals of an upload', () => {
        expect(importRefusalKey('unsupportedFormat')).toBe('imports.errors.unsupportedFormat')
        expect(i18n.global.te(importRefusalKey('error'))).toBe(true)
    })

    it('knows which imports the server works on and how much of a file arrived', () => {
        expect(isImportRunning({ status: 'Queued' })).toBe(true)
        expect(isImportRunning({ status: 'Processing' })).toBe(true)
        expect(isImportRunning({ status: 'Uploading' })).toBe(false)
        expect(isImportRunning({ status: 'Imported' })).toBe(false)
        expect(uploadedShare({ receivedBytes: 25, sizeBytes: 100 })).toBe(0.25)
        expect(uploadedShare({ receivedBytes: 0, sizeBytes: 0 })).toBe(0)
    })
})
