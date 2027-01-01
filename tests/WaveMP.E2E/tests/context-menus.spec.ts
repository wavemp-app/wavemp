import { expect, test, type Locator, type Page } from './helpers/test'
import { withoutSavedPlayback } from './helpers/player'

// The context menus with the synthetic test media of scripts/generate-media.sh: right click and
// keyboard on the desktop, the multi-selection of songs, and the button "More options" on a phone.
// Nothing is changed in the library.

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function openMenu(page: Page): Locator {
    return page.locator("[data-part='context-menu']:popover-open:not([data-kind='submenu'])")
}

function menuEntry(page: Page, item: string): Locator {
    return page.locator(`[data-part='context-menu'] [data-item='${item}']`)
}

/** Songs that can be played (video-only songs cannot be queued). */
function playableRows(page: Page): Locator {
    return page.locator("[data-part='app'] [data-part='list-row']:not([data-state~='video-only'])")
}

// The queue, shuffle and repeat start empty and off: the tests of the built-in admin share one
// profile, so the saved playback state of another test must not be taken over.
test.beforeEach(async ({ page }) => {
    await withoutSavedPlayback(page)
})

test.describe('on the desktop', () => {
    test.beforeEach(({}, testInfo) => {
        test.skip(testInfo.project.name !== 'chromium', 'Right click and keyboard of the desktop')
    })

    test('opens the menu of an album with a right click and leads to its artist', async ({
        page,
    }) => {
        await page.goto('/library/albums')
        const tile = part(page, 'tile-item').filter({ hasText: 'E2E Album' }).first()
        // On the desktop "More options" shows while the pointer is on the tile.
        await page.mouse.move(0, 0)
        await expect(tile.locator("[data-part='btn-item-menu']")).toBeHidden()
        await tile.hover()
        await expect(tile.locator("[data-part='btn-item-menu']")).toBeVisible()
        await tile.click({ button: 'right' })

        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Album actions')
        const items = openMenu(page).locator(":scope > [data-part='menu-item']")
        await expect
            .poll(() =>
                items.evaluateAll((elements) => elements.map((element) => element.dataset.item)),
            )
            .toEqual([
                'play',
                'shuffle',
                'start-radio',
                'add-to-queue',
                'add-to-playlist',
                'favorite',
                'add-to-own-album',
                'artist',
                'search-on',
            ])
        await expect(openMenu(page)).toHaveAttribute('data-target', 'album')

        await menuEntry(page, 'artist').click()
        await expect(page).toHaveURL(/\/library\/artists\/[0-9a-f-]+$/)
        await expect(openMenu(page)).toHaveCount(0)
    })

    test('opens the menu of a song with the keyboard and moves through it with the arrow keys', async ({
        page,
    }) => {
        await page.goto('/library/songs')
        const row = playableRows(page).first()
        await row.click()
        await row.press('Shift+F10')

        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Song actions')
        await expect(menuEntry(page, 'play')).toBeFocused()
        await page.keyboard.press('ArrowDown')
        await expect(menuEntry(page, 'play-next')).toBeFocused()

        await page.keyboard.press('Escape')
        await expect(openMenu(page)).toHaveCount(0)
        await expect(row).toBeFocused()

        await row.press('ContextMenu')
        await expect(menuEntry(page, 'play')).toBeFocused()
        // Typing the first letter moves to the entry.
        await page.keyboard.press('r')
        const rate = menuEntry(page, 'rate')
        await expect(rate).toBeFocused()
        await expect(rate).toHaveAttribute('aria-haspopup', 'menu')

        await page.keyboard.press('ArrowRight')
        await expect(rate).toHaveAttribute('aria-expanded', 'true')
        const submenu = page.locator("[data-part='context-menu'][data-kind='submenu']")
        await expect(submenu).toBeVisible()
        await expect(submenu.locator("[role='menuitemradio']")).toHaveCount(6)
        await expect(submenu.locator("[role='menuitemradio']:focus")).toHaveCount(1)

        await page.keyboard.press('ArrowLeft')
        await expect(rate).toHaveAttribute('aria-expanded', 'false')
        await expect(rate).toBeFocused()

        await page.keyboard.press('Escape')
        await expect(openMenu(page)).toHaveCount(0)
    })

    test('keeps a menu taller than the window inside it and scrolls to its last entry', async ({ page }) => {
        // The menu of a song is about 470 pixels high in the default theme: it does not fit here.
        await page.setViewportSize({ width: 1024, height: 400 })
        await page.goto('/library/songs')
        const row = playableRows(page).first()
        await row.click()
        await row.press('Shift+F10')
        const menu = openMenu(page)
        await expect(menu).toHaveAttribute('aria-label', 'Song actions')

        const box = await menu.evaluate(async (element) => {
            await Promise.all(element.getAnimations().map((animation) => animation.finished))
            const rect = element.getBoundingClientRect()
            return { top: rect.top, bottom: rect.bottom, height: window.innerHeight }
        })
        expect(box.top, 'top of the menu').toBeGreaterThanOrEqual(0)
        expect(box.bottom, 'bottom of the menu').toBeLessThanOrEqual(box.height)

        await page.keyboard.press('End')
        const last = menuEntry(page, 'delete-song')
        await expect(last).toBeFocused()
        await expect(last).toBeInViewport({ ratio: 1 })
        await page.keyboard.press('Escape')
        await expect(menu).toHaveCount(0)
    })

    test('keeps the submenu open when the mouse clicks the entry that opened it', async ({ page }) => {
        await page.goto('/library/songs')
        await playableRows(page).first().click({ button: 'right' })
        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Song actions')

        // The mouse opens the submenu on its way to the entry; the clicks that follow keep it open.
        const rate = menuEntry(page, 'rate')
        const submenu = page.locator("[data-part='context-menu'][data-kind='submenu']")
        await rate.hover()
        await expect(rate).toHaveAttribute('aria-expanded', 'true')
        for (let click = 1; click <= 2; click++) {
            await rate.click()
            await expect(rate, `submenu after click ${click}`).toHaveAttribute('aria-expanded', 'true')
            // Moving on into the submenu needs it to stay open after the click as well.
            await submenu.locator("[role='menuitemradio']").first().hover()
            await expect(submenu).toBeVisible()
        }

        await page.keyboard.press('Escape')
        await page.keyboard.press('Escape')
        await expect(openMenu(page)).toHaveCount(0)
    })

    test('selects several songs with Ctrl and Shift and queues them all from the menu', async ({
        page,
    }) => {
        await page.goto('/library/songs')
        const rows = part(page, 'list-row')
        await expect(rows.nth(2)).toBeVisible()
        const selected = page.locator(
            "[data-part='app'] [data-part='list-row'][aria-selected='true']",
        )

        await rows.first().click()
        await rows.nth(2).click({ modifiers: ['Shift'] })
        await expect(selected).toHaveCount(3)
        await rows.nth(1).click({ modifiers: ['ControlOrMeta'] })
        await expect(rows.nth(1)).toHaveAttribute('aria-selected', 'false')
        await rows.nth(1).click({ modifiers: ['ControlOrMeta'] })
        await expect(selected).toHaveCount(3)

        // Songs with a video only cannot be queued.
        const playable = await selected.evaluateAll(
            (elements) =>
                elements.filter((element) => !element.dataset.state?.includes('video-only')).length,
        )
        expect(playable).toBeGreaterThan(1)

        await rows.first().click({ button: 'right' })
        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Actions for 3 songs')
        await expect(menuEntry(page, 'details')).toBeDisabled()
        await menuEntry(page, 'add-to-queue').click()
        await expect(selected).toHaveCount(3)

        await page
            .locator("[data-part='app'] a[href='/now-playing']")
            .filter({ visible: true })
            .click()
        await expect(part(page, 'queue-item')).toHaveCount(playable)

        // The menu of the song of a queue entry moves the last one up.
        const titles = part(page, 'queue-item').locator("[data-part='queue-item-title']")
        const lastTitle = (await titles.last().textContent()) ?? ''
        await part(page, 'queue-item').last().click({ button: 'right' })
        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Song actions')
        await expect(openMenu(page)).toHaveAttribute('data-place', 'queue')
        await menuEntry(page, 'move-up').click()
        await expect(titles.nth(playable - 2)).toHaveText(lastTitle)
    })
})

test.describe('on a phone', () => {
    test.beforeEach(({}, testInfo) => {
        test.skip(testInfo.project.name !== 'mobile', 'The button "More options" of touch screens')
    })

    test('opens the menu of a song with the button "More options"', async ({ page }) => {
        await page.goto('/library/songs')
        const row = playableRows(page).first()
        const button = row.locator("[data-part='btn-item-menu']")
        await expect(button).toBeVisible()

        await button.tap()
        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Song actions')
        await expect(menuEntry(page, 'play')).toBeEnabled()
        await page.keyboard.press('Escape')
        await expect(openMenu(page)).toHaveCount(0)
    })

    test('opens a submenu with a tap and closes it with the next one', async ({ page }) => {
        await page.goto('/library/songs')
        await playableRows(page).first().locator("[data-part='btn-item-menu']").tap()
        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Song actions')

        const rate = menuEntry(page, 'rate')
        const submenu = page.locator("[data-part='context-menu'][data-kind='submenu']")
        await rate.tap()
        await expect(rate).toHaveAttribute('aria-expanded', 'true')
        await expect(submenu).toBeVisible()
        await rate.tap()
        await expect(rate).toHaveAttribute('aria-expanded', 'false')
        await expect(submenu).toBeHidden()
    })

    test('opens the menu of an album tile with the button "More options"', async ({ page }) => {
        await page.goto('/library/albums')
        const tile = part(page, 'tile-item').filter({ hasText: 'E2E Album' }).first()
        await tile.locator("[data-part='btn-item-menu']").tap()

        await expect(openMenu(page)).toHaveAttribute('aria-label', 'Album actions')
        await expect(page).toHaveURL(/\/library\/albums$/)
    })
})
