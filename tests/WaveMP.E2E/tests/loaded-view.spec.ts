import { expect, test } from './helpers/test'
import { expectLoadedView, watchViewLoads } from './helpers/loadedView'

// The wait for a loaded view before a kept screenshot (helpers/loadedView.ts) on a page that the
// service worker of the app controls. Chromium records no resource timing entry for some of the
// icons that the service worker answers from its cache (#363); the view still counts as loaded.

test('counts the icons the service worker answers as loaded', async ({ page }) => {
    // The service worker installs on the first load and takes over the page.
    await page.goto('/')
    await page.waitForFunction(() => navigator.serviceWorker.controller !== null)

    let fromServiceWorker = 0
    page.on('requestfinished', async (request) => {
        const response = await request.response()
        if (new URL(request.url()).pathname.startsWith('/icons/') && response?.fromServiceWorker()) {
            fromServiceWorker++
        }
    })
    await watchViewLoads(page)
    await page.goto('/admin/review')

    await expectLoadedView(
        page,
        {
            content: [
                {
                    name: 'sections of the review inbox',
                    locator: page.locator("[data-part='app'] [data-part='section']"),
                },
            ],
        },
        'review inbox under the service worker',
    )
    expect(fromServiceWorker).toBeGreaterThan(0)
})
