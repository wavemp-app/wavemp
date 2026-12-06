import type { APIRequestContext, Page } from '@playwright/test'
import { send, sessionHeaders } from '../../screenshots/helpers'
import { uniqueSuffix } from './api'

/**
 * Starts the page with an empty player: the saved playback state of the profile (the queue the
 * player shows again after a reload) is answered as missing. The tests of the built-in admin share
 * one profile and play at the same time, so a test that needs an empty player at the start must
 * not take over what another test saved. Saves of the page still reach the server.
 */
export async function withoutSavedPlayback(page: Page): Promise<void> {
    await page.route('**/api/v1/me/playback-state', (route) =>
        route.request().method() === 'GET'
            ? route.fulfill({
                  status: 404,
                  contentType: 'application/problem+json',
                  body: JSON.stringify({
                      status: 404,
                      code: 'playback.state_not_found',
                  }),
              })
            : route.fallback(),
    )
}

/** The path of the audio file of a song the player plays as it is (a signed stream URL). */
export const audioStream = /^\/api\/v1\/tracks\/[^/]+\/stream$/

/**
 * Lets the requests of the page to a path wait until the test lets them go (the returned function).
 * Held on the audio stream, a song the test starts cannot play, and so not end, before the test
 * has done what must come first, for example pausing it: the songs of the test media last two
 * seconds, and a pause right after the start still came too late on a busy machine.
 */
export async function hold(page: Page, path: RegExp): Promise<() => void> {
    let release: () => void = () => undefined
    const released = new Promise<void>((resolve) => (release = resolve))
    await page.route(
        (url) => path.test(url.pathname),
        async (route) => {
            await released
            await route.fallback()
        },
    )
    return release
}

/** Key of the id of the device in the local storage of the web app (src/player/device.ts). */
export const deviceIdKey = 'wavemp.device-id'

/** A queue a test saves for its own profile, which the player shows paused once it is selected. */
export interface PausedQueue {
    /** The songs of the queue, in their order. */
    readonly trackIds: readonly string[]
    /** The entry the player waits on; the first one if not given. */
    readonly currentIndex?: number
    /** Where the player waits in that entry, in milliseconds; at its start if not given. */
    readonly positionMilliseconds?: number
    /**
     * Whether autoplay of the profile stays as it is (on for a new profile). Otherwise it is
     * turned off, so nothing follows the queue while the test checks it.
     */
    readonly keepAutoplay?: boolean
    /** The name of the device the queue was saved on, as the player shows it. */
    readonly deviceName?: string
}

/**
 * Saves the queue as the playback state of the profile, waiting paused on the device of the page:
 * once the profile is selected, the player takes it over without a notice and without playing it.
 * The songs of the synthetic test media last two seconds, so a test that played them from a click
 * would race their end (and autoplay after them) on a busy machine; a paused queue keeps the state
 * the test checks until the test itself presses play. Call it before the page selects the profile.
 */
export async function savePausedQueue(
    page: Page,
    request: APIRequestContext,
    profileId: string,
    queue: PausedQueue,
): Promise<void> {
    const headers = await sessionHeaders(request, profileId)
    await send(request, headers, 'patch', '/api/v1/me/settings', {
        language: 'en',
        ...(queue.keepAutoplay ? {} : { autoplay: { enabled: false } }),
    })
    const device = { id: `e2e-${uniqueSuffix()}`, name: queue.deviceName ?? 'Chrome · Windows' }
    await send(request, headers, 'put', '/api/v1/me/playback-state', {
        items: queue.trackIds.map((trackId) => ({ trackId })),
        currentIndex: queue.currentIndex ?? 0,
        positionMilliseconds: queue.positionMilliseconds ?? 0,
        shuffle: false,
        originalOrder: [],
        repeat: 'Off',
        device,
    })

    // The saved queue belongs to this device, so the player takes it over without a notice.
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value), [
        deviceIdKey,
        device.id,
    ] as const)
}
