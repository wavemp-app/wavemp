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
 * the app and the devices (appProjects).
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
 * The part of the tests to run (E2E_GROUP). The CI runs the two parts in parallel jobs, each
 * against an instance of its own, because one after another they take longer than a job may run:
 * "app" runs every project except the theme regression, "themes" runs the theme regression once
 * the project "setup" has scanned the media. Unset, all projects run, the theme regression last.
 */
const group = process.env.E2E_GROUP || undefined
if (group !== undefined && group !== 'app' && group !== 'themes') {
    throw new Error(`E2E_GROUP must be "app" or "themes", not "${group}".`)
}

/** Whether a project belongs to the part of the tests that runs (E2E_GROUP). */
function inGroup(project: { name: string }): boolean {
    switch (group) {
        case 'app':
            return project.name !== 'themes'
        case 'themes':
            return project.name === 'setup' || project.name === 'themes'
        default:
            return true
    }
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
    // still starting (see tests/helpers/instance.ts).
    globalSetup: './tests/helpers/instance.ts',
    fullyParallel: true,
    forbidOnly: !!process.env.CI,
    retries: process.env.CI ? 2 : 0,
    reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
    // Time limits measured on a busy machine (tests/helpers/limits.ts).
    timeout: testTimeout,
    expect: { timeout: assertionTimeout },
    use: {
        baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:8080',
        trace: 'on-first-retry',
    },
    projects: [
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
            // On an instance of its own, only the scan of the media has to come first.
            dependencies: group === 'themes' ? ['setup'] : ['organize'],
        },
    ].filter(inGroup),
})
