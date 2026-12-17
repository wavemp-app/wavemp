import { describe, expect, it } from 'vitest'
import {
    importDuplicateOptions,
    importFolderIntervalOptions,
    importFolderStatePresentation,
    isImportDuplicateHandling,
} from '../importFolderPresentation'

describe('import folder presentation', () => {
    it('names every state of the folder with a token and a hint', () => {
        expect(importFolderStatePresentation('Watching').token).toBe('watching')
        expect(importFolderStatePresentation('Disabled').token).toBe('disabled')
        expect(importFolderStatePresentation('Missing').hintKey).toBe(
            'adminImportFolder.hints.missing',
        )
        expect(importFolderStatePresentation('NotWritable').token).toBe('not-writable')
        expect(importFolderStatePresentation('Sideways').token).toBe('unknown')
        expect(importFolderStatePresentation(undefined).token).toBe('unknown')
    })

    it('offers only intervals the server accepts', () => {
        for (const option of importFolderIntervalOptions) {
            expect(option.seconds).toBeGreaterThanOrEqual(10)
            expect(option.seconds).toBeLessThanOrEqual(3600)
        }
    })

    it('knows the options for duplicates', () => {
        expect(importDuplicateOptions.map((option) => option.value)).toEqual(['Review', 'Skip'])
        expect(isImportDuplicateHandling('Skip')).toBe(true)
        expect(isImportDuplicateHandling('Merge')).toBe(false)
    })
})
