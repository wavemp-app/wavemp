import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { defaultLayoutOptions, layoutOptions } from '../layoutOptions'
import { themeApiVersion } from '../parts'
import {
    applyFullPlayer,
    applyTheme,
    defaultThemeId,
    fullPlayerAttribute,
    hexOfComputedColor,
    hasVariants,
    lastThemeColorStorageKey,
    restoreThemeColor,
    resolveThemeId,
    resolveThemeVariant,
    themeById,
    themePreview,
    statusBarColorVariable,
    syncThemeColor,
    themeColorVariable,
    themeLinkId,
    themes,
} from '../themes'

describe('resolveThemeId', () => {
    it('returns known themes', () => {
        expect(resolveThemeId('midnight')).toBe('midnight')
    })

    it('falls back to the default theme', () => {
        expect(defaultThemeId).toBe('midnight')
        expect(resolveThemeId('unknown')).toBe('midnight')
        expect(resolveThemeId('')).toBe('midnight')
        expect(resolveThemeId(null)).toBe('midnight')
        expect(resolveThemeId(undefined)).toBe('midnight')
    })

    it('knows the shipped themes', () => {
        expect(themes.map((theme) => theme.id)).toEqual([
            'midnight',
            'meadow',
            'daylight',
            'accent',
            'pinstripe',
            'clear-glass',
            'classic-9x',
            'skinned',
            'backstage',
            'petal',
            'encore',
        ])
        expect(resolveThemeId('clear-glass')).toBe('clear-glass')
        expect(new Set(themes.map((theme) => theme.name)).size).toBe(themes.length)
    })

    it('knows a stylesheet for every theme', () => {
        for (const theme of themes) {
            expect(theme.stylesheet).toBe(`/themes/${theme.id}/theme.css`)
        }
    })
})

describe('resolveThemeVariant', () => {
    const accent = themeById('accent')
    const midnight = themeById('midnight')

    it('follows the mode of the device for the appearance system', () => {
        expect(resolveThemeVariant(accent, 'system', true)).toBe('dark')
        expect(resolveThemeVariant(accent, 'system', false)).toBe('light')
    })

    it('shows the chosen variant of a theme with both variants', () => {
        expect(resolveThemeVariant(accent, 'light', true)).toBe('light')
        expect(resolveThemeVariant(accent, 'dark', false)).toBe('dark')
    })

    it('shows the only variant of a theme with one variant', () => {
        expect(hasVariants(midnight)).toBe(false)
        expect(resolveThemeVariant(midnight, 'light', false)).toBe('dark')
        expect(resolveThemeVariant(midnight, 'system', false)).toBe('dark')
        expect(resolveThemeVariant(themeById('daylight'), 'dark', true)).toBe('light')
    })

    it('knows a preview picture per variant', () => {
        expect(themePreview(accent, 'dark')).toBe('/themes/accent/preview-dark.webp')
        expect(themeById('unknown').id).toBe('midnight')
    })
})

describe('applyTheme', () => {
    let doc: Document

    beforeEach(() => {
        doc = document.implementation.createHTMLDocument('test')
    })

    function themeLinks(): HTMLLinkElement[] {
        return [...doc.querySelectorAll<HTMLLinkElement>(`link#${themeLinkId}`)]
    }

    it('sets the theme and the theme API version on the root element', () => {
        applyTheme('midnight', undefined, doc)

        expect(doc.documentElement.dataset.theme).toBe('midnight')
        expect(doc.documentElement.dataset.themeApi).toBe(String(themeApiVersion))
    })

    it('sets the variant of the theme on the root element', () => {
        applyTheme('accent', 'dark', doc)
        expect(doc.documentElement.dataset.theme).toBe('accent')
        expect(doc.documentElement.dataset.themeVariant).toBe('dark')

        applyTheme('accent', 'light', doc)
        expect(doc.documentElement.dataset.themeVariant).toBe('light')

        // A variant the theme does not have, or none, shows its first variant.
        applyTheme('midnight', 'light', doc)
        expect(doc.documentElement.dataset.themeVariant).toBe('dark')
        applyTheme('clear-glass', undefined, doc)
        expect(doc.documentElement.dataset.themeVariant).toBe('light')
    })

    it('shows the default theme for an unknown id', () => {
        applyTheme('uploaded-1', 'dark', doc)

        expect(doc.documentElement.dataset.theme).toBe('midnight')
        expect(themeLinks()[0]?.getAttribute('href')).toBe('/themes/midnight/theme.css')
    })

    it('switches the stylesheet without a second link', () => {
        applyTheme('midnight', undefined, doc)
        applyTheme('pinstripe', undefined, doc)

        const links = themeLinks()
        expect(links).toHaveLength(1)
        expect(links[0]?.getAttribute('href')).toBe('/themes/pinstripe/theme.css')
    })

    it('creates the theme link if it is missing', () => {
        applyTheme('midnight', undefined, doc)

        const links = themeLinks()
        expect(links).toHaveLength(1)
        expect(links[0]?.rel).toBe('stylesheet')
        expect(links[0]?.getAttribute('href')).toBe('/themes/midnight/theme.css')
    })

    it('updates an existing link and keeps exactly one', () => {
        for (const href of ['/themes/old/theme.css', '/themes/other/theme.css']) {
            const link = doc.createElement('link')
            link.id = themeLinkId
            link.rel = 'stylesheet'
            link.href = href
            doc.head.append(link)
        }

        applyTheme('midnight', undefined, doc)

        const links = themeLinks()
        expect(links).toHaveLength(1)
        expect(links[0]?.getAttribute('href')).toBe('/themes/midnight/theme.css')
    })
})

describe('syncThemeColor', () => {
    afterEach(() => {
        document.documentElement.style.removeProperty(themeColorVariable)
        document.documentElement.style.removeProperty(statusBarColorVariable)
        document.head.querySelectorAll('meta[name="theme-color"]').forEach((meta) => meta.remove())
        localStorage.removeItem(lastThemeColorStorageKey)
    })

    function themeColorMeta(): HTMLMetaElement | null {
        return document.head.querySelector<HTMLMetaElement>('meta[name="theme-color"]')
    }

    it('hands the theme color of the theme to the browser', () => {
        const meta = document.createElement('meta')
        meta.name = 'theme-color'
        meta.content = '#000000'
        document.head.append(meta)
        document.documentElement.style.setProperty(themeColorVariable, '#43484f')

        syncThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#43484f')
    })

    it('creates the meta element if it is missing', () => {
        document.documentElement.style.setProperty(themeColorVariable, 'rgb(1 2 3)')

        syncThemeColor(document)

        expect(themeColorMeta()?.content).toBe('rgb(1 2 3)')
    })

    it('keeps the current color while the theme sets none', () => {
        const meta = document.createElement('meta')
        meta.name = 'theme-color'
        meta.content = '#43484f'
        document.head.append(meta)

        syncThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#43484f')
        expect(localStorage.getItem(lastThemeColorStorageKey)).toBeNull()
    })

    it('remembers the theme color for the next start', () => {
        document.documentElement.style.setProperty(themeColorVariable, '#2a6fe6')

        syncThemeColor(document)

        expect(localStorage.getItem(lastThemeColorStorageKey)).toBe('#2a6fe6')
    })

    it('still colors the bars when the storage is blocked', () => {
        document.documentElement.style.setProperty(themeColorVariable, '#2a6fe6')
        const blocked = {
            setItem: () => {
                throw new DOMException('blocked', 'SecurityError')
            },
        } as unknown as Storage

        syncThemeColor(document, blocked)

        expect(themeColorMeta()?.content).toBe('#2a6fe6')
    })

    it('hands the color of the status bar to the browser and remembers the theme color', () => {
        document.documentElement.style.setProperty(themeColorVariable, '#43484f')
        document.documentElement.style.setProperty(statusBarColorVariable, '#1b1e23')

        syncThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#1b1e23')
        // The app starts with the full-screen player closed, under the header.
        expect(localStorage.getItem(lastThemeColorStorageKey)).toBe('#43484f')
    })

    it('hands a color mixed from others to the browser as #rrggbb', () => {
        const mixed = 'color-mix(in srgb, rgb(249 255 4) 55%, #000000)'
        document.documentElement.style.setProperty(themeColorVariable, '#000000')
        document.documentElement.style.setProperty(statusBarColorVariable, mixed)

        syncThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#898c02')
        expect(document.body.querySelector('span')).toBeNull()
    })
})

describe('hexOfComputedColor', () => {
    it('reads the colors browsers compute', () => {
        expect(hexOfComputedColor('rgb(14, 16, 19)')).toBe('#0e1013')
        expect(hexOfComputedColor('rgba(255, 128, 0, 0.5)')).toBe('#ff8000')
        expect(hexOfComputedColor('rgb(255 128 0 / 50%)')).toBe('#ff8000')
        expect(hexOfComputedColor('color(srgb 0.5 0.25 0)')).toBe('#804000')
        expect(hexOfComputedColor('color(srgb 1.2 -0.1 0 / 0.4)')).toBe('#ff0000')
    })

    it('takes no other form', () => {
        expect(hexOfComputedColor('oklch(0.5 0.1 200)')).toBeNull()
        expect(hexOfComputedColor('color(display-p3 1 0 0)')).toBeNull()
        expect(hexOfComputedColor('rgb(var(--x))')).toBeNull()
        expect(hexOfComputedColor('')).toBeNull()
    })
})

describe('applyFullPlayer', () => {
    afterEach(() => {
        document.documentElement.removeAttribute(fullPlayerAttribute)
        document.documentElement.style.removeProperty(themeColorVariable)
        document.documentElement.style.removeProperty(statusBarColorVariable)
        document.head.querySelectorAll('meta[name="theme-color"]').forEach((meta) => meta.remove())
        localStorage.removeItem(lastThemeColorStorageKey)
    })

    function themeColorMeta(): string | undefined {
        return document.head.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content
    }

    it('marks the open player on the root and hands the color of the status bar on', () => {
        document.documentElement.style.setProperty(themeColorVariable, '#43484f')
        document.documentElement.style.setProperty(statusBarColorVariable, '#1b1e23')

        applyFullPlayer(true, document)

        expect(document.documentElement.getAttribute(fullPlayerAttribute)).toBe('open')
        expect(themeColorMeta()).toBe('#1b1e23')
    })

    it('removes the mark when the player closes and hands the theme color on again', () => {
        document.documentElement.setAttribute(fullPlayerAttribute, 'open')
        document.documentElement.style.setProperty(themeColorVariable, '#43484f')

        applyFullPlayer(false, document)

        expect(document.documentElement.hasAttribute(fullPlayerAttribute)).toBe(false)
        expect(themeColorMeta()).toBe('#43484f')
    })
})

describe('restoreThemeColor', () => {
    const originalSupports = window.CSS?.supports

    function themeColorMeta(): HTMLMetaElement | null {
        return document.head.querySelector<HTMLMetaElement>('meta[name="theme-color"]')
    }

    beforeEach(() => {
        const meta = document.createElement('meta')
        meta.name = 'theme-color'
        meta.content = '#43484f'
        document.head.append(meta)
        // The browser checks the remembered color with CSS.supports; here only hex colors count.
        window.CSS.supports = ((property: string, value: string) =>
            property === 'color' && /^#[0-9a-f]{6}$/i.test(value)) as typeof CSS.supports
    })

    afterEach(() => {
        document.head.querySelectorAll('meta[name="theme-color"]').forEach((meta) => meta.remove())
        localStorage.removeItem(lastThemeColorStorageKey)
        if (originalSupports) {
            window.CSS.supports = originalSupports
        }
    })

    it('starts with the theme color the app showed last', () => {
        localStorage.setItem(lastThemeColorStorageKey, '#2a6fe6')

        restoreThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#2a6fe6')
    })

    it('keeps the color of index.html without a remembered color', () => {
        restoreThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#43484f')
    })

    it('ignores a remembered value that is no color', () => {
        localStorage.setItem(lastThemeColorStorageKey, 'url(/x.png)')

        restoreThemeColor(document)

        expect(themeColorMeta()?.content).toBe('#43484f')
    })

    it('keeps the color of index.html when the storage is blocked', () => {
        const blocked = {
            getItem: () => {
                throw new DOMException('blocked', 'SecurityError')
            },
        } as unknown as Storage

        restoreThemeColor(document, blocked)

        expect(themeColorMeta()?.content).toBe('#43484f')
    })
})

describe('applyTheme and the layout options', () => {
    afterEach(() => {
        document.documentElement.style.removeProperty('--wmp-layout-breadcrumb')
        document.head.querySelectorAll(`link#${themeLinkId}`).forEach((link) => link.remove())
        layoutOptions.value = defaultLayoutOptions
    })

    it('reads the layout options of a theme once its stylesheet is loaded', () => {
        applyTheme('pinstripe', undefined, document)
        document.documentElement.style.setProperty('--wmp-layout-breadcrumb', 'header')
        expect(layoutOptions.value.breadcrumb).toBe('toolbar')

        document.head.querySelector(`link#${themeLinkId}`)?.dispatchEvent(new Event('load'))

        expect(layoutOptions.value.breadcrumb).toBe('header')
    })

    it('falls back to the defaults when the next theme sets no options', () => {
        document.documentElement.style.setProperty('--wmp-layout-breadcrumb', 'header')
        applyTheme('pinstripe', undefined, document)
        const link = () => document.head.querySelector(`link#${themeLinkId}`)
        link()?.dispatchEvent(new Event('load'))
        expect(layoutOptions.value.breadcrumb).toBe('header')

        document.documentElement.style.removeProperty('--wmp-layout-breadcrumb')
        applyTheme('meadow', undefined, document)
        link()?.dispatchEvent(new Event('load'))

        expect(layoutOptions.value).toEqual(defaultLayoutOptions)
    })
})

// A theme change without a reload: the strip under the status bar follows --wmp-theme-color by
// itself (CSS); the app hands the new color to the browser and remembers it once the stylesheet of
// the new theme applies, also after a quick change back and for a change of the variant.
describe('applyTheme and the theme color', () => {
    afterEach(() => {
        document.documentElement.style.removeProperty(themeColorVariable)
        document.head.querySelectorAll(`link#${themeLinkId}`).forEach((link) => link.remove())
        document.head.querySelectorAll('meta[name="theme-color"]').forEach((meta) => meta.remove())
        localStorage.removeItem(lastThemeColorStorageKey)
    })

    const link = () => document.head.querySelector<HTMLLinkElement>(`link#${themeLinkId}`)!
    const meta = () =>
        document.head.querySelector<HTMLMetaElement>('meta[name="theme-color"]')?.content

    /** The stylesheet of the shown theme arrives and sets its theme color. */
    function loaded(color: string): void {
        document.documentElement.style.setProperty(themeColorVariable, color)
        link().dispatchEvent(new Event('load'))
    }

    it('hands the color of the new theme to the browser once its stylesheet is loaded', () => {
        applyTheme('daylight', 'light', document)
        loaded('#f4f8fd')
        expect(meta()).toBe('#f4f8fd')

        applyTheme('midnight', 'dark', document)
        // Until the stylesheet of the new theme applies, the color of the shown theme stays.
        expect(meta()).toBe('#f4f8fd')
        loaded('#0e1013')

        expect(meta()).toBe('#0e1013')
        expect(localStorage.getItem(lastThemeColorStorageKey)).toBe('#0e1013')
    })

    it('ends with the color of the last theme after a quick change back', () => {
        applyTheme('daylight', 'light', document)
        loaded('#f4f8fd')

        applyTheme('midnight', 'dark', document)
        applyTheme('daylight', 'light', document)
        loaded('#f4f8fd')

        expect(meta()).toBe('#f4f8fd')
        expect(localStorage.getItem(lastThemeColorStorageKey)).toBe('#f4f8fd')
    })

    it('reads nothing again when the shown theme is applied again', () => {
        applyTheme('accent', 'light', document)
        Object.defineProperty(link(), 'sheet', { configurable: true, value: {} })
        loaded('#ebf0f5')
        const read = vi.spyOn(window, 'getComputedStyle')

        applyTheme('accent', 'light', document)

        expect(read).not.toHaveBeenCalled()
        expect(meta()).toBe('#ebf0f5')
        read.mockRestore()
    })

    it('hands the color of the other variant of the same stylesheet to the browser', () => {
        applyTheme('accent', 'light', document)
        loaded('#ebf0f5')

        applyTheme('accent', 'dark', document)
        loaded('#161f2a')

        expect(document.documentElement.dataset.themeVariant).toBe('dark')
        expect(meta()).toBe('#161f2a')
        expect(localStorage.getItem(lastThemeColorStorageKey)).toBe('#161f2a')
    })
})
