import {
    expect,
    test,
    type Browser,
    type BrowserContext,
    type Locator,
    type Page,
} from './helpers/test'
import { createUser, deleteUser, findTrackId, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { savePausedQueue } from './helpers/player'
import { emptyStorageState } from './helpers/storage'

// Device sync and remote control (WMP-47) with two browsers of one profile: two browser contexts
// with empty storage, so each one is a device of its own. A plays, B is its remote once A allows
// remote control. The profile is an own one, as the devices and the playback belong to the
// profile. With the synthetic test media of scripts/generate-media.sh: "Loose Song" lasts 60
// seconds, "First Song" two. The devices are found by their state tokens: "current" is the device
// of the page itself. The spec opens its own contexts and checks the desktop transport bar, so it
// runs in the project "chromium" only. The last tests check a radio that a remote starts, the
// songs it keeps waiting, how a remote shows that it starts or why it could not, and the songs
// autoplay keeps waiting on the device that plays.
test.beforeEach(({}, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Two desktop browsers of their own')
})

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

/** The device picker of a page (a popover, so it lives in the top layer of the app). */
function picker(page: Page): Locator {
    return page.locator("[data-part='device-picker']")
}

/** The other device in the device picker of a page. */
function otherDevice(page: Page): Locator {
    return picker(page).locator("[data-part='device-item']:not([data-state~='current'])")
}

/** This device in the device picker of a page. */
function ownDevice(page: Page): Locator {
    return picker(page).locator("[data-part='device-item'][data-state~='current']")
}

async function openPicker(page: Page): Promise<void> {
    if (!(await picker(page).isVisible())) {
        await part(page, 'btn-devices').click()
    }
    await expect(picker(page)).toHaveAttribute('data-state', 'open')
}

async function closePicker(page: Page): Promise<void> {
    if (await picker(page).isVisible()) {
        await page.keyboard.press('Escape')
    }
    await expect(picker(page)).toBeHidden()
}

async function enterAs(context: BrowserContext, user: TestUser, existing?: Page): Promise<Page> {
    const page = existing ?? (await context.newPage())
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    await expect(page).toHaveURL(homeUrl)
    // Registered with the hub: the devices button knows the connection.
    await expect(part(page, 'devices')).toHaveAttribute('data-state', /\bconnected\b/)
    return page
}

async function newDevice(browser: Browser, user: TestUser): Promise<Page> {
    const context = await browser.newContext({ storageState: emptyStorageState, locale: 'en-US' })
    return enterAs(context, user)
}

function transport(page: Page): Locator {
    return part(page, 'transport')
}

/** Position of the player in seconds, as its seek slider tells it. */
async function position(page: Page): Promise<number> {
    return Number(await part(page, 'seek').getByRole('slider').getAttribute('aria-valuenow'))
}

/** Opens Now Playing without loading the page again. */
async function openNowPlaying(page: Page): Promise<void> {
    await page.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
    await expect(page).toHaveURL(/\/now-playing$/)
}

/** The entries of the queue on Now Playing. */
function queueItems(page: Page): Locator {
    return page.locator("[data-part='app'] [data-part='queue'] [data-part='queue-item']")
}

/** Turns on remote control in the device picker of a page. */
async function allowRemoteControl(page: Page): Promise<void> {
    await openPicker(page)
    const toggle = picker(page).locator("[data-part='remote-control-toggle']")
    await expect(toggle).toHaveAttribute('aria-checked', 'false')
    await toggle.click()
    await expect(toggle).toHaveAttribute('aria-checked', 'true')
    await closePicker(page)
}

async function volume(page: Page): Promise<number> {
    return Number(await part(page, 'volume').getByRole('slider').getAttribute('aria-valuenow'))
}

test.describe('remote control', () => {
    // No profile in the projects the spec skips: the hooks run there as well.
    let user: TestUser | undefined
    const contexts: BrowserContext[] = []

    test.beforeEach(async ({ request }) => {
        user = await createUser(request, `Remote ${uniqueSuffix()}`)
    })

    test.afterEach(async ({ request }) => {
        await Promise.all(contexts.splice(0).map((context) => context.close()))
        if (user) {
            await deleteUser(request, user.id)
            user = undefined
        }
    })

    test('controls a device that allows it and hands playback over and back', async ({
        browser,
        request,
    }) => {
        test.slow()
        if (!user) {
            throw new Error('The profile of the test was not created.')
        }
        const looseSong = await findTrackId(request, 'Loose Song')

        const a = await newDevice(browser, user)
        contexts.push(a.context())
        const b = await newDevice(browser, user)
        contexts.push(b.context())

        // A plays Loose Song and pauses it, so it stays the current song.
        await a.goto(`/library/tracks/${looseSong}`)
        await part(a, 'detail-actions').locator("[data-item='play']").click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await part(a, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^paused\b/)

        // B gives A a name in the settings; both see each other.
        await b.goto('/settings')
        const known = b.locator(
            "[data-part='app'] [data-part='known-device']:not([data-state~='current'])",
        )
        await expect(known).toHaveCount(1)
        await expect(known).toHaveAttribute('data-state', /\bonline\b/)
        const name = known.locator("[data-field='device-name'] input")
        await name.fill('Desk')
        await name.press('Enter')
        await expect(known).toHaveAttribute('data-state', /\brenamed\b/)

        await openPicker(a)
        await expect(picker(a).locator("[data-part='device-item']")).toHaveCount(2)
        await expect(ownDevice(a).locator("[data-part='label']")).toHaveText('Desk')
        await expect(ownDevice(a)).toHaveAttribute('aria-checked', 'true')
        await expect(part(a, 'btn-devices')).toHaveAttribute('data-state', 'local')

        // Without the permission of A, B sees it greyed out and stays on its own.
        await openPicker(b)
        await expect(picker(b).locator("[data-part='device-item']")).toHaveCount(2)
        await expect(otherDevice(b).locator("[data-part='label']")).toHaveText('Desk')
        await expect(otherDevice(b)).toHaveAttribute('aria-disabled', 'true')
        await expect(otherDevice(b)).toHaveAttribute('data-state', /\bblocked\b/)
        await expect(otherDevice(b).locator("[data-part='device-meta']")).toHaveText('Paused')
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'local')
        await closePicker(b)

        // A allows remote control: B becomes its remote and shows what A plays.
        const toggle = picker(a).locator("[data-part='remote-control-toggle']")
        await expect(toggle).toHaveAttribute('aria-checked', 'false')
        await toggle.click()
        await expect(toggle).toHaveAttribute('aria-checked', 'true')
        await closePicker(a)

        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await expect(transport(b)).toHaveAttribute('data-state', /\bremote\b/)
        await expect(part(b, 'remote-status')).toHaveText('Playing on Desk')
        await expect(part(b, 'now-playing-title')).toHaveText('Loose Song')
        await openPicker(b)
        await expect(otherDevice(b)).not.toHaveAttribute('aria-disabled', 'true')
        await expect(otherDevice(b)).toHaveAttribute('data-state', /\ballowed\b/)
        await expect(otherDevice(b)).toHaveAttribute('aria-checked', 'true')
        await closePicker(b)

        // Play and pause.
        await part(b, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await expect(transport(b)).toHaveAttribute('data-state', /^playing\b/)
        await part(b, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^paused\b/)
        await expect(transport(b)).toHaveAttribute('data-state', /^paused\b/)

        // Seek: to the start, then ten seconds on.
        const seek = part(b, 'seek').getByRole('slider')
        await seek.focus()
        await b.keyboard.press('Home')
        await expect.poll(() => position(a)).toBe(0)
        await expect.poll(() => position(b)).toBe(0)
        await b.keyboard.press('PageUp')
        await expect.poll(() => position(a)).toBe(10)
        await expect.poll(() => position(b)).toBe(10)

        // Volume.
        const start = await volume(a)
        await part(b, 'volume').getByRole('slider').focus()
        await b.keyboard.press('ArrowLeft')
        await expect.poll(() => volume(a)).toBeCloseTo(Math.max(0, start - 0.05), 2)
        await expect.poll(() => volume(b)).toBeCloseTo(Math.max(0, start - 0.05), 2)

        // The queue: B adds First Song from its library, then skips to it. B loads the page again,
        // so it acts as the remote of A only once it is connected again and knows that A plays;
        // until then an action of B is one of its own player (it would add the song to its own
        // queue, and A would stay on Loose Song when B skips).
        await b.goto('/library/songs')
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        const firstSong = part(b, 'list-row').filter({ hasText: 'First Song' }).first()
        await firstSong.click({ button: 'right' })
        await b.locator("[data-part='context-menu'] [data-item='add-to-queue']").click()
        await part(b, 'btn-next').click()
        await expect(part(a, 'now-playing-title')).toHaveText('First Song')
        await expect(part(b, 'now-playing-title')).toHaveText('First Song')

        // An entry of the queue of A, chosen on B, plays on A.
        await openNowPlaying(b)
        const entries = b.locator("[data-part='app'] [data-part='queue'] [data-part='queue-item']")
        await expect(entries).toHaveCount(2)
        await entries
            .filter({ hasText: 'Loose Song' })
            .locator("[data-part='queue-item-info']")
            .click()
        await expect(part(a, 'now-playing-title')).toHaveText('Loose Song')
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await part(b, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^paused\b/)

        // The menu of a song of the queue of A, opened on B, moves it on A; the menu of the
        // current song in the transport bar of B is the one of the song A plays.
        const menuOnB = b.locator("[data-part='context-menu']:popover-open:not([data-kind])")
        await entries.filter({ hasText: 'First Song' }).click({ button: 'right' })
        await expect(menuOnB).toHaveAttribute('data-place', 'queue')
        await menuOnB.locator("[data-item='move-up']").click()
        await expect(entries.locator("[data-part='queue-item-title']")).toHaveText([
            'First Song',
            'Loose Song',
        ])
        await a.locator("[data-part='app'] a[href='/now-playing']").filter({ visible: true }).click()
        await expect(queueItems(a).locator("[data-part='queue-item-title']")).toHaveText([
            'First Song',
            'Loose Song',
        ])
        await part(b, 'now-playing-mini').click({ button: 'right' })
        await expect(menuOnB).toHaveAttribute('data-place', 'transport')
        await menuOnB.locator("[data-item='details']").click()
        await expect(b).toHaveURL(/\/library\/tracks\/[0-9a-f-]+$/)
        await expect(part(b, 'detail-title')).toHaveText('Loose Song')

        // B takes playback over at the position of A; A pauses.
        const paused = await position(a)
        await openPicker(b)
        await ownDevice(b).click()
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'local')
        await expect(ownDevice(b)).toHaveAttribute('aria-checked', 'true')
        await closePicker(b)
        await expect(part(b, 'now-playing-title')).toHaveText('Loose Song')
        await expect(transport(b)).toHaveAttribute('data-state', /^paused\b/)
        await expect.poll(() => position(b)).toBeGreaterThanOrEqual(paused - 1)
        expect(await position(b)).toBeLessThanOrEqual(paused + 1)
        await expect(transport(a)).toHaveAttribute('data-state', /^paused\b/)

        // B plays and hands playback back to A, which goes on near the same position.
        await part(b, 'btn-play').click()
        await expect(transport(b)).toHaveAttribute('data-state', /^playing\b/)
        await expect.poll(() => position(b)).toBeGreaterThanOrEqual(paused + 1)
        const before = await position(b)
        const playingSince = Date.now()
        await openPicker(b)
        await otherDevice(b).click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await expect(part(a, 'now-playing-title')).toHaveText('Loose Song')
        const after = await position(a)
        // The song played on all the time, first on B and then on A, and never faster than the
        // clock: A goes on where B was, not from the start and not further. The time it played
        // since is measured, as a busy machine takes its time for the hand-over.
        const played = (Date.now() - playingSince) / 1000
        expect(after).toBeGreaterThanOrEqual(before - 1)
        expect(after).toBeLessThanOrEqual(before + played + 1)
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await expect(otherDevice(b)).toHaveAttribute('aria-checked', 'true')
        await closePicker(b)
        await part(b, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^paused\b/)

        // A reload ends the permission: A is greyed out on B again, and B plays on its own.
        await a.reload()
        await expect(part(a, 'devices')).toHaveAttribute('data-state', /\bconnected\b/)
        await openPicker(a)
        await expect(picker(a).locator("[data-part='remote-control-toggle']")).toHaveAttribute(
            'aria-checked',
            'false',
        )
        await closePicker(a)
        await openPicker(b)
        await expect(otherDevice(b)).toHaveAttribute('aria-disabled', 'true')
        await expect(otherDevice(b)).toHaveAttribute('data-state', /\bblocked\b/)
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'local')
    })

    test('plays a radio started on a remote as a radio there and keeps it over reloads', async ({
        browser,
        request,
    }) => {
        test.slow()
        if (!user) {
            throw new Error('The profile of the test was not created.')
        }
        const looseSong = await findTrackId(request, 'Loose Song')

        const a = await newDevice(browser, user)
        contexts.push(a.context())
        const b = await newDevice(browser, user)
        contexts.push(b.context())

        // A plays and allows remote control: B becomes its remote.
        await a.goto(`/library/tracks/${looseSong}`)
        await part(a, 'detail-actions').locator("[data-item='play']").click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await allowRemoteControl(a)
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')

        // B starts the radio of Loose Song (60 seconds long, so it plays while the test checks):
        // A plays the song first and chooses the next songs of the radio itself.
        await b.goto('/library/songs')
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await part(b, 'list-row')
            .filter({ hasText: 'Loose Song' })
            .first()
            .click({ button: 'right' })
        await b.locator("[data-part='context-menu'] [data-item='start-radio']").click()
        await openNowPlaying(a)
        const onA = part(a, 'autoplay')
        await expect(onA).toHaveAttribute('data-mode', 'radio', { timeout: 15_000 })
        await expect(onA).toHaveAttribute('data-station', 'track')
        await expect(onA.locator("[data-part='section-title']")).toHaveText('Radio: Loose Song')
        await expect(onA.locator("[data-part='autoplay-item']").first()).toBeVisible({
            timeout: 15_000,
        })
        await expect(part(a, 'now-playing-title')).toHaveText('Loose Song')
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await expect(queueItems(a)).toHaveCount(1)

        // B shows on Now Playing the radio that A plays, with its button and the songs it keeps
        // waiting, and names the device that picks them.
        await openNowPlaying(b)
        const onB = part(b, 'autoplay')
        await expect(onB).toHaveAttribute('data-state', 'ready')
        await expect(onB).toHaveAttribute('data-mode', 'radio')
        await expect(onB.locator("[data-part='section-title']")).toHaveText('Radio: Loose Song')
        await expect(onB.locator("[data-part='autoplay-device']")).toHaveText(
            /^The next songs are picked on .+ while it plays\.$/,
        )
        await expect(onB.locator("[data-part='autoplay-item']").first()).toBeVisible()

        // B pauses, which saves the playback of A; A reloads and goes on with the radio, which
        // chooses its next songs again.
        await part(b, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^paused\b/)
        await a.reload()
        await expect(part(a, 'devices')).toHaveAttribute('data-state', /\bconnected\b/)
        await expect(part(a, 'now-playing-title')).toHaveText('Loose Song')
        await expect(onA).toHaveAttribute('data-mode', 'radio')
        await expect(onA).toHaveAttribute('data-station', 'track')
        await expect(onA).not.toHaveAttribute('data-state', 'remote')
        await expect(onA.locator("[data-part='autoplay-item']").first()).toBeVisible({
            timeout: 15_000,
        })

        // The reload ended the permission: B went on with the radio by itself in the meantime.
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'local')
        await expect(onB).toHaveAttribute('data-mode', 'radio')
        await expect(onB).not.toHaveAttribute('data-state', 'remote')

        // A plays again and allows remote control: B is its remote with the radio again.
        await part(a, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await allowRemoteControl(a)
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await expect(onB).toHaveAttribute('data-state', 'ready')
        await expect(onB.locator("[data-part='autoplay-device']")).toBeVisible()

        // B reloads and still shows the radio that A plays with its waiting songs.
        await b.reload()
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await expect(onB).toHaveAttribute('data-state', 'ready')
        await expect(onB).toHaveAttribute('data-station', 'track')
        await expect(onB.locator("[data-part='autoplay-device']")).toBeVisible()

        // Next on B: A goes on with a song the radio chose, not with the end of a list.
        await part(b, 'btn-next').click()
        await expect(part(a, 'now-playing-title')).not.toHaveText('Loose Song')
        await expect(queueItems(a).nth(1)).toHaveAttribute('data-state', /\bautoplay\b/)
        await expect(onA).toHaveAttribute('data-mode', 'radio')

        // Stop radio on B ends the radio on A and on B.
        await onB.locator("[data-item='stop-radio']").click()
        await expect(
            a.locator("[data-part='app'] [data-part='autoplay'][data-mode='radio']"),
        ).toHaveCount(0)
        await expect(
            b.locator("[data-part='app'] [data-part='autoplay'][data-mode='radio']"),
        ).toHaveCount(0)
    })

    test('lists the waiting songs of a radio on a remote and shows that a radio starts', async ({
        browser,
        request,
    }) => {
        test.slow()
        if (!user) {
            throw new Error('The profile of the test was not created.')
        }
        const looseSong = await findTrackId(request, 'Loose Song')

        const a = await newDevice(browser, user)
        contexts.push(a.context())
        const b = await newDevice(browser, user)
        contexts.push(b.context())

        // A plays and allows remote control: B becomes its remote.
        await a.goto(`/library/tracks/${looseSong}`)
        await part(a, 'detail-actions').locator("[data-item='play']").click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await allowRemoteControl(a)
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')

        // A picks the first songs of a radio only when the test lets it, so the start can be seen.
        let release: () => void = () => undefined
        const held = new Promise<void>((resolve) => {
            release = resolve
        })
        await a.route('**/api/v1/me/radio/next*', async (route) => {
            await held
            await route.continue()
        })

        // B starts the personal radio on its home page and shows that it starts.
        await expect(b).toHaveURL(homeUrl)
        const radioOnB = part(b, 'radio-personal')
        await radioOnB.locator("[data-item='start-radio']").click()
        await expect(radioOnB).toHaveAttribute('data-state', 'starting')
        await expect(radioOnB.locator("[data-part='radio-status']")).toHaveText('Picking songs…')

        // The state comes from A: after a reload, B still shows that A picks the first songs.
        await b.reload()
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await expect(radioOnB).toHaveAttribute('data-state', 'starting')
        await expect(radioOnB.locator("[data-part='radio-status']")).toHaveText('Picking songs…')
        await expect(radioOnB.locator("[data-item='start-radio']")).toBeDisabled()

        // A gets its songs and plays them: B shows the radio on air.
        release()
        await expect(radioOnB).toHaveAttribute('data-state', 'playing', { timeout: 15_000 })
        await expect(radioOnB.locator("[data-part='radio-status']")).toHaveText('On air')

        // B starts the radio of Loose Song, which plays for a minute while the radio of A keeps
        // the other songs of the library waiting.
        await b.goto('/library/songs')
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        await part(b, 'list-row')
            .filter({ hasText: 'Loose Song' })
            .first()
            .click({ button: 'right' })
        await b.locator("[data-part='context-menu'] [data-item='start-radio']").click()
        await openNowPlaying(a)
        const onA = part(a, 'autoplay')
        await expect(onA.locator("[data-part='section-title']")).toHaveText('Radio: Loose Song', {
            timeout: 15_000,
        })
        await expect(part(a, 'now-playing-title')).toHaveText('Loose Song')
        const titlesOnA = onA.locator("[data-part='autoplay-item-title']")
        await expect.poll(() => titlesOnA.count(), { timeout: 15_000 }).toBeGreaterThanOrEqual(3)

        // B lists the same waiting songs in the same order and names the device that picks them.
        await openNowPlaying(b)
        const onB = part(b, 'autoplay')
        const titlesOnB = onB.locator("[data-part='autoplay-item-title']")
        await expect(onB).toHaveAttribute('data-mode', 'radio')
        await expect(onB).toHaveAttribute('data-state', 'ready')
        await expect(onB.locator("[data-part='section-title']")).toHaveText('Radio: Loose Song')
        await expect(onB.locator("[data-part='autoplay-device']")).toHaveText(
            /^The next songs are picked on .+ while it plays\.$/,
        )
        /**
         * B lists the waiting songs of A in the same order (both may still be on their way); some
         * songs wait unless empty is allowed.
         */
        const sameSongs = async (allowEmpty = false): Promise<void> => {
            await expect
                .poll(
                    async () => {
                        const shownOnA = (await titlesOnA.allTextContents()).join('\n')
                        const shownOnB = (await titlesOnB.allTextContents()).join('\n')
                        return (allowEmpty || shownOnA !== '') && shownOnA === shownOnB
                    },
                    { timeout: 15_000 },
                )
                .toBe(true)
        }
        await sameSongs()

        // Removing a waiting song on B removes it on A, and the radio does not pick it again.
        const removed = (await titlesOnB.first().textContent()) ?? ''
        await onB
            .locator("[data-part='autoplay-item']")
            .first()
            .locator("[data-item='remove']")
            .click()
        await expect(titlesOnA).not.toContainText([removed])
        await expect(titlesOnB).not.toContainText([removed])
        await sameSongs()

        // Choosing the second waiting song on B plays it on A at once; the one before it is
        // skipped and leaves the waiting songs.
        const skipped = (await titlesOnB.nth(0).textContent()) ?? ''
        const chosen = (await titlesOnB.nth(1).textContent()) ?? ''
        await onB.locator("[data-part='autoplay-item-info']").nth(1).click()
        await expect(queueItems(a).nth(1)).toContainText(chosen, { timeout: 15_000 })
        await expect(queueItems(a)).not.toContainText([skipped])
        await expect(titlesOnA).not.toContainText([chosen])
        await expect(titlesOnA).not.toContainText([skipped])
        await expect(queueItems(b).nth(1)).toContainText(chosen, { timeout: 15_000 })
        await sameSongs(true)
    })

    test('lists the waiting songs of autoplay on a remote and shows why a radio did not start', async ({
        browser,
        request,
    }) => {
        test.slow()
        if (!user) {
            throw new Error('The profile of the test was not created.')
        }
        const looseSong = await findTrackId(request, 'Loose Song')
        const firstSong = await findTrackId(request, 'First Song')

        // A waits paused with Loose Song (a minute long) before First Song, so autoplay keeps the
        // songs that follow First Song waiting while A plays; then it plays and allows remote
        // control, and B becomes its remote.
        const contextA = await browser.newContext({
            storageState: emptyStorageState,
            locale: 'en-US',
        })
        contexts.push(contextA)
        const pageA = await contextA.newPage()
        await savePausedQueue(pageA, request, user.id, {
            trackIds: [looseSong, firstSong],
            keepAutoplay: true,
        })
        const a = await enterAs(contextA, user, pageA)
        await expect(part(a, 'now-playing-title')).toHaveText('Loose Song')
        await part(a, 'btn-play').click()
        await expect(transport(a)).toHaveAttribute('data-state', /^playing\b/)
        await allowRemoteControl(a)
        const b = await newDevice(browser, user)
        contexts.push(b.context())
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')

        await openNowPlaying(a)
        const onA = part(a, 'autoplay')
        await expect(onA).toHaveAttribute('data-mode', 'autoplay')
        const titlesOnA = onA.locator("[data-part='autoplay-item-title']")
        await expect.poll(() => titlesOnA.count(), { timeout: 15_000 }).toBeGreaterThanOrEqual(1)

        // B lists the same waiting songs of autoplay and names the device that picks them.
        await openNowPlaying(b)
        const onB = part(b, 'autoplay')
        const titlesOnB = onB.locator("[data-part='autoplay-item-title']")
        await expect(onB).toHaveAttribute('data-mode', 'autoplay')
        await expect(onB).toHaveAttribute('data-state', 'ready', { timeout: 15_000 })
        await expect(onB.locator("[data-part='section-title']")).toHaveText('Autoplay')
        await expect(onB.locator("[data-part='autoplay-device']")).toHaveText(
            /^The next songs are picked on .+ while it plays\.$/,
        )
        const sameSongs = async (): Promise<void> => {
            await expect
                .poll(
                    async () =>
                        (await titlesOnA.allTextContents()).join('\n') ===
                        (await titlesOnB.allTextContents()).join('\n'),
                    { timeout: 15_000 },
                )
                .toBe(true)
        }
        await sameSongs()

        // Removing a waiting song on B removes it on A.
        const removed = (await titlesOnB.first().textContent()) ?? ''
        await onB
            .locator("[data-part='autoplay-item']")
            .first()
            .locator("[data-item='remove']")
            .click()
        await expect(titlesOnA).not.toContainText([removed])
        await expect(titlesOnB).not.toContainText([removed])
        await sameSongs()

        // A cannot request the songs of a radio: B, which started it, shows why it did not start.
        await a.route('**/api/v1/me/radio/next*', (route) => route.fulfill({ status: 500 }))
        await b.goto('/')
        await expect(part(b, 'btn-devices')).toHaveAttribute('data-state', 'remote')
        const radioOnB = part(b, 'radio-personal')
        await radioOnB.locator("[data-item='start-radio']").click()
        await expect(radioOnB).toHaveAttribute('data-state', 'error', { timeout: 15_000 })
        await expect(radioOnB.locator("[data-part='radio-status']")).toHaveText(
            'The radio could not start. Try again.',
        )
    })
})
