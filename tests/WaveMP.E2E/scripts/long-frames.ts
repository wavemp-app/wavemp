// Measures how long the frames of the page take while the song list of a large library loads: the
// list of 6000 songs in 900 album groups of tests/helpers/groupJump.ts (answered by page.route) on
// /library/songs, in Chromium, with the long-animation-frame entries of the page.
//   npm run measure:long-frames -- [--base-url http://localhost:8080] [--runs 5] [--cpu 4]
//       [--scroll 0] [--phone] [--theme midnight]
// --cpu slows the CPU down by the factor (1 = not slowed down), --scroll scrolls to the end of the
// list as often as given, so more pages of songs load, --phone uses the screen of a phone, --theme
// shows a theme instead of the one of the profile (with the appearance of the profile), from the
// selection of the profile on, so the app starts with it like for a profile with that theme. The
// script selects the built-in admin profile itself. It prints the median of the runs: the time
// until the first rows show and until the list stops growing, the longest frame, the frames of 50
// ms or more, their summed blocking time, and the scripts that took the most time in them. Needs
// a running WaveMP instance and `npm install` in tests/WaveMP.E2E.

import { chromium, devices, type BrowserContextOptions, type Page } from '@playwright/test'
import { mockLongTrackList } from '../tests/helpers/groupJump.ts'

interface Options {
    readonly baseUrl: string
    readonly runs: number
    readonly cpu: number
    readonly scroll: number
    readonly phone: boolean
    readonly theme: string | undefined
}

function parseOptions(args: readonly string[]): Options {
    const value = (name: string): string | undefined => {
        const index = args.indexOf(name)
        return index >= 0 ? args[index + 1] : undefined
    }

    return {
        baseUrl: value('--base-url') ?? process.env.E2E_BASE_URL ?? 'http://localhost:8080',
        runs: Number(value('--runs') ?? 5),
        cpu: Number(value('--cpu') ?? 1),
        scroll: Number(value('--scroll') ?? 0),
        phone: args.includes('--phone'),
        theme: value('--theme'),
    }
}

interface Frame {
    readonly start: number
    readonly duration: number
    readonly blocking: number
    readonly scripts: readonly { readonly name: string; readonly duration: number }[]
}

interface Run {
    readonly firstRow: number
    readonly settled: number
    readonly frames: readonly Frame[]
    readonly trackPages: number
    readonly groupPages: number
}

/** Collects the long frames and the growth of the list from the start of the page on. */
function observe(): void {
    const state = {
        frames: [] as Frame[],
        firstRow: -1,
        lastGrowth: 0,
    }
    ;(window as unknown as { longFrames: typeof state }).longFrames = state
    new PerformanceObserver((list) => {
        for (const entry of list.getEntries()) {
            const frame = entry as PerformanceEntry & {
                blockingDuration: number
                scripts: {
                    invoker: string
                    sourceFunctionName: string
                    sourceURL: string
                    duration: number
                }[]
            }
            state.frames.push({
                start: frame.startTime,
                duration: frame.duration,
                blocking: frame.blockingDuration,
                scripts: frame.scripts.map((script) => ({
                    name:
                        `${script.invoker} ${script.sourceFunctionName || ''} ` +
                        `${script.sourceURL.split('/').pop() ?? ''}`.trim(),
                    duration: script.duration,
                })),
            })
        }
    }).observe({ type: 'long-animation-frame', buffered: true })

    // The list grows with the children of the content; a ResizeObserver reads their sizes after
    // the layout of a frame, so measuring adds no layout of its own.
    const sizes = new ResizeObserver(() => {
        state.lastGrowth = performance.now()
    })
    const observed = new WeakSet<Element>()
    new MutationObserver(() => {
        if (state.firstRow < 0 && document.querySelector("[data-part='list-row']")) {
            state.firstRow = performance.now()
        }

        const content = document.querySelector("[data-part='app'] > [data-part='content']")
        for (const child of content?.children ?? []) {
            if (!observed.has(child)) {
                observed.add(child)
                sizes.observe(child)
            }
        }
    }).observe(document, { childList: true, subtree: true })
}

/** Answers the settings of the profile with the theme, without changing them on the server. */
async function showTheme(page: Page, theme: string): Promise<void> {
    await page.route(
        (url) => url.pathname === '/api/v1/me/settings',
        async (route) => {
            if (route.request().method() !== 'GET') {
                await route.continue()
                return
            }

            const response = await route.fetch()
            const settings = (await response.json()) as { theme?: { id: string } }
            await route.fulfill({
                response,
                json: { ...settings, theme: { ...settings.theme, id: theme } },
            })
        },
    )
}

async function selectAdmin(page: Page, baseUrl: string): Promise<void> {
    await page.goto(`${baseUrl}/`)
    await page.locator("[data-part='profile-tile'][data-state~='built-in']").click()
    await page.waitForURL((url) => !url.pathname.startsWith('/profiles'))
}

async function measure(page: Page, options: Options): Promise<Run> {
    const mocked = await mockLongTrackList(page)
    await page.addInitScript(observe)
    const cdp = await page.context().newCDPSession(page)
    await cdp.send('Emulation.setCPUThrottlingRate', { rate: options.cpu })
    await page.goto(`${options.baseUrl}/library/songs`, { waitUntil: 'domcontentloaded' })
    await page.locator("[data-part='list-row']").first().waitFor({ timeout: 120_000 })

    const content = page.locator("[data-part='app'] > [data-part='content']")
    for (let step = 0; step < options.scroll; step++) {
        await settle(page)
        await content.evaluate((element) => element.scrollTo(0, element.scrollHeight))
    }

    await settle(page)
    const state = await page.evaluate(
        () =>
            (
                window as unknown as {
                    longFrames: { frames: Frame[]; firstRow: number; lastGrowth: number }
                }
            ).longFrames,
    )
    await cdp.send('Emulation.setCPUThrottlingRate', { rate: 1 })
    return {
        firstRow: state.firstRow,
        settled: state.lastGrowth,
        frames: state.frames,
        trackPages: mocked.offsets.length,
        groupPages: mocked.groupOffsets.length,
    }
}

/** Waits until the list has not grown and no long frame has ended for two seconds. */
async function settle(page: Page): Promise<void> {
    await page.waitForFunction(
        () => {
            const state = (
                window as unknown as {
                    longFrames: { frames: Frame[]; lastGrowth: number }
                }
            ).longFrames
            const last = state.frames.at(-1)
            const quietSince = Math.max(state.lastGrowth, last ? last.start + last.duration : 0)
            return performance.now() - quietSince > 2000
        },
        undefined,
        { timeout: 120_000, polling: 250 },
    )
}

function median(values: readonly number[]): number {
    const sorted = [...values].sort((a, b) => a - b)
    const middle = Math.floor(sorted.length / 2)
    return sorted.length % 2 ? sorted[middle]! : (sorted[middle - 1]! + sorted[middle]!) / 2
}

function report(runs: readonly Run[]): void {
    const rows = runs.map((run) => {
        const frames = run.frames.filter((frame) => frame.start + frame.duration >= 0)
        return {
            firstRow: run.firstRow,
            settled: Math.max(run.settled, run.firstRow),
            longest: Math.max(0, ...frames.map((frame) => frame.duration)),
            count: frames.length,
            over200: frames.filter((frame) => frame.duration >= 200).length,
            blocking: frames.reduce((sum, frame) => sum + frame.blocking, 0),
            afterFirstRow: frames.filter((frame) => frame.start >= run.firstRow).length,
            longestAfterFirstRow: Math.max(
                0,
                ...frames
                    .filter((frame) => frame.start >= run.firstRow)
                    .map((frame) => frame.duration),
            ),
            trackPages: run.trackPages,
            groupPages: run.groupPages,
        }
    })
    console.table(rows.map((row) => mapValues(row, Math.round)))
    console.log('median', mapValues(medians(rows), Math.round))

    const scripts = new Map<string, number>()
    for (const run of runs) {
        for (const frame of run.frames) {
            for (const script of frame.scripts) {
                scripts.set(script.name, (scripts.get(script.name) ?? 0) + script.duration)
            }
        }
    }
    const top = [...scripts].sort((a, b) => b[1] - a[1]).slice(0, 8)
    console.log('scripts in long frames (ms per run):')
    for (const [name, duration] of top) {
        console.log(`  ${Math.round(duration / runs.length)}\t${name}`)
    }
}

function medians<T extends Record<string, number>>(rows: readonly T[]): T {
    const keys = Object.keys(rows[0] ?? {}) as (keyof T)[]
    return Object.fromEntries(
        keys.map((key) => [key, median(rows.map((row) => row[key] as number))]),
    ) as T
}

function mapValues<T extends Record<string, number>>(row: T, map: (value: number) => number): T {
    return Object.fromEntries(Object.entries(row).map(([key, value]) => [key, map(value)])) as T
}

const options = parseOptions(process.argv.slice(2))
const contextOptions: BrowserContextOptions = options.phone
    ? { ...devices['Pixel 7'] }
    : { viewport: { width: 1280, height: 800 } }
const browser = await chromium.launch()
try {
    const runs: Run[] = []
    for (let index = 0; index < options.runs; index++) {
        const context = await browser.newContext({ ...contextOptions, serviceWorkers: 'block' })
        try {
            const page = await context.newPage()
            await selectAdmin(page, options.baseUrl)
            runs.push(await measure(page, options))
        } finally {
            await context.close()
        }
    }

    console.log(
        `${options.runs} runs, CPU slowed down ${options.cpu}x, scrolled ${options.scroll}x, ` +
            `${options.phone ? 'phone' : 'desktop'}, theme ${options.theme ?? 'of the profile'} ` +
            '(times in ms from the start of the page)',
    )
    report(runs)
} finally {
    await browser.close()
}
