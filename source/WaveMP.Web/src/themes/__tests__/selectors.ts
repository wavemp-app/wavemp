// Reads the selectors of a stylesheet and finds the ones with a :has() before their last compound
// (THEMING.md, "Rules"): A:has(B) C restyles every element of the page on every change of the DOM
// in Chromium, while C:has(...) restyles only the elements it styles.

/** Splits a text at the separator outside of parentheses, brackets and quotes. */
function splitTopLevel(text: string, separator: (char: string) => boolean): string[] {
    const parts: string[] = []
    let depth = 0
    let quote = ''
    let current = ''
    for (const char of text) {
        if (quote) {
            quote = char === quote ? '' : quote
        } else if (char === "'" || char === '"') {
            quote = char
        } else if (char === '(' || char === '[') {
            depth++
        } else if (char === ')' || char === ']') {
            depth--
        } else if (depth === 0 && separator(char)) {
            parts.push(current)
            current = ''
            continue
        }

        current += char
    }
    parts.push(current)
    return parts.map((part) => part.trim()).filter((part) => part !== '')
}

/** The selectors of the style rules of a stylesheet without comments, one per complex selector. */
export function selectorsOf(css: string): string[] {
    return [...css.matchAll(/([^{};]*)\{/g)]
        .map((match) => (match[1] ?? '').replace(/\s+/g, ' ').trim())
        .filter((prelude) => prelude !== '' && !prelude.startsWith('@'))
        .flatMap((prelude) => splitTopLevel(prelude, (char) => char === ','))
}

/** The compounds of a complex selector, without the combinators between them. */
function compoundsOf(selector: string): string[] {
    return splitTopLevel(selector, (char) => /[\s>+~]/.test(char))
}

/** The arguments of :is(), :where() and :not() in a compound, one per selector. */
function nestedSelectors(compound: string): string[] {
    const nested: string[] = []
    for (const match of compound.matchAll(/:(?:is|where|not)\(/g)) {
        let depth = 1
        let index = (match.index ?? 0) + match[0].length
        const start = index
        while (index < compound.length && depth > 0) {
            depth += compound[index] === '(' ? 1 : compound[index] === ')' ? -1 : 0
            index++
        }
        nested.push(...splitTopLevel(compound.slice(start, index - 1), (char) => char === ','))
    }
    return nested
}

/** Whether a :has() of the selector lies in a compound that another compound follows. */
export function hasNonSubjectHas(selector: string): boolean {
    const compounds = compoundsOf(selector)
    return compounds.some(
        (compound, index) =>
            (index < compounds.length - 1 && compound.includes(':has(')) ||
            nestedSelectors(compound).some(hasNonSubjectHas),
    )
}

/** The selectors of a stylesheet with a :has() before their last compound. */
export function nonSubjectHasSelectors(css: string): string[] {
    return selectorsOf(css).filter(hasNonSubjectHas)
}
