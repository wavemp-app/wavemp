import { readFileSync } from 'node:fs'
import { fileURLToPath } from 'node:url'

// The version of the theme API comes from its one definition in the web app, so a raised version
// does not leave a stale copy in the tests.

const partsFile = fileURLToPath(
    new URL('../../../../source/WaveMP.Web/src/themes/parts.ts', import.meta.url),
)

/** The version of the theme API the web app sets as data-theme-api on <html>, e.g. "18". */
export function themeApiVersion(): string {
    const source = readFileSync(partsFile, 'utf8')
    const match = /export const themeApiVersion = (\d+)/.exec(source)
    if (!match) {
        throw new Error(`No themeApiVersion found in ${partsFile}`)
    }
    return match[1]!
}
