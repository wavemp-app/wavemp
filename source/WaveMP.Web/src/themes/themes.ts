// Registry of the themes: the themes shipped with WaveMP and the themes admins uploaded. A theme is
// exactly one CSS file plus graphics; shipped themes live under /assets/web/themes/<id>/ and are
// served at /themes/<id>/theme.css, uploaded themes come from the API
// (/api/v1/themes/<id>/files/...). The theme is loaded with a <link> element; applyTheme()
// switches it without reloading the page. Each theme has one or two variants (light and dark in one
// CSS file); the root element tells the shown variant in data-theme-variant, so the CSS of the
// theme selects it with [data-theme-variant='dark']. The id of the theme of a profile is any
// string the API accepts, and an unknown id (e.g. of a deleted theme) shows the default theme.

import { shallowRef } from 'vue'
import { mobileMediaQuery } from './breakpoints'
import { syncLayoutOptions } from './layoutOptions'
import { themeApiVersion } from './parts'

/** Variant of a theme: themes with both variants follow the appearance of the profile. */
export type ThemeVariant = 'light' | 'dark'

/** The appearance of a profile: which variant of a theme with both variants it sees. */
export type ThemeAppearance = 'system' | 'light' | 'dark'

export interface ThemeDefinition {
    readonly id: string
    /** Name of the theme; a proper name, the same in every language. */
    readonly name: string
    readonly stylesheet: string
    /** The variants of the theme; the first one is used where the appearance has no say. */
    readonly variants: readonly [ThemeVariant, ...ThemeVariant[]]
    /**
     * The preview pictures of an uploaded theme per variant. Shipped themes have none here; their
     * previews are /themes/<id>/preview-<variant>.webp.
     */
    readonly previews?: Readonly<Partial<Record<ThemeVariant, string>>>
    /** Whether an admin uploaded the theme. */
    readonly custom?: boolean
}

function builtIn(
    id: string,
    name: string,
    variants: readonly [ThemeVariant, ...ThemeVariant[]],
): ThemeDefinition {
    return { id, name, stylesheet: `/themes/${id}/theme.css`, variants }
}

export const themes = [
    builtIn('midnight', 'Midnight', ['dark']),
    builtIn('meadow', 'Meadow', ['light']),
    builtIn('daylight', 'Daylight', ['light']),
    builtIn('accent', 'Accent', ['light', 'dark']),
    builtIn('pinstripe', 'Pinstripe', ['light']),
    builtIn('clear-glass', 'Clear Glass', ['light', 'dark']),
    builtIn('classic-9x', 'Classic 9x', ['light']),
    builtIn('skinned', 'Skinned', ['dark']),
    builtIn('backstage', 'Backstage', ['dark']),
    builtIn('petal', 'Petal', ['light', 'dark']),
    builtIn('encore', 'Encore', ['dark']),
] as const satisfies readonly ThemeDefinition[]

export type ThemeId = (typeof themes)[number]['id']

export const defaultThemeId: ThemeId = 'midnight'

export const defaultThemeAppearance: ThemeAppearance = 'system'

/** Id of the <link> element that loads the theme (set in index.html for the first paint). */
export const themeLinkId = 'wavemp-theme'

/** Media query of the dark mode of the device, which the appearance "system" follows. */
export const darkModeMediaQuery = '(prefers-color-scheme: dark)'

/**
 * The themes admins uploaded, after the shipped ones (see src/themes/custom.ts). Reactive, so the
 * theme of a profile applies as soon as the list is known; remembered for the first paint.
 */
export const customThemes = shallowRef<readonly ThemeDefinition[]>([])

/** Every theme a profile can choose: the shipped themes, then the uploaded ones. */
export function availableThemes(): readonly ThemeDefinition[] {
    return [...themes, ...customThemes.value]
}

/** Whether a theme with the id exists, shipped or uploaded. */
export function isThemeId(value: string): boolean {
    return availableThemes().some((theme) => theme.id === value)
}

/** Returns the given theme if it exists, otherwise the default theme. */
export function resolveThemeId(candidate?: string | null): string {
    return candidate && isThemeId(candidate) ? candidate : defaultThemeId
}

export function themeById(id: string): ThemeDefinition {
    return availableThemes().find((theme) => theme.id === id) ?? themes[0]
}

/** Whether the theme has a light and a dark variant, so the appearance of the profile applies. */
export function hasVariants(theme: ThemeDefinition): boolean {
    return theme.variants.length > 1
}

/**
 * The variant of a theme to show: the variant the appearance asks for if the theme has it ("system"
 * asks for the mode of the device), otherwise the first variant of the theme.
 */
export function resolveThemeVariant(
    theme: ThemeDefinition,
    appearance: ThemeAppearance,
    systemDark: boolean,
): ThemeVariant {
    const wanted: ThemeVariant =
        appearance === 'system' ? (systemDark ? 'dark' : 'light') : appearance
    return theme.variants.includes(wanted) ? wanted : theme.variants[0]
}

/** URL of the preview picture of a variant of a theme (shown on the settings page). */
export function themePreview(theme: ThemeDefinition, variant: ThemeVariant): string {
    if (theme.previews) {
        return theme.previews[variant] ?? theme.previews[theme.variants[0]] ?? ''
    }

    return `/themes/${theme.id}/preview-${variant}.webp`
}

/**
 * Activates a theme: sets data-theme, data-theme-variant and data-theme-api on <html> and points
 * the theme <link> at its stylesheet. There is always exactly one theme link. Without a variant
 * the first variant of the theme is shown. The shown theme again (e.g. the same choice of a
 * profile, read anew from the server) changes nothing: reading its theme color and layout options
 * again would make the browser style the whole page an extra time.
 */
export function applyTheme(id: string, variant?: ThemeVariant, doc: Document = document): void {
    const theme = themeById(id)
    const shown = variant && theme.variants.includes(variant) ? variant : theme.variants[0]
    const root = doc.documentElement
    const current = doc.querySelectorAll<HTMLLinkElement>(`link#${themeLinkId}`)
    if (
        root.dataset.theme === theme.id &&
        root.dataset.themeVariant === shown &&
        root.dataset.themeApi === String(themeApiVersion) &&
        current.length === 1 &&
        current[0]!.getAttribute('href') === theme.stylesheet &&
        current[0]!.sheet
    ) {
        return
    }

    root.dataset.theme = theme.id
    root.dataset.themeVariant = shown
    root.dataset.themeApi = String(themeApiVersion)

    const links = [...doc.querySelectorAll<HTMLLinkElement>(`link#${themeLinkId}`)]
    let link = links.shift()
    for (const duplicate of links) {
        duplicate.remove()
    }

    if (!link) {
        link = doc.createElement('link')
        link.id = themeLinkId
        link.rel = 'stylesheet'
        doc.head.append(link)
    }

    // The theme color and the layout options of the theme are known once its stylesheet is loaded.
    const syncFromTheme = () => {
        syncThemeColor(doc)
        syncLayoutOptions(doc)
    }
    if (link.getAttribute('href') !== theme.stylesheet) {
        link.setAttribute('href', theme.stylesheet)
        link.addEventListener('load', syncFromTheme, { once: true })
    } else if (link.sheet) {
        // Same stylesheet (also another variant of it): its values may have changed at once.
        syncFromTheme()
    } else {
        link.addEventListener('load', syncFromTheme, { once: true })
    }
}

/** Name of the meta element browsers color their bars and the status bar with. */
export const themeColorMetaName = 'theme-color'

/** Variable of the theme API with the theme color (THEMING.md, section "Areas"). */
export const themeColorVariable = '--wmp-theme-color'

/**
 * Variable of the base with the color of the status bar: the theme color, or the color at the top
 * of the full-screen player while it is open on a phone (THEMING.md, "Status bar and header").
 */
export const statusBarColorVariable = '--wmp-status-bar-color'

/** Attribute on <html> while the full-screen player is open ("open"); the base CSS reads it. */
export const fullPlayerAttribute = 'data-full-player'

/**
 * Media conditions under which a theme may set another theme color (THEMING.md, "Status bar and
 * header"): the layout (phones have another bar at the top than the desktop), the installed app,
 * where the status bar of iOS lies directly on top of the header, and the accessibility settings
 * that make a theme paint its header plainer. When one of them changes while the app is open, the
 * theme color is handed to the browser again (useThemeSync).
 */
export const themeColorMediaQueries: readonly string[] = [
    mobileMediaQuery,
    '(display-mode: standalone)',
    '(prefers-reduced-transparency: reduce)',
    '(prefers-contrast: more)',
    '(forced-colors: active)',
]

/**
 * Key in localStorage of the theme color the app showed last. It belongs to the device: the next
 * start colors the status bar with it before the stylesheet of the theme is loaded.
 */
export const lastThemeColorStorageKey = 'wavemp.themeColor.v1'

function defaultStorage(): Storage | null {
    try {
        return window.localStorage
    } catch {
        return null
    }
}

/** Sets <meta name="theme-color">, creating it if it is missing. */
function setThemeColorMeta(doc: Document, color: string): void {
    let meta = doc.head.querySelector<HTMLMetaElement>(`meta[name="${themeColorMetaName}"]`)
    if (!meta) {
        meta = doc.createElement('meta')
        meta.name = themeColorMetaName
        doc.head.append(meta)
    }

    if (meta.content !== color) {
        meta.content = color
    }
}

/** A color without nested functions: a hex value, a name, or rgb() or hsl() of plain numbers. */
const plainColorPattern = /^(?:#[0-9a-f]{3,8}|[a-z]+|(?:rgb|hsl)a?\([^()]*\))$/i

/**
 * #rrggbb of a computed color as browsers serialize it, rgb() or rgba() with commas or spaces, or
 * color(srgb ...) with channels from 0 to 1; null for any other form. Its transparency is left out.
 */
export function hexOfComputedColor(color: string): string | null {
    const srgb = /^color\(srgb\s+([^)]*)\)$/i.exec(color.trim())
    const legacy = srgb ? null : /^rgba?\(([^)]*)\)$/i.exec(color.trim())
    const values = (srgb ?? legacy)?.[1]
        ?.split(/[\s,/]+/)
        .filter(Boolean)
        .slice(0, 3)
        .map(Number)
    if (!values || values.length < 3 || values.some((value) => !Number.isFinite(value))) {
        return null
    }

    const scale = srgb ? 255 : 1
    return `#${values
        .map((value) => Math.round(Math.min(255, Math.max(0, value * scale))))
        .map((value) => value.toString(16).padStart(2, '0'))
        .join('')}`
}

/**
 * The color in a form browsers take in <meta name="theme-color">: a plain color as it is, a color
 * computed from others (color-mix() with the cover color, a relative color) as #rrggbb, read from
 * the computed style of a probe element. Stays as it is where the browser cannot resolve it.
 */
function metaColor(doc: Document, color: string): string {
    if (plainColorPattern.test(color) || !doc.body || !doc.defaultView) {
        return color
    }

    const probe = doc.createElement('span')
    probe.hidden = true
    probe.style.color = color
    if (probe.style.color === '') {
        return color
    }

    doc.body.append(probe)
    try {
        return hexOfComputedColor(doc.defaultView.getComputedStyle(probe).color) ?? color
    } finally {
        probe.remove()
    }
}

/**
 * Hands the color of the status bar to the browser: <meta name="theme-color"> colors the status
 * bar of the installed app and the bars of the browser, so they blend into the area below them. It
 * is the theme color of the active theme (--wmp-theme-color, the top of the header), or the color
 * at the top of the full-screen player while it is open on a phone (--wmp-status-bar-color of the
 * base). Keeps the current value while the theme sets none. The theme color is remembered for the
 * next start (restoreThemeColor), which begins with the header.
 */
export function syncThemeColor(
    doc: Document = document,
    storage: Storage | null = defaultStorage(),
): void {
    const view = doc.defaultView
    if (!view) {
        return
    }

    const style = view.getComputedStyle(doc.documentElement)
    const color = style.getPropertyValue(themeColorVariable).trim()
    if (color === '') {
        return
    }

    const statusBar = style.getPropertyValue(statusBarColorVariable).trim() || color
    setThemeColorMeta(doc, metaColor(doc, statusBar))
    try {
        storage?.setItem(lastThemeColorStorageKey, color)
    } catch {
        // Storage may be full or blocked; the next start then begins with the color of index.html.
    }
}

/**
 * Tells the base CSS whether the full-screen player is open (data-full-player="open" on <html>):
 * on a phone the status bar then shows the color at the top of the player instead of the header
 * color, and the header color again once it closes. Hands the new color to the browser at once.
 */
export function applyFullPlayer(open: boolean, doc: Document = document): void {
    const root = doc.documentElement
    if (open) {
        root.setAttribute(fullPlayerAttribute, 'open')
    } else {
        root.removeAttribute(fullPlayerAttribute)
    }
    syncThemeColor(doc)
}

/**
 * Colors the status bar and the bars of the browser with the theme color the app showed last, at
 * the start of the app, before the stylesheet of its theme is loaded: the installed app on iOS
 * draws its status bar in the theme color from its launch on. Takes only a valid color; otherwise
 * the color of index.html stays.
 */
export function restoreThemeColor(
    doc: Document = document,
    storage: Storage | null = defaultStorage(),
): void {
    let color: string | null = null
    try {
        color = storage?.getItem(lastThemeColorStorageKey)?.trim() ?? null
    } catch {
        return
    }

    const css = doc.defaultView?.CSS
    if (!color || color.length > 64 || !css?.supports('color', color)) {
        return
    }

    setThemeColorMeta(doc, color)
}
