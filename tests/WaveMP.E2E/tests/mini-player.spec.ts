import { expect, test, type Locator, type Page } from './helpers/test'
import { audioStream, hold, withoutSavedPlayback } from './helpers/player'

// The mini player (compact mode) with the synthetic test media of scripts/generate-media.sh:
// E2E Album holds First Song and Second Song, two seconds each. The compact mode button exists on
// the desktop only. Where the browser has the Document Picture-in-Picture API (Chromium), the
// mini player opens in a floating window; the fallback for other browsers, the compact view in
// the window of the app, is tested by hiding the API from the page.

function appPart(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function miniPart(page: Page, name: string): Locator {
    return page.locator(`[data-part='compact-player'] [data-part='${name}']`)
}

/** Plays E2E Album with repeat, so the songs of two seconds never run out, and pauses it. */
async function playAlbumPaused(page: Page): Promise<void> {
    await page.goto('/library/albums')
    await appPart(page, 'tile')
        .filter({
            has: page.locator("[data-part='tile-title']", {
                hasText: 'E2E Album',
            }),
        })
        .click()
    await expect(appPart(page, 'detail-title')).toHaveText('E2E Album')
    // The audio waits until the album is paused, so the first song of two seconds cannot
    // end before (see hold).
    const releaseStream = await hold(page, audioStream)
    await appPart(page, 'detail-actions').locator("[data-item='play']").click()
    await appPart(page, 'btn-play').click()
    await expect(appPart(page, 'btn-play')).toHaveAttribute('data-state', 'paused')
    releaseStream()
    await expect(appPart(page, 'now-playing-title')).toHaveText('First Song')
    await appPart(page, 'btn-repeat').click()
    await expect(appPart(page, 'btn-repeat')).toHaveAttribute('data-state', 'all')
}

/** The window of the app, which records the clicks on a button of the floating window. */
type RecordingWindow = Window & {
    documentPictureInPicture: { window: Window | null }
    closingClicks?: number
}

/**
 * Clicks a button of the floating window that closes that window, and waits until it is closed.
 *
 * The button closes the window in its click handler, while Playwright still waits for the browser
 * to confirm that it handled the input. When the window is gone before that confirmation arrives
 * (on a busy machine), the click throws "Target page, context or browser has been closed" although
 * it did what the test expects. So the click is not trusted to return: the window of the app, which
 * stays, records every click of the user (a trusted event, not one of a script) on the button, the
 * test waits for the close event of the floating window and then checks that the button was
 * clicked once. Only that error of a closed window is accepted from the click; any other (the
 * button not found, hidden or disabled) fails the test as before.
 */
async function clickClosingButton(page: Page, floating: Page, selector: string): Promise<void> {
    await page.evaluate((button) => {
        const app = window as unknown as RecordingWindow
        app.closingClicks = 0
        app.documentPictureInPicture.window!.document.addEventListener(
            'click',
            (event) => {
                // The element belongs to the floating window, so instanceof Element of the app
                // would not match.
                const target = event.target as Element | null
                if (event.isTrusted && target?.closest?.(button)) {
                    app.closingClicks! += 1
                }
            },
            { capture: true },
        )
    }, selector)

    const closed = floating.waitForEvent('close')
    // Awaited below; a click that fails first must not leave its rejection unhandled.
    closed.catch(() => undefined)
    try {
        await floating.locator(selector).click()
    } catch (error) {
        if (!/Target page, context or browser has been closed/.test(String(error))) {
            throw error
        }
    }

    await closed
    expect(floating.isClosed()).toBe(true)
    expect(
        await page.evaluate(() => (window as unknown as RecordingWindow).closingClicks),
        'trusted clicks on the button',
    ).toBe(1)
}

// The queue, shuffle and repeat start empty and off: the tests of the built-in admin share one
// profile, so the saved playback state of another test must not be taken over.
test.beforeEach(async ({ page }) => {
    await withoutSavedPlayback(page)
})

test.describe('mini player', () => {
    test.beforeEach(({ isMobile }) => {
        test.skip(isMobile, 'The compact mode exists on the desktop only.')
    })

    test.describe('in the window of the app', () => {
        test.beforeEach(async ({ page }) => {
            // Like Firefox and Safari: no floating windows.
            await page.addInitScript(() => {
                delete (window as { documentPictureInPicture?: unknown }).documentPictureInPicture
            })
        })

        test('opens, controls the playback and closes', async ({ page }) => {
            await playAlbumPaused(page)
            const compact = appPart(page, 'btn-compact')
            await expect(compact).toHaveAttribute('aria-pressed', 'false')

            await compact.click()

            // Only the player shows: the app is hidden until the mini player closes.
            const player = page.locator("[data-part='compact-player']")
            await expect(player).toBeVisible()
            await expect(player).toHaveAttribute('data-kind', 'inline')
            await expect(page.locator("[data-part='app']")).toBeHidden()
            await expect(miniPart(page, 'compact-player-title')).toHaveText('First Song')
            await expect(miniPart(page, 'compact-player-artist')).toHaveText('E2E Artist')
            await expect(miniPart(page, 'cover')).toBeVisible()
            await expect(miniPart(page, 'btn-play')).toBeFocused()

            await miniPart(page, 'btn-play').click()
            await expect(player).toHaveAttribute('data-state', /\bplaying\b/)
            await expect(appPart(page, 'transport')).toHaveAttribute('data-state', /\bplaying\b/)

            await miniPart(page, 'btn-play').click()
            await expect(player).toHaveAttribute('data-state', /\bpaused\b/)

            await miniPart(page, 'btn-next').click()
            await expect(miniPart(page, 'compact-player-title')).toHaveText('Second Song')
            await expect(appPart(page, 'now-playing-title')).toHaveText('Second Song')

            await miniPart(page, 'btn-mute').click()
            await expect(miniPart(page, 'btn-mute')).toHaveAttribute('aria-pressed', 'true')
            await expect(appPart(page, 'btn-mute')).toHaveAttribute('aria-pressed', 'true')
            await miniPart(page, 'btn-mute').click()
            await expect(appPart(page, 'btn-mute')).toHaveAttribute('aria-pressed', 'false')

            await miniPart(page, 'btn-compact-close').click()
            await expect(player).toHaveCount(0)
            await expect(page.locator("[data-part='app']")).toBeVisible()
            await expect(compact).toHaveAttribute('aria-pressed', 'false')
            await expect(compact).toBeFocused()
            await expect(appPart(page, 'now-playing-title')).toHaveText('Second Song')
        })

        test('closes with Escape', async ({ page }) => {
            await page.goto('/')
            await appPart(page, 'btn-compact').click()
            const player = page.locator("[data-part='compact-player']")
            await expect(player).toBeVisible()
            await expect(miniPart(page, 'compact-player-title')).toHaveText('Nothing playing')

            await page.keyboard.press('Escape')

            await expect(player).toHaveCount(0)
            await expect(page.locator("[data-part='app']")).toBeVisible()
        })
    })

    test('opens in a floating window that controls the playback', async ({ page, context }) => {
        await playAlbumPaused(page)
        const compact = appPart(page, 'btn-compact')

        const opened = context.waitForEvent('page')
        await compact.click()
        const floating = await opened

        // The window shows the mini player with the theme of the app; the app stays as it is.
        const player = floating.locator("[data-part='compact-player']")
        await expect(player).toHaveAttribute('data-kind', 'window')
        await expect(floating.locator(':root')).toHaveAttribute(
            'data-theme',
            (await page.locator(':root').getAttribute('data-theme')) ?? '',
        )
        await expect(compact).toHaveAttribute('aria-pressed', 'true')
        await expect(page.locator("[data-part='app']")).toBeVisible()
        await expect(page.locator("[data-part='compact-player']")).toHaveCount(0)
        await expect(floating.locator("[data-part='compact-player-title']")).toHaveText(
            'First Song',
        )

        // The music plays in the window of the app.
        await floating.locator("[data-part='btn-play']").click()
        await expect(appPart(page, 'transport')).toHaveAttribute('data-state', /\bplaying\b/)
        await floating.locator("[data-part='btn-play']").click()
        await expect(appPart(page, 'transport')).toHaveAttribute('data-state', /\bpaused\b/)
        await floating.locator("[data-part='btn-next']").click()
        await expect(appPart(page, 'now-playing-title')).toHaveText('Second Song')
        await expect(floating.locator("[data-part='compact-player-title']")).toHaveText(
            'Second Song',
        )

        // The button closes the window it lies in (see clickClosingButton).
        await clickClosingButton(page, floating, "[data-part='btn-compact-close']")
        await expect(compact).toHaveAttribute('aria-pressed', 'false')
    })
    test('opens the menu of the current song in the floating window', async ({ page, context }) => {
        await playAlbumPaused(page)
        const opened = context.waitForEvent('page')
        await appPart(page, 'btn-compact').click()
        const floating = await opened
        await expect(floating.locator("[data-part='compact-player-title']")).toHaveText(
            'First Song',
        )

        // The menu opens in the window it was asked for, with the song of the mini player.
        await floating.locator("[data-part='compact-player-info']").click({ button: 'right' })
        const menu = floating.locator(
            "[data-part='context-menu']:popover-open:not([data-kind='submenu'])",
        )
        await expect(menu).toHaveAttribute('data-place', 'compact-player')
        await expect(menu.locator("[data-item='play-next']")).toBeVisible()
        await expect(menu.locator("[data-item='play']")).toHaveCount(0)
        await floating.keyboard.press('Escape')
        await expect(menu).toHaveCount(0)

        await clickClosingButton(page, floating, "[data-part='btn-compact-close']")
        await expect(appPart(page, 'btn-compact')).toHaveAttribute('aria-pressed', 'false')
    })
})
