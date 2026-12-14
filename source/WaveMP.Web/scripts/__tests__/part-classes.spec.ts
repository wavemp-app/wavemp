import { describe, expect, it } from 'vitest'
import { partClass, rewritePartSelectors, rewritePartSelectorsInCss } from '../part-classes.ts'

describe('part classes', () => {
    it('names the class of a part', () => {
        expect(partClass('list-row')).toBe('wmp-part-list-row')
        expect(partClass('btn-play')).toBe('wmp-part-btn-play')
    })

    it('gives no class to values that are no single part name', () => {
        expect(partClass(undefined)).toBeUndefined()
        expect(partClass('')).toBeUndefined()
        expect(partClass('label icon')).toBeUndefined()
        expect(partClass(3)).toBeUndefined()
    })

    it('rewrites exact part selectors with any quotes', () => {
        expect(rewritePartSelectors('[data-part=\'transport\'] [data-part="btn-play"]:hover')).toBe(
            '.wmp-part-transport .wmp-part-btn-play:hover',
        )
        expect(rewritePartSelectors('[data-part=list-row][data-state~="selected"]')).toBe(
            '.wmp-part-list-row[data-state~="selected"]',
        )
        expect(rewritePartSelectors("[ data-part = 'tab' ]")).toBe('.wmp-part-tab')
    })

    it('rewrites part selectors inside :is(), :not() and :has()', () => {
        expect(
            rewritePartSelectors(
                ":is([data-part='tile'], [data-part='list-row']):not([data-part='x']):has(> [data-part='icon'])",
            ),
        ).toBe(':is(.wmp-part-tile, .wmp-part-list-row):not(.wmp-part-x):has(> .wmp-part-icon)')
    })

    it('keeps selectors whose meaning a class cannot take', () => {
        for (const selector of [
            '[data-part]',
            "[data-part~='tab']",
            "[data-part^='btn-']",
            "[data-part*='list']",
            "[data-part='tab' i]",
            "[data-partner='tab']",
            "[data-part='']",
        ]) {
            expect(rewritePartSelectors(selector)).toBe(selector)
        }
    })

    it('rewrites the rules of a stylesheet but not its keyframes, values and comments', () => {
        const css = [
            "/* [data-part='note'] */",
            "@media (width >= 64rem) { [data-part='app'] > [data-part='sidebar'] { color: red; } }",
            '@keyframes pulse { from { opacity: 0; } to { opacity: 1; } }',
            "[data-part='badge']::after { content: \"[data-part='badge']\"; }",
        ].join('\n')

        expect(rewritePartSelectorsInCss(css)).toBe(
            [
                "/* [data-part='note'] */",
                '@media (width >= 64rem) { .wmp-part-app > .wmp-part-sidebar { color: red; } }',
                '@keyframes pulse { from { opacity: 0; } to { opacity: 1; } }',
                '.wmp-part-badge::after { content: "[data-part=\'badge\']"; }',
            ].join('\n'),
        )
    })
})
