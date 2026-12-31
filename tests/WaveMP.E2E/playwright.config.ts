import { defineConfig, devices } from '@playwright/test'
import { assertionTimeout, testTimeout, themeAssertionTimeout } from './tests/helpers/limits'
import { adminStorageState } from './tests/helpers/storage'

/** Specs that run on the iPhone and iPad projects only (tests/devices). */
const deviceSpecs = /[\\/]devices[\\/].*\.spec\.ts$/

/**
 * Specs that run in WebKit with the screen of an iPhone and an iPad only (tests/webkit): playback
 * in the background, which only WebKit on these devices treats differently, and the app installed
 * on the home screen.
 */
const webkitSpecs = /[\\/]webkit[\\/].*\.spec\.ts$/

/**
 * The screenshot and contrast regression of the shipped themes (tests/themes). It runs after all
 * other projects, so no other spec changes the library while it takes its screenshots, and keeps
 * its baselines without the name of the platform: they are taken in the Playwright image of the
 * CI only (npm run test:themes:update).
 */
const themeSpecs = /[\\/]themes[\\/].*\.spec\.ts$/

/**
 * The visualization spec draws WebGL 2 in software (SwiftShader), and two drawings at once take too
 * much of the CPU. So it runs in a project of its own with one worker, which draws on the desktop
 * and on a phone one after another (see the spec), instead of in "chromium" and "mobile" at once.
 * It also takes the CPU from the tests beside it, and they from it: on a busy machine the clicks of
 * both sides then wait until their tests run out of time. So it runs alone, after the projects of
 * the app and the devices (appProjects) that run in the same part of the tests (inGroup).
 */
const visualizationSpec = /[\\/]visualization\.spec\.ts$/

/**
 * The organize spec moves files of the shared test media into an own album and back. It runs in a
 * project of its own with one worker after all projects that read the media and before the theme
 * regression, so no other test sees the files while they are moved.
 */
const organizeSpecs = /[\\/]organize[\\/].*\.spec\.ts$/

/** The projects that test the app side by side, before the visualization runs alone. */
const appProjects = [
    'chromium',
    'mobile',
    'iphone',
    'ipad',
    'ipad-landscape',
    'webkit-iphone',
    'webkit-ipad',
]

/**
 * The parts of the tests (E2E_GROUP) and their projects. The CI runs the five parts in parallel
 * jobs, each against an instance of its own, because one after another they take longer than a
 * job may run: "desktop" runs the desktop, the visualization and the organize spec, "mobile" the
 * phone, the iPhone and the iPad in Chromium, "webkit-iphone" and "webkit-ipad" the iPhone and the
 * iPad in WebKit, which take longest, and "themes" the theme regression. Each part also runs the
 * project "setup", which scans the media. Unset, all projects run, the theme regression last.
 */
const groups = {
    desktop: ['setup', 'chromium', 'visualization', 'organize'],
    mobile: ['setup', 'mobile', 'iphone', 'ipad', 'ipad-landscape'],
    'webkit-iphone': ['setup', 'webkit-iphone'],
    'webkit-ipad': ['setup', 'webkit-ipad'],
    themes: ['setup', 'themes'],
} as const satisfies Record<string, readonly string[]>

type Group = keyof typeof groups

function isGroup(name: string): name is Group {
    return Object.hasOwn(groups, name)
}

const groupName = process.env.E2E_GROUP || undefined
if (groupName !== undefined && !isGroup(groupName)) {
    throw new Error(
        `E2E_GROUP must be one of ${Object.keys(groups).join(', ')}, not "${groupName}".`,
    )
}
const group: Group | undefined = groupName

/**
 * The projects chosen with `--project` on the command line (`--project a b`, `--project=a`); none
 * runs all of them.
 */
function chosenProjects(args: readonly string[]): string[] {
    const names: string[] = []
    for (let index = 0; index < args.length; index++) {
        const arg = args[index]!
        if (arg.startsWith('--project=')) {
            names.push(arg.slice('--project='.length))
        } else if (arg === '--project') {
            while (index + 1 < args.length && !args[index + 1]!.startsWith('-')) {
                names.push(args[++index]!)
            }
        }
    }

    return names
}

/**
 * Whether the run ignores the dependencies of several projects (`--no-deps`), for example to run
 * the visualization, organize and the theme regression again after a failed project of the app
 * skipped them. Only the dependencies keep these projects apart from each other and from the
 * projects of the app: without them, Playwright runs every chosen project at the same time, so the
 * visualization draws next to the theme regression and organize moves the files of the songs the
 * visualization plays. Such a run therefore uses one worker, which runs the projects one after
 * another in the order of this file; `--workers` still chooses more. A single project keeps its
 * workers.
 */
const severalWithoutDependencies =
    process.argv.includes('--no-deps') && new Set(chosenProjects(process.argv)).size !== 1

/** The projects that run tests/webkit in WebKit. */
const webkitProjects: readonly string[] = ['webkit-iphone', 'webkit-ipad']

/**
 * Whether the run leaves out the WebKit projects: on Windows, unless `--project` names one of
 * them. They run in the WebKit of Linux, in the Playwright image of the CI (npm run test:webkit),
 * as the CI runs them. Playwright's WebKit of Windows draws without accelerated compositing; in a
 * full run under load it once drew no frame for minutes while the scripts of the page went on (a
 * click waited for the close button of the full-screen player to be stable until the test ran out
 * of time, #351). Named with `--project`, they still run in it.
 */
const leavesOutWebKit =
    process.platform === 'win32' &&
    !chosenProjects(process.argv).some((name) => webkitProjects.includes(name))

interface Project {
    readonly name: string
    readonly dependencies?: readonly string[]
}

/** The projects without those the run leaves out (leavesOutWebKit), also as dependencies. */
function withoutLeftOut<T extends Project>(projects: readonly T[]): T[] {
    if (!leavesOutWebKit) {
        return [...projects]
    }

    return projects
        .filter((project) => !webkitProjects.includes(project.name))
        .map((project) => ({
            ...project,
            dependencies: (project.dependencies ?? []).filter(
                (name) => !webkitProjects.includes(name),
            ),
        }))
}

/**
 * The projects of the part of the tests that runs (E2E_GROUP), without those the run leaves out
 * (withoutLeftOut). A dependency outside the part is replaced by the dependencies it has itself:
 * in "desktop" the visualization waits for "chromium" only, in "themes" the theme regression waits
 * for "setup" only.
 */
function inGroup<T extends Project>(all: readonly T[]): T[] {
    const projects = withoutLeftOut(all)
    if (group === undefined) {
        return projects
    }

    const names: readonly string[] = groups[group]
    const byName = new Map(projects.map((project) => [project.name, project]))
    const resolve = (name: string): string[] =>
        names.includes(name) ? [name] : (byName.get(name)?.dependencies ?? []).flatMap(resolve)
    return projects
        .filter((project) => names.includes(project.name))
        .map((project) => ({
            ...project,
            dependencies: [...new Set((project.dependencies ?? []).flatMap(resolve))],
        }))
}

/**
 * A phone or tablet of the test matrix: its viewport, touch and mobile emulation, in Chromium,
 * with the session of the built-in admin. Only tests/webkit needs the engine of these devices.
 */
function device(name: string, descriptor: string) {
    return {
        name,
        testMatch: deviceSpecs,
        use: {
            ...devices[descriptor],
            browserName: 'chromium' as const,
            storageState: adminStorageState,
        },
        dependencies: ['setup'],
    }
}

/**
 * An iPhone or iPad in WebKit, the engine of every browser on these devices, with the session of
 * the built-in admin.
 */
function webkitDevice(name: string, descriptor: string) {
    return {
        name,
        testMatch: webkitSpecs,
        use: {
            ...devices[descriptor],
            browserName: 'webkit' as const,
            storageState: adminStorageState,
        },
        dependencies: ['setup'],
    }
}

/**
 * Runs against a running WaveMP instance, e.g. started with
 * `docker compose -f docker-compose.dev.yml up --build`.
 * The project "setup" selects the built-in admin profile once; the other projects start with its
 * session (see tests/helpers/storage.ts). "chromium" (desktop) and "mobile" (phone) run all specs
 * except tests/devices and the visualization spec; "visualization" runs the visualization spec on
 * the desktop and on a phone in one worker, alone after the projects of the app; "iphone", "ipad"
 * and "ipad-landscape" run tests/devices in Chromium; "webkit-iphone" and "webkit-ipad" run
 * tests/webkit in WebKit; "organize" moves files of the media after all of them (tests/organize),
 * and "themes" checks the shipped themes after that (tests/themes). E2E_GROUP runs a part of them
 * (see inGroup).
 */
export default defineConfig({
    testDir: './tests',
    // Before any project: waits until the instance answers, so the setup never meets one that is
    // still starting, and removes what a killed run left on it (see tests/helpers/instance.ts).
    globalSetup: './tests/helpers/instance.ts',
    fullyParallel: true,
    forbidOnly: !!process.env.CI,
    // A test that passes only on a retry counts as failed. The CI still retries a failed test
    // twice, but only to tell a flaky test (failed, then passed) from one that fails every time
    // and to record the trace of the first retry; failOnFlakyTests then fails the run for a flaky
    // one as well. Local runs never retry.
    retries: process.env.CI ? 2 : 0,
    failOnFlakyTests: !!process.env.CI,
    // One after another without the dependencies that keep the projects apart (see above).
    workers: severalWithoutDependencies ? 1 : undefined,
    // In the CI also a JSON report, from which the job lists the flaky and failed tests in its
    // summary (.github/scripts/e2e-summary.mjs).
    reporter: process.env.CI
        ? [
              ['list'],
              ['html', { open: 'never' }],
              ['json', { outputFile: 'test-results/results.json' }],
          ]
        : 'list',
    // Time limits measured on a busy machine (tests/helpers/limits.ts).
    timeout: testTimeout,
    expect: { timeout: assertionTimeout },
    use: {
        baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8080',
        trace: 'on-first-retry',
    },
    projects: inGroup([
        {
            name: 'setup',
            testMatch: /.*\.setup\.ts/,
            use: { ...devices['Desktop Chrome'] },
        },
        {
            name: 'chromium',
            testIgnore: [deviceSpecs, webkitSpecs, visualizationSpec, themeSpecs, organizeSpecs],
            use: {
                ...devices['Desktop Chrome'],
                storageState: adminStorageState,
            },
            dependencies: ['setup'],
        },
        {
            name: 'mobile',
            testIgnore: [deviceSpecs, webkitSpecs, visualizationSpec, themeSpecs, organizeSpecs],
            use: { ...devices['Pixel 7'], storageState: adminStorageState },
            dependencies: ['setup'],
        },
        {
            name: 'visualization',
            testMatch: visualizationSpec,
            fullyParallel: false,
            workers: 1,
            use: {
                ...devices['Desktop Chrome'],
                storageState: adminStorageState,
            },
            dependencies: appProjects,
        },
        device('iphone', 'iPhone 13'),
        device('ipad', 'iPad Pro 11'),
        device('ipad-landscape', 'iPad Pro 11 landscape'),
        webkitDevice('webkit-iphone', 'iPhone 13'),
        webkitDevice('webkit-ipad', 'iPad Pro 11'),
        {
            name: 'organize',
            testMatch: organizeSpecs,
            fullyParallel: false,
            workers: 1,
            use: {
                ...devices['Desktop Chrome'],
                storageState: adminStorageState,
            },
            // The visualization runs after all other projects that read the media.
            dependencies: ['visualization'],
        },
        {
            name: 'themes',
            testMatch: themeSpecs,
            snapshotPathTemplate: '{testDir}/themes/baselines/{arg}{ext}',
            // Its tests lay out the long list of 6000 songs, which keeps the test beside them from
            // its next state for longer (tests/helpers/limits.ts).
            expect: { timeout: themeAssertionTimeout },
            use: { ...devices['Desktop Chrome'] },
            // On an instance of its own (E2E_GROUP=themes), only the scan of the media comes first.
            dependencies: ['organize'],
        },
    ]),
})
