import { expect, test, type APIRequestContext, type Locator, type Page } from '../helpers/test'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from '../helpers/api'
import {
    browserFullscreenElement,
    fullscreenControls,
    leaveFullscreen,
    revealFullscreenControls,
} from '../helpers/fullscreen'
import { homeUrl, profileTile } from '../helpers/navigation'
import { emptyStorageState } from '../helpers/storage'

// Full screen of the video and the visualization on iPhone and iPad, in WebKit with the screen of
// an iPhone and an iPad (projects "webkit-iphone" and "webkit-ipad"), as the app installed on the
// home screen (display mode standalone) with a translucent status bar, so the page reaches below
// the status bar and the home indicator (the safe areas).
//
// Safari on the iPhone has the Fullscreen API only for video elements (the full screen of the
// system, with its controls), so the init script of asIphone takes it away for every other element
// as the iPhone does, and the app shows its own full screen (data-fullscreen="own"). On the iPad
// the app takes the Fullscreen API where the browser offers it (data-fullscreen="api"); the Home
// Screen app of iPadOS and the WebKit of Playwright on Linux offer none, so there the iPad gets
// the own full screen as well. The test of the
// iPad expects what the browser offers; the full screen of the browser itself is tested in
// Chromium (fullscreen.spec.ts). Playwright
// cannot start WebKit as an installed app with the safe areas of a device, so the stylesheets are
// rewritten as in installed-app.spec.ts: env(safe-area-inset-*) becomes the insets of the device and
// (display-mode: standalone) matches. Loose Song has a video (60 seconds); the visualization may
// draw or say that WebKit cannot draw it, its full screen is the same. Service workers are blocked,
// so the page loads the rewritten stylesheets and not the ones the service worker keeps. The tests
// check states and boxes, never pictures of the visualization.

test.use({ serviceWorkers: 'block', storageState: emptyStorageState, locale: 'en-US' })

interface Device {
    readonly viewport: { readonly width: number; readonly height: number }
    readonly sideways: { readonly width: number; readonly height: number }
    readonly insets: {
        readonly top: number
        readonly right: number
        readonly bottom: number
        readonly left: number
    }
    /** The full screen the app takes on the device: its own one, or the one the browser offers. */
    readonly mode: 'own' | 'browser'
}

/** iPhone 13 and iPad Pro 11 with a translucent status bar (the whole screen). */
const devices: Record<string, Device> = {
    'webkit-iphone': {
        viewport: { width: 390, height: 844 },
        sideways: { width: 844, height: 390 },
        insets: { top: 47, right: 0, bottom: 34, left: 0 },
        mode: 'own',
    },
    'webkit-ipad': {
        viewport: { width: 834, height: 1194 },
        sideways: { width: 1194, height: 834 },
        insets: { top: 24, right: 0, bottom: 20, left: 0 },
        mode: 'browser',
    },
}

const envPattern =
    /env\(\s*safe-area-inset-(top|right|bottom|left)\s*(?:,[^()]*(?:\([^()]*\)[^()]*)*)?\)/g

/** The stylesheets and the display mode of the installed app on the device. */
async function asInstalledApp(page: Page, device: Device): Promise<void> {
    await page.setViewportSize(device.viewport)
    await page.route(/\.css(?:\?.*)?$/, async (route) => {
        const response = await route.fetch()
        const css = (await response.text())
            .replace(envPattern, (_, side: keyof Device['insets']) => `${device.insets[side]}px`)
            .replace(/\(\s*display-mode\s*:\s*standalone\s*\)/g, '(min-width: 0px)')
        await route.fulfill({ response, body: css })
    })
    await page.addInitScript(() => {
        const matchMedia = window.matchMedia.bind(window)
        window.matchMedia = (query: string) =>
            /display-mode:\s*standalone/.test(query)
                ? ({
                      matches: true,
                      media: query,
                      onchange: null,
                      addEventListener: () => {},
                      removeEventListener: () => {},
                      addListener: () => {},
                      removeListener: () => {},
                      dispatchEvent: () => false,
                  } as MediaQueryList)
                : matchMedia(query)
    })
}

/** Takes the Fullscreen API for elements away, as Safari on the iPhone has it only for videos. */
async function asIphone(page: Page): Promise<void> {
    await page.addInitScript(() => {
        Object.defineProperty(Document.prototype, 'fullscreenEnabled', {
            get: () => false,
        })
        Object.defineProperty(Element.prototype, 'requestFullscreen', {
            value: undefined,
        })
    })
}

function deviceOf(projectName: string): Device {
    const device = devices[projectName]
    if (!device) {
        throw new Error(`No device for the project ${projectName}.`)
    }
    return device
}

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

let user: TestUser | undefined

test.beforeEach(async ({ page }, testInfo) => {
    const device = deviceOf(testInfo.project.name)
    await asInstalledApp(page, device)
    if (device.mode === 'own') {
        await asIphone(page)
    }
})

test.afterEach(async ({ page, request }) => {
    await page.unrouteAll({ behavior: 'ignoreErrors' })
    if (user) {
        await deleteUser(request, user.id)
        user = undefined
    }
})

/** Selects a profile of its own that shows the view of the player. */
async function selectProfile(
    page: Page,
    request: APIRequestContext,
    view: 'Video' | 'Visualization',
): Promise<void> {
    const profile = await createUser(request, `Full screen ${uniqueSuffix()}`)
    user = profile
    const session = await request.post('/api/v1/sessions', {
        data: { profileId: profile.id },
    })
    expect(session.status()).toBe(201)
    const response = await request.patch('/api/v1/me/settings', {
        headers: { Authorization: `Bearer ${(await session.json()).token}` },
        data: {
            playerViewMode: view,
            visualization: { quality: 'Low', autoChange: false },
        },
    })
    expect(response.status()).toBe(200)
    await page.goto('/profiles')
    await profileTile(page, profile.name).click()
    await expect(page).toHaveURL(homeUrl)
}

async function playLooseSong(page: Page, request: APIRequestContext): Promise<void> {
    const id = await findTrackId(request, 'Loose Song')
    await page.goto(`/library/tracks/${id}`)
    await part(page, 'detail-actions').locator("[data-item='play']").click()
    await expect(part(page, 'now-playing-title').first()).toHaveText('Loose Song')
}

/** The full screen the app takes: its own one, or the one of the browser where it has one. */
async function modeOf(page: Page, device: Device): Promise<'api' | 'own'> {
    if (device.mode === 'own') {
        return 'own'
    }
    const api = await page.evaluate(
        () =>
            document.fullscreenEnabled && typeof Element.prototype.requestFullscreen === 'function',
    )
    return api ? 'api' : 'own'
}

/** Box of an element; fails without one. */
async function boxOf(locator: Locator) {
    const box = await locator.boundingBox()
    expect(box).not.toBeNull()
    return box!
}

/**
 * Expects the container to fill the whole screen, also below the status bar and above the home
 * indicator, in the full screen the device takes, with nothing of the app above it.
 */
async function expectWholeScreen(page: Page, container: Locator, device: Device): Promise<void> {
    const mode = await modeOf(page, device)
    await expect(container).toHaveAttribute('data-fullscreen', mode)
    const viewport = page.viewportSize()!
    await expect
        .poll(async () => {
            const box = await boxOf(container)
            return [box.x, box.y, box.width, box.height].map(Math.round)
        })
        .toEqual([0, 0, viewport.width, viewport.height])

    if (mode === 'api') {
        await expect.poll(() => browserFullscreenElement(page)).not.toBeNull()
    } else {
        // In the top layer of the page, above the transport bar, the tab bar and the header.
        expect(await container.evaluate((element) => element.matches(':popover-open'))).toBe(true)
    }
    const covered = await container.evaluate((element, size) => {
        const points = [
            [size.width / 2, 2],
            [size.width / 2, size.height - 2],
            [2, size.height / 2],
            [size.width - 2, size.height / 2],
        ]
        return points.every(([x, y]) => element.contains(document.elementFromPoint(x!, y!)))
    }, viewport)
    expect(covered).toBe(true)

    // The controls lie clear of the status bar.
    await revealFullscreenControls(page, container, true)
    const controls = await boxOf(fullscreenControls(container))
    expect(controls.y).toBeGreaterThanOrEqual(device.insets.top)
}

/** Turns the device sideways and back: the full screen follows, its orientation is never locked. */
async function turnAround(page: Page, container: Locator, device: Device): Promise<void> {
    await page.setViewportSize(device.sideways)
    await expect
        .poll(async () => {
            const box = await boxOf(container)
            return [box.width, box.height].map(Math.round)
        })
        .toEqual([device.sideways.width, device.sideways.height])
    await page.setViewportSize(device.viewport)
    await expect
        .poll(async () => {
            const box = await boxOf(container)
            return [box.width, box.height].map(Math.round)
        })
        .toEqual([device.viewport.width, device.viewport.height])
}

test('shows the video of Now Playing in full screen, also below the safe areas', async ({
    page,
    request,
}, testInfo) => {
    const device = deviceOf(testInfo.project.name)
    await selectProfile(page, request, 'Video')
    await playLooseSong(page, request)
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    await expect(
        page.locator("[data-part='app'] [data-part='stage-view'][data-kind='video']"),
    ).toHaveAttribute('data-state', 'active')
    const stage = part(page, 'video-stage')

    await stage.locator("[data-part='btn-fullscreen']").click()
    await expectWholeScreen(page, stage, device)
    // The own full screen on the iPhone keeps the full screen of the system at hand.
    await expect(
        fullscreenControls(stage).locator("[data-part='btn-system-fullscreen']"),
    ).toHaveCount((await modeOf(page, device)) === 'own' ? 1 : 0)
    // The controls hide by themselves and a tap shows them again.
    await expect(fullscreenControls(stage)).toHaveAttribute('data-state', 'hidden')
    await turnAround(page, stage, device)
    await leaveFullscreen(page, stage, true)
    await expect(stage).not.toHaveAttribute('data-state', 'fullscreen')
    await expect(stage.locator("[data-part='btn-fullscreen']")).toBeVisible()

    // The entry of the song menu of Now Playing.
    await part(page, 'stage-views').click({ button: 'right' })
    await page
        .locator("[data-part='context-menu'] [data-part='menu-item'][data-item='fullscreen']")
        .click()
    await expect(stage).toHaveAttribute('data-fullscreen', await modeOf(page, device))
    await leaveFullscreen(page, stage, true)
})

test('shows the visualization of the full-screen player in full screen and returns to it', async ({
    page,
    request,
}, testInfo) => {
    const device = deviceOf(testInfo.project.name)
    await selectProfile(page, request, 'Visualization')
    await playLooseSong(page, request)
    const transport = page.locator("[data-part='app'] > [data-part='transport']")
    await part(page, 'now-playing-mini').click()
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(part(page, 'player-media')).toHaveAttribute('data-state', 'visualization')

    await part(page, 'btn-player-fullscreen').click()
    const visualization = transport.locator(":scope > [data-part='visualization']")
    await expectWholeScreen(page, visualization, device)
    await turnAround(page, visualization, device)
    await leaveFullscreen(page, visualization, true)

    await expect(visualization).toHaveCount(0)
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    await expect(part(page, 'player-media')).toHaveAttribute('data-state', 'visualization')

    // The entry of the song menu of the full-screen player, and its video in full screen.
    await transport.locator("[data-part='now-playing-actions'] [data-part='btn-item-menu']").click()
    await page
        .locator("[data-part='context-menu'] [data-part='menu-item'][data-item='fullscreen']")
        .click()
    await expect(visualization).toHaveAttribute('data-fullscreen', await modeOf(page, device))
    await leaveFullscreen(page, visualization, true)
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
})
