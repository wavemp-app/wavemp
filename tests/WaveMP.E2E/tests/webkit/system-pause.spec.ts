import { writeFile } from 'node:fs/promises'
import { expect, test, type APIRequestContext, type Page } from '../helpers/test'
import { send, sessionHeaders } from '../../screenshots/helpers'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from '../helpers/api'
import {
    attachRecording,
    controlLockScreen,
    part,
    startRecording,
    traceMediaElements,
    transport,
} from '../helpers/background'
import {
    audioReport,
    emulateAppleDevice,
    emulateStandalone,
    endInterruption,
    graphCount,
    heard,
    interruptAudio,
    observeSystemAudio,
    pauseTheGraph,
    playTheGraph,
    stallTheGraph,
    takeHeadphonesOut,
} from '../helpers/systemAudio'
import { homeUrl, profileTile } from '../helpers/navigation'
import { emptyStorageState } from '../helpers/storage'

// Pauses and interruptions of the system on iPhone and iPad (#376), in WebKit with the screen of an
// iPhone and an iPad (projects "webkit-iphone" and "webkit-ipad"), as the app installed on the home
// screen (display mode standalone). Taking the headphones out must always pause the player, also
// during a crossfade and for a transcoded song (HLS); after play the song must be heard again, and
// the player must never show that it plays while nothing is heard.
//
// The WebKit of Playwright knows no headphones, calls or lock screen; helpers/systemAudio.ts models
// what WebKit of iPhone and iPad does then (taken from its sources) and measures what a listener
// hears: an element that plays on its own, or an audio graph that really runs, whose clock goes on
// and whose analyser carries a signal. Before the fix, a graph WebKit suspended made the player
// start the song again on its plain elements (it went on playing on the speaker), and an element
// the system started again through an interrupted graph played unheard while the player showed it
// playing.
//
// Each test saves a queue that waits paused at Loose Song (60 seconds) on the device of the page,
// followed by First Song and Second Song (two seconds each, see scripts/generate-media.sh). The
// profile shows the cover, so the songs play their audio files directly; only the variant
// "transcoded (HLS)" plays a stream. With the video shown, Loose Song played the sound of its video,
// which the server sends as HLS, through Media Source Extensions: in the WebKit of Linux such a
// stream sometimes never reached the audio graph although the element played inside it and the
// graph ran (the time of the element leapt a second ahead at the start, the analyser read silence
// for 15 seconds; CI runs 285 and 296), and every variant then played a stream.

test.describe.configure({ mode: 'serial' })
test.use({ storageState: emptyStorageState, locale: 'en-US' })

/** Key of the id of the device in the local storage of the web app (src/player/device.ts). */
const deviceIdKey = 'wavemp.device-id'

/** How long to wait for the page to load the profile and its queue, or for a change of the player. */
const loadTime = { timeout: 15_000 }

/**
 * How long the player may take to get the sound back: play waits a second for the audio graph, a
 * handover three seconds, and a graph that renders nothing is noticed after two seconds of the song.
 */
const recovery = { timeout: 15_000 }

/** Seconds of the crossfade in the test of a pause during one. */
const crossfadeSeconds = 4

/** The songs of the queue, in the order they play. */
const queueTitles = ['Loose Song', 'First Song', 'Second Song'] as const

/** The profile of the running test. */
let listener: TestUser | null = null

/** What the page logged, for the attachments of a failed test. */
let consoleLines: string[] = []

/**
 * Lets the browser tell the server that it plays WAV only, a format of none of the test songs, so
 * every song arrives transcoded as HLS.
 */
async function playOnlyHls(page: Page): Promise<void> {
    await page.addInitScript(() => {
        const prototype = HTMLMediaElement.prototype
        const { canPlayType } = prototype
        prototype.canPlayType = function (this: HTMLMediaElement, type: string) {
            if (!type.startsWith('audio/')) {
                return canPlayType.call(this, type)
            }

            return type.startsWith('audio/wav') ? 'probably' : ''
        }
    })
}

/** Selects the profile with autoplay off and the queue, which waits paused at Loose Song. */
async function startWith(
    page: Page,
    request: APIRequestContext,
    profile: TestUser,
    crossfade: boolean,
): Promise<void> {
    const headers = await sessionHeaders(request, profile.id)
    await send(request, headers, 'patch', '/api/v1/me/settings', {
        language: 'en',
        playerViewMode: 'Cover',
        autoplay: { enabled: false },
        crossfade: { enabled: crossfade, seconds: crossfadeSeconds, albumsGapless: false },
    })
    const trackIds: string[] = []
    for (const title of queueTitles) {
        trackIds.push(await findTrackId(request, title))
    }

    const device = { id: `webkit-pause-${uniqueSuffix()}`, name: 'Safari · iPhone' }
    await send(request, headers, 'put', '/api/v1/me/playback-state', {
        items: trackIds.map((trackId) => ({ trackId })),
        currentIndex: 0,
        positionMilliseconds: 0,
        shuffle: false,
        originalOrder: [],
        repeat: 'Off',
        device,
    })
    await page.addInitScript(([key, value]) => localStorage.setItem(key, value), [
        deviceIdKey,
        device.id,
    ] as const)
    await page.goto('/profiles', { waitUntil: 'domcontentloaded' })
    await profileTile(page, profile.name).click()
    await expect(page).toHaveURL(homeUrl, loadTime)
    await expect(part(page, 'now-playing-title')).toHaveText(queueTitles[0], loadTime)
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bloading\b/, loadTime)
}

/** Taps play and waits until the song is heard through the audio graph (with all effects). */
async function playHeard(page: Page): Promise<void> {
    await startRecording(page)
    await part(page, 'btn-play').click()
    await expectPlayingHeard(page, 'graph')
}

/** The player shows that it plays, and a listener hears it the way given. */
async function expectPlayingHeard(page: Page, through: 'graph' | 'element'): Promise<void> {
    await expect(transport(page)).toHaveAttribute('data-state', /\bplaying\b/, recovery)
    await expect.poll(() => heard(page), recovery).toMatchObject({ heard: true, through })
    await expect(transport(page)).toHaveAttribute('data-state', /\bplaying\b/)
}

/**
 * The player is paused and stays so: nothing plays at any time over a few seconds (before the fix
 * the plain elements started the song again within them), and the lock screen shows it paused.
 */
async function expectPausedSilent(page: Page): Promise<void> {
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused', loadTime)
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bplaying\b/)
    const until = Date.now() + 4000
    while (Date.now() < until) {
        expect(await heard(page)).toEqual({ heard: false, through: null, playing: 0 })
    }
    await expect(part(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    expect(await page.evaluate(() => navigator.mediaSession.playbackState)).toBe('paused')
}

/** Waits until two songs play at once (a crossfade), checked every 50 milliseconds in the page. */
async function bothSongsPlay(page: Page): Promise<void> {
    await page.waitForFunction(
        () => {
            const audio = (window as unknown as { e2eAudio: { elements: Set<HTMLMediaElement> } })
                .e2eAudio
            const playing = [...audio.elements].filter(
                (element) => !element.paused && !element.ended && element.currentSrc !== '',
            )
            return playing.length >= 2
        },
        null,
        { polling: 50, ...recovery },
    )
}

/**
 * Whenever the player shows that it plays, a listener hears it: checked several times over a few
 * seconds.
 */
async function expectNeverPlayingUnheard(page: Page): Promise<void> {
    for (let check = 0; check < 6; check++) {
        const playing = /\bplaying\b/.test((await transport(page).getAttribute('data-state')) ?? '')
        const hearing = await heard(page)
        if (playing) {
            expect(hearing.heard, 'the player shows playing, so it is heard').toBe(true)
        }
    }
}

test.beforeEach(async ({ page, request }) => {
    test.setTimeout(90_000)
    consoleLines = []
    page.on('console', (message) => consoleLines.push(`${message.type()}: ${message.text()}`))
    await emulateAppleDevice(page)
    await emulateStandalone(page)
    await observeSystemAudio(page)
    await controlLockScreen(page)
    await traceMediaElements(page)
    await page.goto('/profiles', { waitUntil: 'domcontentloaded' })
    const capable = await page.evaluate(
        () => 'AudioContext' in window && 'mediaSession' in navigator,
    )
    // As in background-playback.spec.ts: the WebKit of Windows has neither API; npm run
    // test:webkit runs the tests in the WebKit of Linux, where a missing API fails them.
    test.skip(
        !capable && process.platform === 'win32',
        'The WebKit of Windows has no Web Audio or Media Session; ' +
            'npm run test:webkit runs the tests in the Playwright image',
    )
    expect(capable, 'WebKit with Web Audio and the Media Session API').toBe(true)
    listener = await createUser(request, `Pause ${uniqueSuffix()}`)
})

test.afterEach(async ({ page, request }, testInfo) => {
    await attachRecording(page, testInfo)
    if (testInfo.status !== testInfo.expectedStatus) {
        const report = await audioReport(page).catch((error: unknown) => String(error))
        const state = await transport(page)
            .getAttribute('data-state', { timeout: 1000 })
            .catch(() => null)
        // As files, so they stay in the output folder of the run.
        const reportPath = testInfo.outputPath('audio-report.json')
        await writeFile(reportPath, JSON.stringify({ transport: state, audio: report }, null, 2))
        await testInfo.attach('audio-report.json', {
            path: reportPath,
            contentType: 'application/json',
        })
        const consolePath = testInfo.outputPath('console.txt')
        await writeFile(consolePath, consoleLines.join('\n'))
        await testInfo.attach('console.txt', { path: consolePath, contentType: 'text/plain' })
    }

    if (listener) {
        await deleteUser(request, listener.id)
        listener = null
    }
})

const headphoneVariants = [
    { name: 'the elements hear of it first', graphFirst: false, hls: false },
    { name: 'the audio graph hears of it first', graphFirst: true, hls: false },
    { name: 'transcoded (HLS)', graphFirst: true, hls: true },
] as const

for (const variant of headphoneVariants) {
    test(`pauses when the headphones are taken out and is heard after play (${variant.name})`, async ({
        page,
        request,
    }) => {
        if (variant.hls) {
            await playOnlyHls(page)
        }

        await startWith(page, request, listener!, false)
        await playHeard(page)

        await takeHeadphonesOut(page, variant.graphFirst)

        await expectPausedSilent(page)
        await expect(part(page, 'now-playing-title')).toHaveText(queueTitles[0])

        // Play resumes the audio graph before the song starts: it is heard, with all effects.
        await part(page, 'btn-play').click()
        await expectPlayingHeard(page, 'graph')
        await expect(transport(page)).not.toHaveAttribute('data-state', /\bplain-audio\b/)
        expect(await graphCount(page)).toBe(1)
    })
}

test('pauses when the headphones are taken out during a crossfade', async ({ page, request }) => {
    await startWith(page, request, listener!, true)
    await playHeard(page)
    // Near the end of Loose Song (60 seconds), the way the lock screen moves it.
    await page.evaluate(() => {
        const handler = (
            window as unknown as { e2eLockScreen: Record<string, MediaSessionActionHandler> }
        ).e2eLockScreen.seekto
        if (!handler) {
            throw new Error('The app handles no seekto of the lock screen.')
        }

        handler({ action: 'seekto', seekTime: 54 })
    })
    // The crossfade: both songs play. First Song lasts two seconds, so the page checks often.
    await bothSongsPlay(page)

    // The graph hears of it first: before the fix both songs moved to the plain elements.
    await takeHeadphonesOut(page, true)

    await expectPausedSilent(page)
    await part(page, 'btn-play').click()
    await expectPlayingHeard(page, 'graph')
})

test('pauses with a pause the system gives the audio graph and plays with its play', async ({
    page,
    request,
}) => {
    await startWith(page, request, listener!, false)
    await playHeard(page)

    // The lock screen or the headphones: WebKit gives the pause to the graph instead of the page.
    await pauseTheGraph(page)
    await expectPausedSilent(page)

    // And the play as well: the player plays again and is heard.
    await playTheGraph(page)
    await expectPlayingHeard(page, 'graph')
    await expectNeverPlayingUnheard(page)
})

test('is heard when the system starts the song again after a call', async ({ page, request }) => {
    await startWith(page, request, listener!, false)
    await playHeard(page)

    // WebKit tells the graph of the interruption first: nothing may play during the call (before
    // the fix the song moved to the plain elements and played on through the speaker).
    await interruptAudio(page, true)
    await expectPausedSilent(page)

    // WebKit starts the element again by itself, while the audio graph stays interrupted: the
    // player must not show it playing unheard; it plays on its plain elements instead.
    await endInterruption(page)
    await expectPlayingHeard(page, 'element')
    await expect(transport(page)).toHaveAttribute('data-state', /\bplain-audio\b/)
    await expectNeverPlayingUnheard(page)
})

test('plays heard after a call and gets its effects back with a new graph at the next tap', async ({
    page,
    request,
}) => {
    await startWith(page, request, listener!, false)
    await playHeard(page)
    await interruptAudio(page, false)
    await expectPausedSilent(page)

    // Play: the old graph stays interrupted, the song is heard on the plain elements.
    await part(page, 'btn-play').click()
    await expectPlayingHeard(page, 'element')
    await expect(transport(page)).toHaveAttribute('data-state', /\bplain-audio\b/)

    // The next tap anywhere builds a new audio graph, and the song is heard through it.
    await part(page, 'now-playing-title').click()
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bplain-audio\b/, recovery)
    await expectPlayingHeard(page, 'graph')
    expect(await graphCount(page)).toBe(2)
})

test('is heard on the plain elements when the audio graph runs but renders nothing', async ({
    page,
    request,
}) => {
    await startWith(page, request, listener!, false)
    await playHeard(page)

    await stallTheGraph(page)

    // Within a few seconds of the song the player notices and plays on where it is heard.
    await expectPlayingHeard(page, 'element')
    await expect(transport(page)).toHaveAttribute('data-state', /\bplain-audio\b/)

    // The next tap builds a new audio graph.
    await part(page, 'now-playing-title').click()
    await expect(transport(page)).not.toHaveAttribute('data-state', /\bplain-audio\b/, recovery)
    await expectPlayingHeard(page, 'graph')
    expect(await graphCount(page)).toBe(2)
})
