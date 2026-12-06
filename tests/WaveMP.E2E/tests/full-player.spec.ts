import { expect, test, type CDPSession, type Locator, type Page } from './helpers/test'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { audioStream, hold } from './helpers/player'
import { emptyStorageState } from './helpers/storage'

// The player (WMP-108): titles and artists too long for their place scroll like a marquee, the
// full-screen player on phones closes when it is swiped down (following the finger, by distance
// and by speed), and tapping its cover opens the switch between cover, video and visualization,
// the same choice as on Now Playing. Every test uses a profile of its own, as the view belongs to
// the profile. With the synthetic test media of scripts/generate-media.sh: "Loose Song" has a
// video and lasts 60 seconds, "First Song" has no video. The tests that need the same song all along
// pause it, as the queue would move on.

// Without WebGL the visualization shows its hint instead of drawing in software (see
// stage-modes.spec.ts for the reason).
test.use({
    storageState: emptyStorageState,
    locale: 'en-US',
    launchOptions: { args: ['--disable-webgl'] },
})

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function marquee(page: Page, place: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${place}'] > [data-part='marquee']`)
}

function viewSegment(page: Page, item: string): Locator {
    return page.locator(
        `[data-part='app'] [data-part='player-view-switch'] [data-part='segment'][data-item='${item}']`,
    )
}

async function playSong(page: Page, id: string, title: string): Promise<void> {
    await page.goto(`/library/tracks/${id}`)
    await part(page, 'detail-actions').locator("[data-item='play']").click()
    await expect(marquee(page, 'now-playing-title')).toHaveText(title)
}

/**
 * Plays a song and pauses it at once, so it stays the current song. The audio waits until the song
 * is paused, so a song of two seconds cannot end before (see hold).
 */
async function playPaused(page: Page, id: string, title: string): Promise<void> {
    const releaseStream = await hold(page, audioStream)
    await playSong(page, id, title)
    const transport = part(page, 'transport')
    await expect(transport).toHaveAttribute('data-state', /^playing\b/)
    await part(page, 'btn-play').filter({ visible: true }).click()
    await expect(transport).toHaveAttribute('data-state', /^paused\b/)
    releaseStream()
}

async function expandPlayer(page: Page): Promise<void> {
    const transport = part(page, 'transport')
    await part(page, 'now-playing-mini').click()
    await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
    // The full-screen player is in place before a finger touches it.
    await expect.poll(async () => (await transport.boundingBox())?.y).toBe(0)
}

/** The horizontal offset of the text of a marquee, in pixels (negative while it scrolled). */
function marqueeOffset(text: Locator): Promise<number> {
    return text.evaluate((element) => {
        const box = element.getBoundingClientRect()
        const place = element.parentElement!.getBoundingClientRect()
        return box.left - place.left
    })
}

/**
 * A state of an element as the page entered it: its data-state, the time, and where it was then
 * (the offset of its left edge from its parent and --wmp-swipe-duration).
 */
interface StateRecord {
    state: string
    /** performance.now() of the page when the state began, in milliseconds. */
    time: number
    offset: number
    /**
     * The offset once the transitions of the element running at the change have ended (a
     * transition of the previous state that started late on a busy machine ends in this one); null
     * until then.
     */
    settledOffset: number | null
    swipeDuration: number | null
}

/**
 * Records every change of data-state of an element from now on, in the page itself. The times and
 * places are those of the page at the change and not of the test, which on a busy machine sees a
 * state only some time after it began, or not at all if it lasted only a moment.
 */
async function recordStates(target: Locator): Promise<void> {
    await target.evaluate((element) => {
        const records: StateRecord[] = []
        ;(element as unknown as { wavempStates: StateRecord[] }).wavempStates = records
        const offset = () =>
            element.getBoundingClientRect().left -
            element.parentElement!.getBoundingClientRect().left
        new MutationObserver(() => {
            const duration = Number.parseFloat(
                getComputedStyle(element).getPropertyValue('--wmp-swipe-duration'),
            )
            const record: StateRecord = {
                state: element.getAttribute('data-state') ?? '',
                time: performance.now(),
                offset: offset(),
                settledOffset: null,
                swipeDuration: Number.isNaN(duration) ? null : duration,
            }
            records.push(record)
            // A canceled transition (the next state came first) rejects.
            void Promise.all(
                element.getAnimations().map((animation) => animation.finished.catch(() => null)),
            ).then(() => (record.settledOffset = offset()))
        }).observe(element, { attributes: true, attributeFilter: ['data-state'] })
    })
}

/** The states recordStates recorded so far, oldest first. */
function recordedStates(target: Locator): Promise<StateRecord[]> {
    return target.evaluate(
        (element) => (element as unknown as { wavempStates: StateRecord[] }).wavempStates,
    )
}

/**
 * The last recorded state that is the text or matches the pattern, before the record at index
 * before (default: all of them).
 */
function lastState(
    records: StateRecord[],
    state: string | RegExp,
    before = records.length,
): { record: StateRecord; index: number } {
    const index = records
        .slice(0, before)
        .findLastIndex((record) =>
            typeof state === 'string' ? record.state === state : state.test(record.state),
        )
    expect(index, `a state ${state} in ${JSON.stringify(records)}`).toBeGreaterThanOrEqual(0)
    return { record: records[index]!, index }
}

/** Makes the place of the title narrow, so its text no longer fits. */
async function narrowTitle(page: Page): Promise<void> {
    await page.addStyleTag({
        content: `[data-part='now-playing-title'] {
            inline-size: 2.5rem !important;
            max-inline-size: 2.5rem !important;
            justify-self: center;
        }`,
    })
}

let user: TestUser

test.beforeEach(async ({ page, request }) => {
    user = await createUser(request, `Player ${uniqueSuffix()}`)
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    await expect(page).toHaveURL(homeUrl)
})

test.afterEach(async ({ request }) => {
    await deleteUser(request, user.id)
})

test.describe('long titles', () => {
    test('rest, scroll slowly to their end, pause there and start again', async ({
        page,
        request,
        isMobile,
    }) => {
        test.setTimeout(60_000)
        await playPaused(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
        if (isMobile) {
            await expandPlayer(page)
        }

        // A title that fits stays still.
        const title = marquee(page, 'now-playing-title')
        await expect(title).toHaveAttribute('data-state', 'fit')

        await recordStates(title)
        await narrowTitle(page)
        await expect(title).toHaveAttribute('data-state', 'overflow waiting')
        expect(await marqueeOffset(title)).toBeCloseTo(0, 0)
        // Cut off, its end fades out.
        const mask = await title.evaluate(
            (element) => getComputedStyle(element.parentElement!).maskImage,
        )
        expect(mask).toContain('linear-gradient')

        // About three seconds later it scrolls, slowly and to the left.
        await expect(title).toHaveAttribute('data-state', 'overflow scrolling', {
            timeout: 6000,
        })
        const started = await recordedStates(title)
        const scrolling = lastState(started, 'overflow scrolling')
        const waiting = lastState(started, 'overflow waiting', scrolling.index)
        expect(scrolling.record.time - waiting.record.time).toBeGreaterThan(2500)
        expect(waiting.record.offset).toBeCloseTo(0, 0)
        const distance = await title.evaluate((element) =>
            Number.parseFloat(getComputedStyle(element).getPropertyValue('--wmp-marquee-distance')),
        )
        expect(distance).toBeGreaterThan(10)
        await expect.poll(() => marqueeOffset(title)).toBeLessThan(-2)

        // It rests at its end, the whole distance moved, and starts again from the beginning.
        await expect(title).toHaveAttribute('data-state', 'overflow end', {
            timeout: 8000,
        })
        // The scrolling that a busy browser started late ends in this rest.
        await expect
            .poll(async () => lastState(await recordedStates(title), 'overflow end').record)
            .toMatchObject({ settledOffset: expect.closeTo(-distance, 0) })
        await expect(title).toHaveAttribute('data-state', 'overflow waiting', {
            timeout: 5000,
        })
        await expect.poll(() => marqueeOffset(title)).toBeCloseTo(0, 0)
    })

    test('end with an ellipsis and stay still with reduced motion', async ({
        page,
        request,
        isMobile,
    }) => {
        await page.emulateMedia({ reducedMotion: 'reduce' })
        await playPaused(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
        if (isMobile) {
            await expandPlayer(page)
        }

        await narrowTitle(page)
        const title = marquee(page, 'now-playing-title')
        await expect(title).toHaveAttribute('data-state', 'overflow')
        expect(await title.evaluate((element) => getComputedStyle(element).textOverflow)).toBe(
            'ellipsis',
        )

        await page.waitForTimeout(4000)
        await expect(title).toHaveAttribute('data-state', 'overflow')
        expect(await marqueeOffset(title)).toBeCloseTo(0, 0)
    })
})

test.describe('full-screen player', () => {
    test.skip(({ isMobile }) => !isMobile, 'the full-screen player exists on phones only')

    /** Touch input of the phone through the DevTools protocol (Chromium). */
    async function touch(page: Page): Promise<CDPSession> {
        return page.context().newCDPSession(page)
    }

    /**
     * Sends a touch event at a time of its own: ms milliseconds after base (a Date.now()). The
     * browser then takes the time of the event from the command instead of the moment it handles
     * it, so the speed the player measures is the one of the test and not the load of the machine.
     * The times start at base and not before: a time before the page loaded would count as its
     * start.
     */
    async function touchAt(
        cdp: CDPSession,
        type: 'touchStart' | 'touchMove' | 'touchEnd',
        touchPoints: { x: number; y: number }[],
        base: number,
        ms: number,
    ): Promise<void> {
        await cdp.send('Input.dispatchTouchEvent', {
            type,
            touchPoints,
            timestamp: (base + ms) / 1000,
        })
    }

    /** The point in the middle of the cover of the full-screen player. */
    async function coverPoint(page: Page): Promise<{ x: number; y: number }> {
        const box = (await part(page, 'player-media').boundingBox())!
        return {
            x: Math.round(box.x + box.width / 2),
            y: Math.round(box.y + box.height / 2),
        }
    }

    async function transportTop(page: Page): Promise<number> {
        return (await part(page, 'transport').boundingBox())!.y
    }

    /**
     * Checks from the states recordStates recorded that the player closed after a flick: it
     * left the screen (dismissing) at the speed of the flick, in at most 300 milliseconds. The
     * leaving lasts only that long, so the test reads it from the records and not from the page.
     */
    async function expectDismissedQuickly(transport: Locator): Promise<void> {
        const { record } = lastState(await recordedStates(transport), /\bdismissing\b/)
        expect(record.swipeDuration).not.toBeNull()
        expect(record.swipeDuration!).toBeLessThanOrEqual(300)
    }

    test('follows a slow drag and snaps back after a short one', async ({ page, request }) => {
        await playPaused(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
        await expandPlayer(page)
        const transport = part(page, 'transport')
        const cdp = await touch(page)
        const start = await coverPoint(page)

        // A short, slow drag: a move of 10 pixels every 40 milliseconds, and the finger rests 200
        // milliseconds before it lets go. The player follows the finger, then snaps back.
        let base = Date.now()
        await touchAt(cdp, 'touchStart', [start], base, 0)
        for (let step = 1; step <= 10; step++) {
            await touchAt(
                cdp,
                'touchMove',
                [{ x: start.x, y: start.y + step * 10 }],
                base,
                step * 40,
            )
        }
        await expect(transport).toHaveAttribute('data-state', /\bdragging\b/)
        // It follows the finger (90 pixels past the start of the drag).
        await expect.poll(() => transportTop(page)).toBeGreaterThan(70)
        expect(await transportTop(page)).toBeLessThan(110)
        await touchAt(cdp, 'touchEnd', [], base, 10 * 40 + 200)

        await expect(transport).not.toHaveAttribute('data-state', /\bdragging\b/)
        await expect(transport).toHaveAttribute('data-state', /\bexpanded\b/)
        await expect.poll(() => transportTop(page)).toBe(0)
        // The drag was no tap: the view switch stayed closed.
        await expect(part(page, 'player-view-switch')).toBeHidden()

        // A long, slow drag closes it, like the arrow at the top left: half the screen in moves of
        // a fortieth of it every 40 milliseconds, and the finger rests 200 milliseconds again.
        const viewport = page.viewportSize()!
        base = Date.now()
        await touchAt(cdp, 'touchStart', [start], base, 0)
        for (let step = 1; step <= 20; step++) {
            const y = start.y + step * (viewport.height / 40)
            await touchAt(cdp, 'touchMove', [{ x: start.x, y }], base, step * 40)
        }
        await touchAt(cdp, 'touchEnd', [], base, 20 * 40 + 200)

        await expect(transport).not.toHaveAttribute('data-state', /\bexpanded\b/)
        await expect(part(page, 'btn-collapse')).toBeHidden()
        await expect(part(page, 'now-playing-mini')).toBeFocused()
    })

    test('closes on a short fast flick', async ({ page, request }) => {
        await playPaused(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
        await expandPlayer(page)
        const transport = part(page, 'transport')
        const cdp = await touch(page)
        const start = await coverPoint(page)
        await recordStates(transport)

        // 160 pixels, less than a quarter of the screen, in 48 milliseconds: one move per frame,
        // and the finger lets go 8 milliseconds after the last one.
        const base = Date.now()
        await touchAt(cdp, 'touchStart', [start], base, 0)
        for (const { ms, offset } of [
            { ms: 16, offset: 40 },
            { ms: 32, offset: 100 },
            { ms: 48, offset: 160 },
        ]) {
            await touchAt(cdp, 'touchMove', [{ x: start.x, y: start.y + offset }], base, ms)
        }
        await touchAt(cdp, 'touchEnd', [], base, 56)

        await expect(transport).not.toHaveAttribute('data-state', /\bexpanded\b/)
        // It left at the speed of the flick: quickly, in at most 300 milliseconds.
        await expectDismissedQuickly(transport)
    })

    test('closes on a fast flick whose moves arrived as one', async ({ page, request }) => {
        await playPaused(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
        await expandPlayer(page)
        const transport = part(page, 'transport')
        const cdp = await touch(page)
        const start = await coverPoint(page)
        await recordStates(transport)

        // A busy phone hands the moves of a flick over as one: 160 pixels 40 milliseconds after
        // the finger pressed, and it lets go 8 milliseconds later. The speed counts from the press.
        const base = Date.now()
        await touchAt(cdp, 'touchStart', [start], base, 0)
        await touchAt(cdp, 'touchMove', [{ x: start.x, y: start.y + 160 }], base, 40)
        await touchAt(cdp, 'touchEnd', [], base, 48)

        await expect(transport).not.toHaveAttribute('data-state', /\bexpanded\b/)
        await expectDismissedQuickly(transport)
    })

    test('chooses cover, video and visualization with the view switch', async ({
        page,
        request,
    }) => {
        await playSong(page, await findTrackId(request, 'Loose Song'), 'Loose Song')
        await expandPlayer(page)
        const media = part(page, 'player-media')
        const viewSwitch = part(page, 'player-view-switch')
        const mini = part(page, 'now-playing-mini')

        // A new profile starts with the video, which the player shows on the cover once ready.
        await expect(viewSwitch).toBeHidden()
        await expect(media).toHaveAttribute('data-state', 'video', {
            timeout: 15_000,
        })
        await expect(part(page, 'player-video')).toBeVisible()

        // A tap on the cover opens the switch, like the buttons of Now Playing.
        await mini.tap()
        await expect(viewSwitch).toBeVisible()
        await expect(mini).toHaveAttribute('aria-expanded', 'true')
        await expect(
            viewSwitch.locator("[data-part='segmented-control'][role='radiogroup']"),
        ).toHaveAttribute('data-item', 'player-view')
        await expect(viewSegment(page, 'video')).toHaveAttribute('aria-checked', 'true')

        await viewSegment(page, 'cover').tap()
        await expect(viewSegment(page, 'cover')).toHaveAttribute('aria-checked', 'true')
        await expect(media).toHaveAttribute('data-state', 'cover')
        await expect(part(page, 'player-video')).toHaveCount(0)

        await viewSegment(page, 'visualization').tap()
        await expect(media).toHaveAttribute('data-state', 'visualization')
        await expect(part(page, 'player-visualization')).toBeVisible()
        // Without WebGL the visualization cannot draw; it says so in its state.
        await expect(part(page, 'player-visualization')).toHaveAttribute(
            'data-state',
            'unsupported',
        )

        await viewSegment(page, 'video').tap()
        await expect(media).toHaveAttribute('data-state', 'video', {
            timeout: 15_000,
        })
        await expect(part(page, 'player-visualization')).toHaveCount(0)

        // The choice is the one of Now Playing: closing the player, the stage shows the video.
        await mini.tap()
        await expect(viewSwitch).toBeHidden()
        await part(page, 'btn-collapse').tap()
        await page
            .locator("[data-part='app'] a[href='/now-playing']")
            .filter({ visible: true })
            .click()
        await expect(page).toHaveURL(/\/now-playing$/)
        await expect(
            page.locator(
                "[data-part='app'] [data-part='stage-actions'] [data-part='segment'][data-item='video']",
            ),
        ).toHaveAttribute('aria-checked', 'true')
    })

    test('offers the video only for songs with one', async ({ page, request }) => {
        // First Song lasts two seconds: paused, the queue does not move on to a song with a video.
        await playPaused(page, await findTrackId(request, 'First Song'), 'First Song')
        await expandPlayer(page)
        await part(page, 'now-playing-mini').tap()

        await expect(viewSegment(page, 'video')).toBeDisabled()
        await expect(viewSegment(page, 'cover')).toHaveAttribute('aria-checked', 'true')
        await expect(part(page, 'player-media')).toHaveAttribute('data-state', 'cover')
    })
})
