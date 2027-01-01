// Guard for the theme API: parts, variables, icon slots, the breakpoint and the theme Midnight
// must match THEMING.md, the base CSS, the components and the files under /assets/web.
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { describe, expect, it } from 'vitest'
import { desktopMediaQuery, mobileMediaQuery } from '../breakpoints'
import { iconSlotNames, iconSlots } from '../iconSlots'
import { devPartPrefix, parts, themeApiVersion } from '../parts'
import { themePreview, themes } from '../themes'
import { nonSubjectHasSelectors } from './selectors'

// Not new URL(..., import.meta.url): Vite rewrites that pattern into an asset URL.
const sourceDirectory = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '../..')
const repositoryRoot = path.resolve(sourceDirectory, '../../..')
const webAssets = path.join(repositoryRoot, 'assets', 'web')
const stylesDirectory = path.join(sourceDirectory, 'styles')

const runtimeVariables = [
    '--wmp-slider-value',
    '--wmp-tree-level',
    '--wmp-menu-x',
    '--wmp-menu-y',
    '--wmp-menu-max-height',
    '--wmp-menu-anchor-width',
    '--wmp-profile-color',
    '--wmp-swatch-color',
    '--wmp-progress-value',
    '--wmp-meter-value',
    '--wmp-bar-value',
    '--wmp-agreement',
    '--wmp-video-aspect-ratio',
    '--wmp-video-ambient-color',
    '--wmp-line-progress',
    '--wmp-word-progress',
    '--wmp-item-count',
    '--wmp-active-index',
    '--wmp-indicator-x',
    '--wmp-indicator-y',
    '--wmp-indicator-width',
    '--wmp-indicator-height',
    '--wmp-crop-scale',
    '--wmp-crop-x',
    '--wmp-crop-y',
    '--wmp-cover-color',
    '--wmp-cover-color-contrast',
    '--wmp-marquee-distance',
    '--wmp-marquee-duration',
    '--wmp-swipe-offset',
    '--wmp-swipe-progress',
    '--wmp-swipe-duration',
    '--wmp-resume-notice-space',
    '--wmp-resume-notice-overlap',
    '--wmp-piece-start',
    '--wmp-piece-length',
    '--wmp-playhead',
]

function read(file: string): string {
    return readFileSync(file, 'utf8')
}

/** CSS without comments, so that only rules are checked. */
function readCss(file: string): string {
    return read(file).replace(/\/\*[\s\S]*?\*\//g, '')
}

function filesIn(directory: string, extension: string): string[] {
    return readdirSync(directory).flatMap((name) => {
        const file = path.join(directory, name)
        if (statSync(file).isDirectory()) {
            return name === '__tests__' ? [] : filesIn(file, extension)
        }
        return name.endsWith(extension) ? [file] : []
    })
}

/** Content of a "## Heading" section of a Markdown document, up to the next "## " heading. */
function section(markdown: string, heading: string): string {
    const start = markdown.indexOf(`\n## ${heading}\n`)
    expect(start, `section ## ${heading}`).toBeGreaterThanOrEqual(0)
    const end = markdown.indexOf('\n## ', start + 1)
    return markdown.slice(start, end < 0 ? undefined : end)
}

/** Names in backticks in the first column of the table rows of a Markdown text. */
function firstColumnNames(markdown: string): string[] {
    return [...markdown.matchAll(/^\| `([^`]+)` \|/gm)].map((match) => match[1] ?? '')
}

function unique(values: Iterable<string>): string[] {
    return [...new Set(values)].sort()
}

const theming = read(path.join(repositoryRoot, 'THEMING.md'))
const tokens = readCss(path.join(stylesDirectory, 'tokens.css'))
const iconsCss = readCss(path.join(stylesDirectory, 'icons.css'))
const baseCssFiles = filesIn(stylesDirectory, '.css').filter((file) => !file.endsWith('dev.css'))
const declaredVariables = unique(
    [...tokens.matchAll(/^\s*(--wmp-[a-z0-9-]+)\s*:/gm)].map((match) => match[1] ?? ''),
)

describe('THEMING.md', () => {
    it('documents the current version of the theme API', () => {
        expect(theming).toContain(`\nVersion ${themeApiVersion}\n`)
        expect(read(path.join(sourceDirectory, '..', 'index.html'))).toContain(
            `data-theme-api="${themeApiVersion}"`,
        )
    })

    it('documents exactly the parts of the theme API', () => {
        const documented = unique(firstColumnNames(section(theming, 'Parts')))
        expect(documented).toEqual(unique(parts))
    })

    it('documents every variable of the base and only existing ones', () => {
        const known = new Set([...declaredVariables, ...runtimeVariables])
        const mentioned = unique(
            [...theming.matchAll(/--wmp-[a-z0-9<>-]*[a-z0-9>]/g)]
                .map((match) => match[0])
                .filter((name) => !name.includes('<')),
        )

        expect(declaredVariables.filter((name) => !mentioned.includes(name))).toEqual([])
        expect(runtimeVariables.filter((name) => !mentioned.includes(name))).toEqual([])
        expect(mentioned.filter((name) => !known.has(name))).toEqual([])
    })

    it('documents every icon slot with its default file', () => {
        const rows = section(theming, 'Icons')
        for (const slot of iconSlotNames) {
            expect(rows, slot).toContain(
                `| \`${slot}\` | \`--wmp-icon-${slot}\` | \`${iconSlots[slot].file}\` |`,
            )
        }
        expect(unique(firstColumnNames(rows))).toEqual(unique(iconSlotNames))
    })
})

describe('parts in the code', () => {
    it('are all part of the theme API', () => {
        const known = new Set<string>(parts)
        const used = new Map<string, string>()
        for (const file of filesIn(sourceDirectory, '.vue')) {
            for (const match of read(file).matchAll(
                /(?<![:\w-])(?:data-part|part)="([a-z0-9-]+)"/g,
            )) {
                used.set(match[1] ?? '', path.relative(sourceDirectory, file))
            }
        }
        for (const file of baseCssFiles) {
            for (const match of readCss(file).matchAll(/\[data-part='([a-z0-9-]+)'\]/g)) {
                used.set(match[1] ?? '', path.relative(sourceDirectory, file))
            }
        }

        const unknown = [...used]
            .filter(([name]) => !known.has(name) && !name.startsWith(devPartPrefix))
            .map(([name, file]) => `${name} (${file})`)
        expect(unknown).toEqual([])
    })
})

describe('variables in the base CSS', () => {
    it('are declared in tokens.css or set at runtime', () => {
        const known = new Set([...declaredVariables, ...runtimeVariables])
        const used = unique(
            baseCssFiles.flatMap((file) =>
                [...readCss(file).matchAll(/var\((--wmp-[a-z0-9-]+)/g)].map(
                    (match) => match[1] ?? '',
                ),
            ),
        )
        expect(used.filter((name) => !known.has(name))).toEqual([])
    })
})

describe('icon slots', () => {
    it('are mapped in icons.css and have their default in tokens.css', () => {
        for (const slot of iconSlotNames) {
            expect(iconsCss, slot).toContain(
                `[data-icon='${slot}'] {\n        --_icon: var(--wmp-icon-${slot});`,
            )
            expect(tokens, slot).toContain(`--wmp-icon-${slot}: url('${iconSlots[slot].file}');`)
        }
    })

    it('refer to existing files', () => {
        for (const slot of iconSlotNames) {
            expect(existsSync(path.join(webAssets, iconSlots[slot].file)), slot).toBe(true)
        }
    })

    it('use every shipped icon file', () => {
        const referenced = new Set(iconSlotNames.map((slot) => iconSlots[slot].file))
        const phosphor = path.join(webAssets, 'icons', 'phosphor')
        const shipped = filesIn(phosphor, '.svg').map(
            (file) => `/${path.relative(webAssets, file).replaceAll('\\', '/')}`,
        )

        expect(shipped.length).toBeGreaterThan(0)
        expect(shipped.filter((file) => !referenced.has(file))).toEqual([])
    })
})

describe('breakpoint', () => {
    it('is the same in the code and in the base CSS', () => {
        expect(desktopMediaQuery).toBe('(width >= 64rem)')
        expect(mobileMediaQuery).toBe('(width < 64rem)')

        const layout = readCss(path.join(stylesDirectory, 'layout.css'))
        const mobile = readCss(path.join(stylesDirectory, 'mobile.css'))
        expect(layout).toContain(`@media ${desktopMediaQuery} {`)
        expect(mobile).toContain(`@media ${mobileMediaQuery} {`)

        // No other width breakpoints in the base CSS.
        const widthQueries = baseCssFiles.flatMap((file) =>
            [...readCss(file).matchAll(/@media ([^{]*width[^{]*)\{/g)].map((match) =>
                (match[1] ?? '').trim(),
            ),
        )
        expect(
            unique(widthQueries).filter(
                (query) => query !== desktopMediaQuery && query !== mobileMediaQuery,
            ),
        ).toEqual([])
    })
})

// The installed app on iOS has an opaque status bar. iOS takes its color from the background color
// of a fixed element at the top edge of the page that is at least a few points high (4px were too
// few, 6px enough) and lays a blur of the page under it without one. The strip status-bar-backdrop
// is that element (THEMING.md, "Responsive layout"); the screenshots of scripts/ios-simulators.ps1
// showed the blur while the strip was 0px high there and painted its color as an image.
describe('status bar of the installed app', () => {
    const layout = readCss(path.join(stylesDirectory, 'layout.css'))
    const strip = /\n {4}\[data-part='status-bar-backdrop'\] \{([^}]*)\}/.exec(layout)?.[1] ?? ''

    it('keeps the area of the shell at the top at least 6 pixels high in standalone mode', () => {
        expect(tokens).toMatch(/--wmp-safe-area-top: env\(safe-area-inset-top, 0px\);/)
        const standalone = new RegExp(
            String.raw`@media \(display-mode: standalone\) \{\s*:root \{\s*` +
                String.raw`--wmp-safe-area-top: max\(env\(safe-area-inset-top, 0px\), ([\d.]+)rem\);`,
        ).exec(tokens)
        expect(standalone).not.toBeNull()
        expect(Number(standalone?.[1]) * 16).toBeGreaterThanOrEqual(6)
    })

    it('fills it with a strip in the theme color as background color', () => {
        expect(strip).toMatch(/position: fixed !important;/)
        expect(strip).toMatch(/inset: 0 0 auto !important;/)
        expect(strip).toMatch(/block-size: var\(--wmp-safe-area-top\) !important;/)
        expect(strip).toMatch(/background-color: var\(--wmp-status-bar-color, Canvas\) !important;/)
        expect(strip).toMatch(/background-image: none !important;/)
    })

    it('starts the app, the overlays and the profile selection below it', () => {
        const mobile = readCss(path.join(stylesDirectory, 'mobile.css'))
        const profiles = readCss(path.join(stylesDirectory, 'profiles.css'))
        expect(layout).toMatch(/padding: var\(--wmp-safe-area-top\) var\(--wmp-safe-area-right\)/)
        expect(mobile).toMatch(/padding: var\(--wmp-safe-area-top\) 0 0 !important;/)
        expect(mobile.match(/inset: var\(--wmp-safe-area-top\)/g)).toHaveLength(3)
        expect(profiles).toMatch(/max\(var\(--wmp-space-xl\), var\(--wmp-safe-area-top\)\)/)
        const shellCss = baseCssFiles.map(readCss).join('\n')
        expect(shellCss.match(/env\(safe-area-inset-top/g)).toHaveLength(3)
    })

    it('is one element of the page, kept from the profile selection into the app', () => {
        const app = read(path.join(sourceDirectory, 'App.vue'))
        const template = app.slice(app.indexOf('<template>'))
        expect(template.match(/data-part="status-bar-backdrop"/g)).toHaveLength(1)
        expect(template.indexOf('data-part="status-bar-backdrop"')).toBeLessThan(
            template.indexOf('<RouterView'),
        )
        for (const file of filesIn(path.join(sourceDirectory, 'components'), '.vue')) {
            expect(read(file), file).not.toContain('data-part="status-bar-backdrop"')
        }
    })

    it('paints a status bar beside the page with a strip along the right edge', () => {
        const side = /\n {4}\[data-part='status-bar-side'\] \{([^}]*)\}/.exec(layout)?.[1] ?? ''
        expect(side).toMatch(/position: fixed !important;/)
        expect(side).toMatch(/inset: 0 0 0 auto !important;/)
        expect(side).toMatch(/display: none !important;/)
        expect(side).toMatch(/background-color: var\(--wmp-status-bar-color, Canvas\) !important;/)
        expect(side).toMatch(/background-image: none !important;/)
        // iOS took the color from a strip of 6px, not from one of 1px.
        const width = /inline-size: ([\d.]+)rem !important;/.exec(side)?.[1]
        expect(Number(width) * 16).toBeGreaterThanOrEqual(6)
        const shown = String.raw`:root\[data-status-bar-side='right'\]`
        expect(layout).toMatch(
            new RegExp(
                String.raw`${shown} \[data-part='status-bar-side'\] \{\s*display: block !important;`,
            ),
        )
        // The app keeps its content beside the strip.
        expect(tokens).toMatch(
            new RegExp(
                String.raw`${shown} \{\s*--wmp-safe-area-right: ` +
                    String.raw`max\(env\(safe-area-inset-right, 0px\), 0\.75rem\);`,
            ),
        )
        const app = read(path.join(sourceDirectory, 'App.vue'))
        const template = app.slice(app.indexOf('<template>'))
        expect(template.match(/data-part="status-bar-side"/g)).toHaveLength(1)
        expect(template.indexOf('data-part="status-bar-side"')).toBeLessThan(
            template.indexOf('<RouterView'),
        )
    })

    it('is kept free by the shipped themes', () => {
        for (const theme of themes) {
            const css = readCss(path.join(webAssets, theme.stylesheet))
            expect(css, theme.id).not.toMatch(/env\(safe-area-inset-top/)
        }
    })

    // While the full-screen player is open on a phone, the status bar continues its top instead of
    // the header (THEMING.md, "Status bar and header").
    it('takes the color at the top of the full-screen player while it is open on a phone', () => {
        expect(tokens).toMatch(/--wmp-player-theme-color: var\(--wmp-theme-color\);/)
        expect(tokens).toMatch(
            /:root \{\s*--wmp-status-bar-color: var\(--wmp-theme-color\) !important;\s*\}/,
        )
        expect(tokens).toMatch(
            new RegExp(
                String.raw`@media \(width < 64rem\) \{\s*:root\[data-full-player='open'\] \{\s*` +
                    String.raw`--wmp-status-bar-color: var\(--wmp-player-theme-color\) !important;`,
            ),
        )
        expect(mobileMediaQuery).toBe('(width < 64rem)')
    })

    it('continues the top of the full-screen player in every shipped theme', () => {
        for (const theme of themes) {
            const css = readCss(path.join(webAssets, theme.stylesheet))
            expect(css, theme.id).toMatch(/--wmp-player-theme-color:/)
            // A plain color, which the browser can take for its status bar: no gradient or picture.
            const values = [...css.matchAll(/--wmp-player-theme-color:\s*([^;]+);/g)].map(
                (match) => match[1] ?? '',
            )
            for (const value of values) {
                expect(value, theme.id).not.toMatch(/url\(|gradient\(/)
            }
        }
    })

    // The profile selection has no header: in the installed app its page starts in the color of
    // the status bar and fades into the background of the theme (THEMING.md, "Status bar and
    // header"). The status bar itself keeps the theme color there.
    it('lets the profile selection start in the color of the status bar', () => {
        const profiles = readCss(path.join(stylesDirectory, 'profiles.css'))
        const fade = (color: string) =>
            String.raw`background:\s*linear-gradient\(\s*${color}\s*` +
            String.raw`calc\(var\(--wmp-safe-area-top\) \+ 0\.5rem\),\s*` +
            String.raw`transparent calc\(var\(--wmp-safe-area-top\) \+ 3\.5rem\)\s*\),\s*` +
            String.raw`var\(--wmp-profile-select-background\);`
        const standalone = profiles.slice(profiles.indexOf('@media (display-mode: standalone)'))
        expect(standalone).toMatch(
            new RegExp(
                String.raw`^@media \(display-mode: standalone\) \{\s*` +
                    String.raw`\[data-part='profile-select'\] \{\s*` +
                    fade(String.raw`var\(--wmp-status-bar-color, Canvas\)`),
            ),
        )
        expect(standalone).toMatch(
            new RegExp(
                fade(String.raw`rgb\(from var\(--wmp-status-bar-color, Canvas\) r g b / 1\)`),
            ),
        )
        // With the status bar beside the page, the page fades in from its right edge as well.
        const side = (color: string) =>
            String.raw`:root\[data-status-bar-side='right'\] \[data-part='profile-select'\] \{\s*` +
            String.raw`background:\s*linear-gradient\(\s*${color}\s*` +
            String.raw`calc\(var\(--wmp-safe-area-top\) \+ 0\.5rem\),\s*` +
            String.raw`transparent calc\(var\(--wmp-safe-area-top\) \+ 3\.5rem\)\s*\),\s*` +
            String.raw`linear-gradient\(\s*to left,\s*${color}\s*` +
            String.raw`calc\(var\(--wmp-safe-area-right\) \+ 0\.5rem\),\s*` +
            String.raw`transparent calc\(var\(--wmp-safe-area-right\) \+ 3\.5rem\)\s*\),\s*` +
            String.raw`var\(--wmp-profile-select-background\);`
        expect(standalone).toMatch(
            new RegExp(side(String.raw`var\(--wmp-status-bar-color, Canvas\)`)),
        )
        expect(standalone).toMatch(
            new RegExp(
                side(String.raw`rgb\(from var\(--wmp-status-bar-color, Canvas\) r g b / 1\)`),
            ),
        )
    })

    it('keeps the start of the profile selection in every shipped theme', () => {
        for (const theme of [
            ...themes.map((item) => item.stylesheet),
            '../theme-template/theme.css',
        ]) {
            const css = readCss(path.join(webAssets, theme))
            // A background of the page itself would replace the layer of the base; themes set
            // --wmp-profile-select-background instead.
            const rules = [...css.matchAll(/\[data-part='profile-select'\]\s*\{([^}]*)\}/g)]
            for (const rule of rules) {
                expect(rule[1], theme).not.toMatch(/(^|[\s;])background(-image)?\s*:/)
            }
        }
    })
})

// Safari on iOS zooms into fields with text below 16 px; the base keeps them at least that large on
// touch devices instead of locking the zoom of the page (THEMING.md, "Form fields on touch devices").
describe('form fields on touch devices', () => {
    it('are at least 16 pixels in the base, which no theme rule can undercut', () => {
        const components = readCss(path.join(stylesDirectory, 'components.css'))
        const block = /@media \(pointer: coarse\) \{([\s\S]*?)\n {4}\}/.exec(components)?.[1] ?? ''
        expect(block).toMatch(/\binput:not\(/)
        expect(block).toMatch(/\bselect,/)
        expect(block).toMatch(/\btextarea \{/)
        for (const type of ['checkbox', 'radio', 'range', 'file']) {
            expect(block).toContain(`[type='${type}']`)
        }
        expect(block).toMatch(
            /font-size: max\(16px, var\(--wmp-font-size-field-touch\)\) !important;/,
        )
        expect(tokens).toMatch(/--wmp-font-size-field-touch: 1rem;/)
    })

    it('are not shrunk below 16 pixels through the variable by a shipped theme', () => {
        for (const theme of themes) {
            const css = readCss(path.join(webAssets, theme.stylesheet))
            for (const [, value] of css.matchAll(/--wmp-font-size-field-touch:\s*([^;]+);/g)) {
                const rem = /^([\d.]+)rem$/.exec(value?.trim() ?? '')?.[1]
                const px = /^([\d.]+)px$/.exec(value?.trim() ?? '')?.[1]
                const pixels = rem ? Number(rem) * 16 : Number(px)
                expect(pixels, `${theme.id}: ${value}`).toBeGreaterThanOrEqual(16)
            }
        }
    })

    it('keep the zoom of the page free', () => {
        const html = read(path.join(sourceDirectory, '..', 'index.html'))
        const viewport = /<meta name="viewport" content="([^"]*)"/.exec(html)?.[1]
        expect(viewport).toBeDefined()
        expect(viewport).not.toMatch(/maximum-scale|minimum-scale|user-scalable/)
    })
})

/**
 * The blocks of the at-rules with exactly this prelude (e.g. "@media (hover: hover)"), without
 * their braces, found by counting the braces of the CSS.
 */
function atRuleBlocks(css: string, prelude: string): string[] {
    const blocks: string[] = []
    let from = 0
    for (;;) {
        const start = css.indexOf(`${prelude} {`, from)
        if (start < 0) {
            return blocks
        }
        const open = start + prelude.length + 1
        let depth = 0
        let end = open
        for (; end < css.length; end++) {
            depth += css[end] === '{' ? 1 : css[end] === '}' ? -1 : 0
            if (depth === 0) {
                break
            }
        }
        blocks.push(css.slice(open + 1, end))
        from = end
    }
}

/** The media query of the scrollbars of a theme: a mouse or a touchpad, no touch screen. */
const scrollbarMedia = '@media (hover: hover) and (pointer: fine)'

/** The block of the standard scrollbar properties for browsers without the scrollbar parts. */
const standardScrollbarSupports = '@supports not selector(::-webkit-scrollbar)'

// A :has() before the last compound of a selector (A:has(B) C) lets Chromium restyle every element
// of the page on every change of the DOM, e.g. for each page of a long list (THEMING.md, "Rules").
describe('selectors with :has()', () => {
    it('are found where the :has() is followed by another compound', () => {
        expect(
            nonSubjectHasSelectors(`
                @media (width >= 64rem) {
                    [data-part='a']:has(> [data-part='b']) > [data-part='c'],
                    [data-part='d'] > [data-part='e']:has(~ [data-part='f']) { color: red; }
                    [data-part='g']:not(:has([aria-current='page'])) > [data-part='h'] { color: red; }
                    :is([data-part='i']:has(*) [data-part='j']) { color: red; }
                    [data-part='k'] [data-part='l']:is(:hover, :has(~ [data-part='l']:hover)) {
                        color: red;
                    }
                }`),
        ).toEqual([
            "[data-part='a']:has(> [data-part='b']) > [data-part='c']",
            "[data-part='g']:not(:has([aria-current='page'])) > [data-part='h']",
            ":is([data-part='i']:has(*) [data-part='j'])",
        ])
    })

    it('style only the element they are anchored on, in the base CSS and the shipped themes', () => {
        const files = [
            ...filesIn(stylesDirectory, '.css'),
            ...themes.map((theme) => path.join(webAssets, theme.stylesheet)),
        ]
        const found = files.flatMap((file) =>
            nonSubjectHasSelectors(readCss(file)).map(
                (selector) =>
                    `${path.relative(repositoryRoot, file).split(path.sep).join('/')}: ${selector}`,
            ),
        )
        expect(found).toEqual([])
    })
})

// Chrome draws the scrollbar parts (::-webkit-scrollbar...) of an element only while neither
// scrollbar-color nor scrollbar-width is set on it, and scrollbar-color is inherited, so the
// standard properties may only apply where the parts are unknown (THEMING.md, "Scrollbars").
describe('scrollbars', () => {
    it('are left to the themes by the base styles', () => {
        for (const file of baseCssFiles) {
            const css = readCss(file)
            expect(css, file).not.toMatch(/scrollbar-color\s*:/)
            for (const [, value] of css.matchAll(/scrollbar-width\s*:\s*([^;]+);/g)) {
                expect(value, file).toBe('none')
            }
        }
    })

    for (const theme of themes) {
        describe(theme.id, () => {
            const css = readCss(path.join(webAssets, theme.stylesheet))
            const blocks = atRuleBlocks(css, scrollbarMedia)
            const scrollbarCss = blocks.join('\n')

            it('styles the scrollbar parts for a mouse only', () => {
                expect(blocks.length).toBeGreaterThan(0)
                const outside = blocks.reduce((rest, block) => rest.replace(block, ''), css)
                expect(outside).not.toContain('::-webkit-scrollbar')
                const bar = /(?:^|[\s,}])::-webkit-scrollbar \{([^}]*)\}/.exec(scrollbarCss)?.[1]
                expect(bar).toBeDefined()
                expect(bar).toMatch(/\bwidth: \d+px;/)
                expect(bar).toMatch(/\bheight: \d+px;/)
                expect(scrollbarCss).toMatch(/::-webkit-scrollbar-thumb[\s,{:]/)
                expect(scrollbarCss).toMatch(/::-webkit-scrollbar-track[\s,{:]/)
                expect(scrollbarCss).toMatch(/::-webkit-scrollbar-button[\s,{:]/)
                expect(scrollbarCss).toMatch(/::-webkit-scrollbar-corner[\s,{:]/)
            })

            it('sets the standard scrollbar properties only where the parts are unknown', () => {
                const standard = blocks.flatMap((block) =>
                    atRuleBlocks(block, standardScrollbarSupports),
                )
                expect(standard).toHaveLength(1)
                expect(standard[0]).toMatch(/scrollbar-color: [^;]+;/)
                const outside = standard.reduce((rest, block) => rest.replace(block, ''), css)
                expect(outside).not.toMatch(/scrollbar-(?:color|width)\s*:/)
            })
        })
    }
})

/** Media features a theme may use besides the desktop breakpoint. */
const themeMediaFeatures = [
    '(prefers-reduced-motion: reduce)',
    '(prefers-reduced-motion: no-preference)',
    '(prefers-reduced-transparency: reduce)',
    '(prefers-contrast: more)',
    '(forced-colors: active)',
    '(hover: hover)',
    '(pointer: coarse)',
    '(pointer: fine)',
    // The installed app, where the status bar lies on the header (THEMING.md, "Status bar and header").
    '(display-mode: standalone)',
]

describe('shipped themes', () => {
    for (const theme of themes) {
        describe(theme.id, () => {
            const file = path.join(webAssets, theme.stylesheet)
            const css = readCss(file)

            it('exists as one CSS file in its own folder', () => {
                expect(theme.stylesheet).toBe(`/themes/${theme.id}/theme.css`)
                expect(existsSync(file)).toBe(true)
            })

            it('has no layers, no imports and no external URLs', () => {
                expect(css).not.toMatch(/@layer\b/)
                expect(css).not.toMatch(/@import\b/)
                expect(css).not.toMatch(/url\(\s*['"]?(?:[a-z]+:|\/\/)/i)
            })

            it('refers only to existing files with root-absolute URLs', () => {
                const urls = [...css.matchAll(/url\(\s*['"]?([^'")]+)['"]?\s*\)/g)].map(
                    (match) => match[1] ?? '',
                )
                expect(urls.length).toBeGreaterThan(0)
                for (const url of urls) {
                    expect(url, url).toMatch(
                        new RegExp(`^/themes/${theme.id}/(?:images/|fonts/[^/]+\\.woff2$)`),
                    )
                    expect(existsSync(path.join(webAssets, url)), url).toBe(true)
                }
            })

            it('ships its fonts as WOFF2 in @font-face rules, with their license', () => {
                const fontsDirectory = path.join(webAssets, 'themes', theme.id, 'fonts')
                const fontUrls = [...css.matchAll(/url\(\s*['"]?([^'")]+\.woff2)['"]?\s*\)/g)].map(
                    (match) => match[1] ?? '',
                )
                const fontFaces = [...css.matchAll(/@font-face\s*\{([^}]*)\}/g)].map(
                    (match) => match[1] ?? '',
                )
                if (!existsSync(fontsDirectory)) {
                    expect(fontUrls).toEqual([])
                    expect(fontFaces).toEqual([])
                    return
                }
                const files = readdirSync(fontsDirectory)
                const fontFiles = files.filter((name) => name !== 'OFL.txt')
                expect(files, 'license text of the fonts').toContain('OFL.txt')
                expect(fontFiles.filter((name) => !name.endsWith('.woff2'))).toEqual([])
                // Every shipped font is used by exactly one @font-face rule, and every rule names
                // its family, weight and font-display.
                expect(fontUrls.map((url) => path.posix.basename(url)).sort()).toEqual(
                    fontFiles.sort(),
                )
                for (const fontFace of fontFaces) {
                    expect(fontFace).toMatch(/font-family:\s*["'][^"']+["']/)
                    expect(fontFace).toMatch(/font-weight:\s*\d+/)
                    expect(fontFace).toMatch(/font-display:\s*swap/)
                }
            })

            it('uses only existing variables and the desktop breakpoint', () => {
                const known = new Set(declaredVariables)
                const variables = unique(
                    [...css.matchAll(/(--wmp-[a-z0-9-]+)\s*:/g)].map((match) => match[1] ?? ''),
                )
                expect(variables.filter((name) => !known.has(name))).toEqual([])

                // The desktop breakpoint and preferences of the user (not the color scheme: the
                // variant comes from data-theme-variant), alone or joined with "and".
                const queries = unique(
                    [...css.matchAll(/@media ([^{]*)\{/g)].map((match) => (match[1] ?? '').trim()),
                )
                const allowed = new Set([desktopMediaQuery, ...themeMediaFeatures])
                expect(
                    queries.filter((query) =>
                        query.split(/\s+and\s+/).some((condition) => !allowed.has(condition)),
                    ),
                ).toEqual([])
            })

            it('has a preview picture per variant', () => {
                for (const variant of theme.variants) {
                    const preview = themePreview(theme, variant)
                    expect(existsSync(path.join(webAssets, preview)), preview).toBe(true)
                }
            })

            it('selects its variants with data-theme-variant only', () => {
                expect(css).not.toMatch(/prefers-color-scheme/)
                if (theme.variants.length > 1) {
                    expect(css).toMatch(/\[data-theme-variant=(['"])dark\1\]/)
                }
            })

            it('names the current version of the theme API in its header comment', () => {
                const header = /^\/\*([\s\S]*?)\*\//.exec(read(file))?.[1] ?? ''
                expect(header).toMatch(/theme API version \d+\b/)
                expect(header).toMatch(new RegExp(`theme API version ${themeApiVersion}\\b`))
            })

            it('uses only parts of the theme API', () => {
                const known = new Set<string>(parts)
                const used = unique(
                    [...css.matchAll(/\[data-part=(['"])([a-z0-9-]+)\1\]/g)].map(
                        (match) => match[2] ?? '',
                    ),
                )
                expect(used.length).toBeGreaterThan(0)
                expect(used.filter((name) => !known.has(name))).toEqual([])
            })
        })
    }
})

describe('font of Midnight', () => {
    it('is the shipped Selawik, with system-ui and sans-serif as fallbacks only', () => {
        const css = readCss(path.join(webAssets, 'themes', 'midnight', 'theme.css'))
        const family = /--wmp-font-family:\s*([^;]+);/.exec(css)?.[1]?.replace(/\s+/g, ' ')
        expect(family).toBe('"Selawik", system-ui, sans-serif')
        // Regular, Semibold and Bold, the weights the base styles and the theme use.
        const weights = [...css.matchAll(/@font-face\s*\{([^}]*)\}/g)]
            .filter((match) => /font-family:\s*"Selawik"/.test(match[1] ?? ''))
            .map((match) => /font-weight:\s*(\d+)/.exec(match[1] ?? '')?.[1])
        expect(weights).toEqual(['400', '600', '700'])
        expect(css).not.toMatch(/Segoe UI/)
    })
})

describe('Daylight', () => {
    const css = readCss(path.join(webAssets, 'themes', 'daylight', 'theme.css'))

    it('uses the shipped Selawik in its regular and semibold weights, the same files as Midnight', () => {
        const family = /--wmp-font-family:\s*([^;]+);/.exec(css)?.[1]?.replace(/\s+/g, ' ')
        expect(family).toBe('"Selawik", system-ui, sans-serif')
        expect(fontFaceWeights(css, 'Selawik')).toEqual(['400', '600'])
        expect(/--wmp-font-weight-bold:\s*(\d+);/.exec(css)?.[1]).toBe('600')
        const fonts = (theme: string, file: string) =>
            readFileSync(path.join(webAssets, 'themes', theme, 'fonts', file))
        for (const file of ['OFL.txt', 'selawik-regular.woff2', 'selawik-semibold.woff2']) {
            expect(fonts('daylight', file).equals(fonts('midnight', file)), file).toBe(true)
        }
    })

    it('switches on all three layout options on :root', () => {
        const root = /^:root\s*\{([^}]*)\}/m.exec(css)?.[1] ?? ''
        expect(root).toMatch(/--wmp-layout-breadcrumb:\s*header;/)
        expect(root).toMatch(/--wmp-layout-queue-pane:\s*docked;/)
        expect(root).toMatch(/--wmp-layout-view-options:\s*on;/)
    })
})

/** Weights of the @font-face rules of a family, sorted, one entry per rule. */
function fontFaceWeights(css: string, family: string): string[] {
    return [...css.matchAll(/@font-face\s*\{([^}]*)\}/g)]
        .filter((match) => new RegExp(`font-family:\\s*"${family}"`).test(match[1] ?? ''))
        .map((match) => /font-weight:\s*(\d+)/.exec(match[1] ?? '')?.[1] ?? '')
        .sort()
}

describe('font of Classic 9x', () => {
    const css = readCss(path.join(webAssets, 'themes', 'classic-9x', 'theme.css'))
    // One pixel of W95FA is 80 of its 1000 units: 12.5 px (0.78125rem) is its native size.
    const nativeSize = 0.78125

    it('is the shipped W95FA for the whole app, with system fonts as fallbacks only', () => {
        const family = /--wmp-font-family:\s*([^;]+);/.exec(css)?.[1]?.replace(/\s+/g, ' ')
        expect(family).toBe('"W95FA", system-ui, sans-serif')
        // The font has a single weight; Pixelify Sans is gone.
        expect(fontFaceWeights(css, 'W95FA')).toEqual(['400'])
        expect(css).not.toMatch(/Pixelify/)
        const fonts = readdirSync(path.join(webAssets, 'themes', 'classic-9x', 'fonts')).sort()
        expect(fonts).toEqual(['OFL.txt', 'win95fa-latin-400-normal.woff2'])
    })

    it('draws every text at the native size of the font or a whole multiple of it', () => {
        const sizes = [...css.matchAll(/--wmp-font-size-([a-z]+):\s*([\d.]+)rem;/g)]
        expect(sizes.map((match) => match[1]).sort()).toEqual(['l', 'm', 's', 'xl', 'xs'])
        for (const [, name, value] of sizes) {
            const multiple = Number(value) / nativeSize
            expect(Number.isInteger(multiple) && multiple >= 1, `--wmp-font-size-${name}`).toBe(
                true,
            )
        }
        const diagnostics = /--wmp-video-diagnostics-font-size:\s*([\d.]+)rem;/.exec(css)?.[1]
        expect(Number(diagnostics)).toBe(nativeSize)
        // Every other size of the theme is a size variable or a whole multiple of the native size.
        const fontSizes = [...css.matchAll(/(?<![\w-])font-size:\s*([^;]+);/g)].map(
            (match) => match[1],
        )
        expect(fontSizes.length).toBeGreaterThan(0)
        for (const size of fontSizes) {
            expect(size).toMatch(
                /^(?:var\(--wmp-font-size-[a-z]+\)|calc\(var\(--wmp-font-size-m\) \* \d\))$/,
            )
        }
    })

    it('keeps the baselines on whole pixels at the native size and at twice it', () => {
        const lineHeight = Number(/--wmp-line-height:\s*([\d.]+);/.exec(css)?.[1])
        for (const multiple of [1, 2]) {
            const pixels = nativeSize * 16 * multiple * lineHeight
            expect(Math.abs(pixels - Math.round(pixels))).toBeLessThan(1e-9)
        }
    })

    it('never lets the browser fake a bold or italic cut of the font', () => {
        const root = /^:root\s*\{([\s\S]*?)^\}/m.exec(css)?.[1] ?? ''
        expect(root).toMatch(/font-synthesis:\s*none;/)
        expect(/--wmp-font-weight-bold:\s*(\d+);/.exec(css)?.[1]).toBe('400')
        expect(css).not.toMatch(/font-weight:\s*(?:[5-9]00|bold)/)
        // The story of the recap scales its type with its width and keeps the system font.
        expect(css).toMatch(/--wmp-recap-font-family:\s*system-ui, sans-serif;/)
    })
})

describe('font of Skinned', () => {
    it('is the shipped Silkscreen for the display only, the system font everywhere else', () => {
        const css = readCss(path.join(webAssets, 'themes', 'skinned', 'theme.css'))
        expect(fontFaceWeights(css, 'Silkscreen')).toEqual(['400', '400', '700', '700'])
        const family = /--wmp-font-family:\s*([^;]+);/.exec(css)?.[1]?.replace(/\s+/g, ' ')
        expect(family).toBe('system-ui, sans-serif')
        expect(css).toMatch(/--skinned-lcd-font:\s*"Silkscreen", system-ui, sans-serif;/)
        expect(css).toMatch(
            /\[data-part='now-playing-title'\][^{]*\{[^}]*var\(--skinned-lcd-font\)/,
        )
    })
})

describe.each([
    { theme: 'backstage', family: 'Figtree', file: 'figtree', weights: '300 900' },
    { theme: 'petal', family: 'Inter', file: 'inter', weights: '100 900' },
    { theme: 'encore', family: 'Roboto', file: 'roboto', weights: '100 900' },
])('font of $theme', ({ theme, family, file, weights }) => {
    const css = readCss(path.join(webAssets, 'themes', theme, 'theme.css'))

    it(`is the shipped variable ${family}, with system fonts as fallbacks only`, () => {
        const declared = /--wmp-font-family:\s*([^;]+);/.exec(css)?.[1]?.replace(/\s+/g, ' ')
        expect(declared).toBe(`"${family}", system-ui, sans-serif`)
        const faces = [...css.matchAll(/@font-face\s*\{([^}]*)\}/g)]
            .map((match) => match[1] ?? '')
            .filter((face) => face.includes(`"${family}"`))
        expect(faces).toHaveLength(2)
        for (const face of faces) {
            expect(face).toContain(`font-weight: ${weights};`)
        }
        const fonts = readdirSync(path.join(webAssets, 'themes', theme, 'fonts')).sort()
        expect(fonts).toEqual([
            'OFL.txt',
            `${file}-latin-ext-wght-normal.woff2`,
            `${file}-latin-wght-normal.woff2`,
        ])
    })

    it('covers German umlauts, ß and Latin Extended', () => {
        // Latin-1 (umlauts and ß) in the first face, Latin Extended-A and B in the second.
        expect(css).toMatch(/unicode-range:\s*U\+0000-00FF,/)
        expect(css).toMatch(/unicode-range:\s*U\+0100-02BA,/)
    })
})

describe('parts that only the new themes show', () => {
    const themeCss = (theme: string) => readCss(path.join(webAssets, 'themes', theme, 'theme.css'))

    it('shows the genre and mood chips of the home page in Backstage and Encore', () => {
        for (const theme of ['backstage', 'encore']) {
            const rows = String.raw`:is\(\[data-part='genre-chips'\], \[data-part='mood-chips'\]\)`
            expect(themeCss(theme), theme).toMatch(
                new RegExp(String.raw`\[data-view='home'\] > ${rows} \{\s*display: block;`),
            )
        }
    })

    it('lays the blurred artwork behind Now Playing and the full-screen player in Petal', () => {
        const css = themeCss('petal')
        expect(css).toMatch(/> \[data-part='artwork-backdrop'\] \{\s*display: block;/)
        expect(css).toMatch(
            /\[data-part='artwork-backdrop'\] > \[data-part='cover-image'\] \{\s*filter: blur\(/,
        )
    })
})
