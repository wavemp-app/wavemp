import { expect, test, type Page, type Route } from './helpers/test'
import { adminHeaders } from './helpers/api'

// The settings of services: the keys of the server on Administration > Services and the tests of
// the scrobbling connections of a profile. No test sends a key to a service: the answers of WaveMP
// to saving and testing are simulated in the browser, so the server contacts no service and stores
// nothing. The API tests cover saving and testing with simulated services.
test.use({ locale: 'en-US' })

interface Field {
    readonly field: string
    readonly isSet: boolean
    readonly maxLength: number
    readonly environmentVariable?: string | null
}

/** An entry of GET /api/v1/service-keys, as far as the tests read it. */
interface ServiceKeyEntry {
    readonly service: string
    readonly status: string
    readonly fields: readonly Field[]
}

function fanartTv(status: string, isSet: boolean, failure: string | null = null) {
    return {
        service: 'FanartTv',
        status,
        failure,
        source: isSet ? 'Settings' : 'None',
        fields: [{ field: 'ApiKey', isSet, maxLength: 64 }] satisfies Field[],
        testedAt: status === 'Working' || status === 'Failed' ? '2026-11-30T10:00:00Z' : null,
        updatedAt: isSet ? '2026-11-30T09:00:00Z' : null,
    }
}

const lastFm = {
    service: 'LastFm',
    status: 'NotSet',
    failure: null,
    source: 'None',
    fields: [
        {
            field: 'ApiKey',
            isSet: false,
            maxLength: 64,
            environmentVariable: 'LASTFM_API_KEY',
        },
        {
            field: 'SharedSecret',
            isSet: false,
            maxLength: 64,
            environmentVariable: 'LASTFM_SHARED_SECRET',
        },
    ] satisfies Field[],
    testedAt: null,
    updatedAt: null,
}

/** Answers the endpoints of the settings of services in the browser; returns the sent requests. */
async function simulateServiceKeys(page: Page, fanart: object) {
    const sent: { method: string; url: string; body: unknown }[] = []
    let current = fanart
    await page.route('**/api/v1/service-keys', (route) =>
        route.fulfill({ json: { services: [current, lastFm] } }),
    )
    await page.route('**/api/v1/service-keys/FanartTv**', async (route: Route) => {
        const request = route.request()
        sent.push({
            method: request.method(),
            url: request.url(),
            body: request.postDataJSON(),
        })
        if (request.method() === 'PUT') {
            current = fanartTv('NotTested', true)
        } else if (request.url().endsWith('/tests')) {
            current = fanartTv('Failed', true, 'Rejected')
        }
        await route.fulfill({ json: current })
    })
    return sent
}

test('lists the services with their state, an explanation and a guide', async ({ page }) => {
    await simulateServiceKeys(page, fanartTv('NotSet', false))
    await page.goto('/admin/services')

    const view = page.locator("[data-part='view'][data-view='admin-services']")
    await expect(view).toHaveAttribute('data-state', 'ready')
    await expect(
        page.locator("[data-part='admin-nav-item'][data-item='admin-library']"),
    ).toHaveAttribute('aria-current', 'page')
    const items = view.locator("[data-part='service-item']")
    await expect(items).toHaveCount(6)
    await expect(items.nth(0)).toHaveAttribute('data-item', 'fanart-tv')
    await expect(items.nth(1)).toHaveAttribute('data-item', 'last-fm')
    // The keys of the lookup of missing genres, not listed by the simulated server either.
    await expect(items.nth(2)).toHaveAttribute('data-item', 'acoustid')
    await expect(items.nth(2)).toHaveAttribute('data-state', 'not-set')
    await expect(items.nth(3)).toHaveAttribute('data-item', 'discogs')
    await expect(items.nth(3).locator("[data-field='api-key'] input")).toBeVisible()
    // Apple Music is not listed by the simulated server and shows as not set.
    await expect(items.nth(4)).toHaveAttribute('data-item', 'apple-music')
    await expect(items.nth(4)).toHaveAttribute('data-state', 'not-set')
    await expect(items.nth(4).locator("[data-part='service-limit']")).toHaveCount(2)
    await expect(items.nth(4).locator("[data-field='private-key'] textarea")).toBeVisible()
    // The OAuth client of Google for YouTube Music, with its quota, testing and address limits.
    await expect(items.nth(5)).toHaveAttribute('data-item', 'youtube')
    await expect(items.nth(5).locator("[data-part='service-limit']")).toHaveCount(3)
    await expect(items.nth(0).locator("[data-part='badge']")).toHaveText('Not set')
    await expect(items.nth(0).locator("[data-field='without']")).toContainText(
        'only Wikimedia Commons',
    )

    const lastFmItem = items.nth(1)
    const guide = lastFmItem.locator("[data-part='disclosure'][data-item='guide']")
    await expect(guide.locator("[data-part='guide-steps']")).toBeHidden()
    await guide.locator("[data-part='disclosure-summary']").click()
    await expect(guide.locator("[data-part='guide-step']")).toHaveCount(5)
    await expect(guide.locator("[data-item='last-fm-create-account']")).toHaveAttribute(
        'href',
        'https://www.last.fm/api/account/create',
    )
    const origin = new URL(page.url()).origin
    await expect(guide.locator("[data-part='guide-value-text']")).toHaveText(
        `${origin}/settings/scrobbling/last-fm`,
    )
})

test('saves a key without showing it again and shows the result of its test', async ({ page }) => {
    const sent = await simulateServiceKeys(page, fanartTv('NotSet', false))
    await page.goto('/admin/services')
    const item = page.locator("[data-part='service-item'][data-item='fanart-tv']")
    await expect(item).toHaveAttribute('data-state', 'not-set')
    await expect(item.locator("button[data-item='test']")).toBeDisabled()

    const key = item.locator("[data-field='api-key'] input")
    await expect(key).toHaveAttribute('type', 'password')
    await key.fill('E2eKey123')
    await item.locator("button[data-item='save']").click()

    await expect(item).toHaveAttribute('data-state', 'not-tested')
    await expect(key).toHaveValue('')
    await expect(key).toHaveAttribute('placeholder', 'Saved')
    await expect(item.locator("[data-field='result']")).toContainText('was saved')
    expect(sent[0]).toMatchObject({
        method: 'PUT',
        body: { apiKey: 'E2eKey123' },
    })

    await item.locator("button[data-item='test']").click()

    await expect(item).toHaveAttribute('data-state', 'failed rejected')
    await expect(item.locator("[data-part='badge']")).toHaveText('Failed')
    await expect(item.locator("[data-field='result']")).toHaveAttribute('data-state', 'error')
    await expect(item.locator("[data-field='result']")).toContainText('did not accept the key')
    expect(sent.map((request) => request.method)).toEqual(['PUT', 'POST'])
})

test('never returns a value and refuses a test without a key', async ({ request }) => {
    const headers = await adminHeaders(request)

    const list = await request.get('/api/v1/service-keys', { headers })
    expect(list.status()).toBe(200)
    const { services }: { services: ServiceKeyEntry[] } = await list.json()
    expect(services.map((service) => service.service).sort()).toEqual([
        'AcoustId',
        'AppleMusic',
        'Discogs',
        'FanartTv',
        'LastFm',
        'YouTube',
    ])
    for (const service of services) {
        // Only what a field is and whether it is set, never its value.
        for (const field of service.fields) {
            for (const name of Object.keys(field)) {
                expect(['environmentVariable', 'field', 'isSet', 'maxLength']).toContain(name)
            }
        }
    }

    const fanart = services.find((service) => service.service === 'FanartTv')
    if (fanart === undefined) {
        throw new Error('GET /api/v1/service-keys lists no entry for FanartTv.')
    }
    test.skip(fanart.status !== 'NotSet', 'The test instance has a key of fanart.tv.')
    const tested = await request.post('/api/v1/service-keys/FanartTv/tests', {
        headers,
    })
    expect(tested.status()).toBe(409)
    expect((await tested.json()).code).toBe('key.not_set')
})

test('links the artist pictures to the services', async ({ page }) => {
    await page.goto('/admin/library')

    const form = page.locator("[data-part='form'][data-item='artist-picture-settings']")
    await expect(form.locator("[data-field='fanart-tv-key']")).toHaveCount(0)
    await form.locator("[data-item='fanart-tv-key-state'] [data-item='open-services']").click()
    await expect(page).toHaveURL(/\/admin\/services$/)
})

test('tests a scrobbling connection of the profile', async ({ page }) => {
    const connected = {
        service: 'ListenBrainz',
        isAvailable: true,
        status: 'Connected',
        accountName: 'e2e-listener',
        queuedScrobbles: 0,
    }
    await page.route('**/api/v1/me/scrobbling', (route) =>
        route.fulfill({
            json: {
                services: [
                    {
                        service: 'LastFm',
                        isAvailable: false,
                        status: 'NotConnected',
                        queuedScrobbles: 0,
                    },
                    connected,
                ],
            },
        }),
    )
    await page.route('**/api/v1/me/scrobbling/ListenBrainz/tests', (route) =>
        route.fulfill({ json: { result: 'Working', service: connected } }),
    )
    await page.goto('/settings')

    const item = page.locator("[data-part='scrobble-item'][data-item='listen-brainz']")
    await expect(item).toHaveAttribute('data-state', 'connected')
    await expect(item.locator("[data-field='enables']")).toContainText('ListenBrainz profile')
    await item.locator("[data-item='guide'] [data-part='disclosure-summary']").click()
    await expect(item.locator("[data-item='listenbrainz-settings']")).toHaveAttribute(
        'href',
        'https://listenbrainz.org/settings/',
    )

    await item.locator("button[data-item='test']").click()

    await expect(item.locator("[data-field='result']")).toHaveText(
        'The connection with ListenBrainz works.',
    )
    const lastFmItem = page.locator("[data-part='scrobble-item'][data-item='last-fm']")
    await expect(lastFmItem.locator("[data-field='unavailable']")).toContainText(
        'Services and keys in the administration',
    )
})

test('fits the page of the services on the screen without scrolling sideways', async ({ page }) => {
    await simulateServiceKeys(page, fanartTv('Working', true))
    await page.goto('/admin/services')
    const guide = page.locator(
        "[data-part='service-item'][data-item='last-fm'] [data-item='guide'] [data-part='disclosure-summary']",
    )
    await guide.click()
    await expect(
        page.locator("[data-part='service-item'][data-item='last-fm'] [data-part='guide-value-text']"),
    ).toBeVisible()

    const overflow = await page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
    expect(overflow).toBeLessThanOrEqual(0)
})
