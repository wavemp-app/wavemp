import { describe, expect, it } from 'vitest'
import { libraryCleanupCategoryValues } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { cleanupCategoryPresentation, cleanupRemovalPresentation } from '../libraryCleanup'

describe('presentation of the clean-up', () => {
    it('names every category of the API in both languages with a token of its own', () => {
        const i18n = createWaveMpI18n('en')
        const tokens = libraryCleanupCategoryValues.map((category) => {
            const presentation = cleanupCategoryPresentation(category)
            for (const locale of ['en', 'de']) {
                expect(i18n.global.te(presentation.labelKey, locale), presentation.labelKey).toBe(
                    true,
                )
                expect(i18n.global.te(presentation.hintKey, locale), presentation.hintKey).toBe(
                    true,
                )
            }

            return presentation.token
        })

        expect(tokens).toContain('online-covers-without-owner')
        expect(new Set(tokens).size).toBe(libraryCleanupCategoryValues.length)
    })

    it('gives a category or a removal of a newer server a general text', () => {
        expect(cleanupCategoryPresentation('SomethingNew')).toEqual({
            token: 'other',
            labelKey: 'libraryCleanup.categories.other.label',
            hintKey: 'libraryCleanup.categories.other.hint',
        })
        expect(cleanupRemovalPresentation('Clear').token).toBe('clear')
        expect(cleanupRemovalPresentation('Shred').labelKey).toBe('libraryCleanup.removals.other')
    })
})
