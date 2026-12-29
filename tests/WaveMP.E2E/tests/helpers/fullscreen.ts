import { expect, type Locator, type Page } from '@playwright/test'

// The full screen of the video (video-stage) and of the visualization (visualization): the one of
// the browser (data-fullscreen="api") or the own one of the app (own). In full screen their
// controls (fullscreen-controls) show for a few seconds after a tap or a movement of the mouse and
// hide again; hidden, a tap goes through them to the picture.

/** The controls of the full screen of a video-stage or visualization. */
export function fullscreenControls(container: Locator): Locator {
    return container.locator("[data-part='fullscreen-controls']")
}

/** The data-part of the element the browser shows in its full screen; null without one. */
export function browserFullscreenElement(page: Page): Promise<string | null> {
    return page.evaluate(() => document.fullscreenElement?.getAttribute('data-part') ?? null)
}

/** Shows the controls of the full screen with a tap (touch) or a movement of the mouse. */
export async function revealFullscreenControls(
    page: Page,
    container: Locator,
    touch = false,
): Promise<void> {
    const box = await container.boundingBox()
    expect(box).not.toBeNull()
    const x = box!.x + box!.width / 2
    const y = box!.y + box!.height / 2
    if (touch) {
        await page.touchscreen.tap(x, y)
    } else {
        await page.mouse.move(x, y)
        await page.mouse.move(x + 10, y + 10)
    }
    await expect(fullscreenControls(container)).toHaveAttribute('data-state', 'shown')
}

/**
 * Leaves the full screen with the close button of its controls, shown first. Afterwards the
 * container is out of full screen, or gone where the full-screen player removes it.
 */
export async function leaveFullscreen(
    page: Page,
    container: Locator,
    touch = false,
): Promise<void> {
    await revealFullscreenControls(page, container, touch)
    // The button is tapped in one step in the page, while the controls show: a click of Playwright
    // first waits for frames of the page until the button stands still, which takes longer than the
    // controls stay where the page draws slowly (a video or a visualization drawn in software).
    // It still has to be what a tap at its middle hits, not the picture below it.
    const hit = await fullscreenControls(container)
        .locator("[data-part='btn-fullscreen-close']")
        .evaluate((button: HTMLElement) => {
            const box = button.getBoundingClientRect()
            const target = document.elementFromPoint(box.x + box.width / 2, box.y + box.height / 2)
            if (!button.contains(target)) {
                return target?.getAttribute('data-part') ?? target?.tagName ?? null
            }
            button.click()
            return 'btn-fullscreen-close'
        })
    expect(hit, 'what a tap on the close button hits').toBe('btn-fullscreen-close')
    await expect(container.and(container.page().locator('[data-fullscreen]'))).toHaveCount(0)
    await expect.poll(() => browserFullscreenElement(page)).toBeNull()
}
