import { expect, test, type APIRequestContext, type Locator, type Page } from './helpers/test'
import { adminHeaders, findTrackId, uniqueSuffix } from './helpers/api'
import { testDataName } from './helpers/leftovers'
import { withoutSavedPlayback } from './helpers/player'

// "Search on ..." (WMP-290) with the synthetic test media of scripts/generate-media.sh: the
// submenu of a song and of a wanted song with the links the server builds, and the settings of the
// services on the library page of the administration. The settings are global, so the tests of
// this file run one after another and put the default services back.

interface SearchLink {
    readonly service: string
    readonly name?: string | null
    readonly url: string
}

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`)
}

function openMenu(page: Page): Locator {
    return page.locator("[data-part='context-menu']:popover-open:not([data-kind='submenu'])")
}

function submenu(page: Page): Locator {
    return page.locator("[data-part='context-menu'][data-kind='submenu']:popover-open")
}

async function searchLinks(request: APIRequestContext, path: string): Promise<SearchLink[]> {
    const response = await request.get(`/api/v1/${path}/search-links`, {
        headers: await adminHeaders(request),
    })
    expect(response.status(), await response.text()).toBe(200)
    return ((await response.json()) as { links: SearchLink[] }).links
}

async function resetServices(request: APIRequestContext): Promise<void> {
    const response = await request.patch('/api/v1/settings/search-services', {
        headers: await adminHeaders(request),
        data: { services: [] },
    })
    expect(response.status(), await response.text()).toBe(200)
}

/** Opens "Search on" of the open menu and checks that its links are those of the server. */
async function expectSearchLinks(page: Page, links: readonly SearchLink[]): Promise<Locator> {
    // The mouse over the entry opens its submenu (a click would close it again).
    await openMenu(page).locator(":scope > [data-item='search-on']").hover()
    const entries = submenu(page).locator("[data-part='menu-item']")
    await expect
        .poll(() =>
            entries.evaluateAll((elements) =>
                elements.map((element) => element.getAttribute('href')),
            ),
        )
        .toEqual(links.map((link) => link.url))
    await expect(entries.first()).toHaveAttribute('target', '_blank')
    await expect(entries.first()).toHaveAttribute('rel', 'noopener noreferrer')
    await expect(entries.first()).toHaveAttribute('role', 'menuitem')
    return entries
}

test.describe.configure({ mode: 'serial' })

test.beforeEach(async ({ page, request }, testInfo) => {
    test.skip(testInfo.project.name !== 'chromium', 'Right click and the forms of the desktop')
    await withoutSavedPlayback(page)
    await resetServices(request)
})

test.afterEach(async ({ request }, testInfo) => {
    if (testInfo.project.name === 'chromium') {
        await resetServices(request)
    }
})

test('opens the search of a song on a service in a new tab', async ({ page, context, request }) => {
    const links = await searchLinks(request, `tracks/${await findTrackId(request, 'Second Song')}`)
    expect(links.map((link) => link.service)).toEqual([
        'YouTube',
        'YouTubeMusic',
        'AppleMusic',
        'AmazonMusic',
        'Spotify',
        'Deezer',
        'Tidal',
        'Qobuz',
        'Bandcamp',
        'MusicBrainz',
        'Discogs',
    ])
    expect(links[0]!.url).toBe(
        'https://www.youtube.com/results?search_query=E2E%20Artist%20Second%20Song',
    )
    // The tests do not reach the services: the new tab gets a page of its own.
    await context.route('https://www.youtube.com/**', (route) =>
        route.fulfill({ contentType: 'text/html', body: '<title>Search</title>' }),
    )

    await page.goto('/library/songs')
    const row = part(page, 'list-row').filter({ hasText: 'Second Song' }).first()
    await row.click({ button: 'right' })
    const entries = await expectSearchLinks(page, links)
    await expect(entries.first()).toHaveText('YouTube')
    await expect(entries.nth(10)).toHaveText('Discogs')

    const popup = page.waitForEvent('popup')
    await entries.first().click()
    expect((await popup).url()).toBe(links[0]!.url)
    await expect(openMenu(page)).toHaveCount(0)
    await expect(page).toHaveURL(/\/library\/songs$/)
})

test('searches a wanted song from the menu of the wanted songs', async ({
    page,
    request,
    cleanup,
}) => {
    const suffix = uniqueSuffix()
    const headers = await adminHeaders(request)
    const name = testDataName(`Search Wanted ${suffix}`)
    const imported = await request.post('/api/v1/me/playlist-imports', {
        headers,
        data: { playlists: [{ name, songs: [{ title: `Wish ${suffix}`, artists: ['AC/DC'] }] }] },
    })
    expect(imported.ok(), await imported.text()).toBe(true)
    cleanup(async () => {
        const lists = await request.get(
            `/api/v1/me/playlists?limit=100&q=${encodeURIComponent(name)}`,
            { headers },
        )
        for (const playlist of (await lists.json()).items as { id: string; name: string }[]) {
            if (playlist.name === name) {
                await request.delete(`/api/v1/me/playlists/${playlist.id}`, { headers })
            }
        }
    })

    await page.goto('/admin/wanted')
    const searched = page.waitForResponse(
        (response) =>
            new URL(response.url()).pathname === '/api/v1/wanted-tracks' &&
            new URL(response.url()).searchParams.get('q') === suffix,
    )
    await part(page, 'wanted-filters').locator("input[type='search']").fill(suffix)
    const wanted = ((await (await searched).json()).items as { id: string }[])[0]!
    const links = await searchLinks(request, `wanted-tracks/${wanted.id}`)
    // In the path of an address a slash of the terms would be a folder: Spotify gets a space.
    expect(links.find((link) => link.service === 'Spotify')?.url).toBe(
        `https://open.spotify.com/search/AC%20DC%20Wish%20${suffix}`,
    )

    const item = part(page, 'wanted-item').first()
    await item.locator("[data-part='wanted-title']").click({ button: 'right' })
    await expect(openMenu(page)).toHaveAttribute('data-target', 'wanted-track')
    await expect(openMenu(page)).toHaveAttribute('aria-label', /wanted song/i)
    await expect(openMenu(page).locator(":scope > [data-part='menu-item']")).toHaveCount(1)
    await expectSearchLinks(page, links)
    await page.keyboard.press('Escape')
    await page.keyboard.press('Escape')
    await expect(openMenu(page)).toHaveCount(0)

    // "More options" of the wanted song opens the same menu.
    await item.locator("[data-part='wanted-actions'] [data-part='btn-item-menu']").click()
    await expect(openMenu(page)).toHaveAttribute('data-target', 'wanted-track')
})

test('hides, orders and adds services in the administration', async ({ page, request }) => {
    const trackId = await findTrackId(request, 'Second Song')
    await page.goto('/admin/library')
    const form = part(page, 'form').and(page.locator("[data-item='search-service-settings']"))
    const item = (token: string) =>
        form.locator(`[data-part='search-service-item'][data-item='${token}']`)
    await expect(item('youtube')).toHaveAttribute('data-state', 'shown')

    await item('youtube').locator("[data-field='shown'] input").uncheck()
    await expect(item('youtube')).toHaveAttribute('data-state', 'hidden')
    await item('spotify').locator("[data-item='move-up']").click()
    await item('spotify').locator("[data-item='move-up']").click()
    await form.locator("[data-item='add-search-service']").click()
    const custom = item('custom-1')
    await expect(custom.locator("[data-field='name'] input")).toBeFocused()
    await custom.locator("[data-field='name'] input").fill('Record shop')
    await custom.locator("[data-field='url-template'] input").fill('https://shop.example/search')
    await form.getByRole('button', { name: 'Save services' }).click()

    await expect(custom).toHaveAttribute('data-state', /invalid/)
    await expect(
        custom.locator("[data-field='url-template'] [data-part='field-error']"),
    ).toHaveText('The address needs the placeholder {query}.')
    await custom
        .locator("[data-field='url-template'] input")
        .fill('https://shop.example/search?q={query}')
    await form.getByRole('button', { name: 'Save services' }).click()
    await expect(form.locator("[data-part='alert']")).toHaveText('The services have been saved.')
    await expect(custom).not.toHaveAttribute('data-state', /invalid/)

    const links = await searchLinks(request, `tracks/${trackId}`)
    expect(links.map((link) => link.service).slice(0, 2)).toEqual(['YouTubeMusic', 'Spotify'])
    expect(links.map((link) => link.service)).not.toContain('YouTube')
    expect(links.at(-1)).toEqual({
        service: 'Custom',
        name: 'Record shop',
        url: 'https://shop.example/search?q=E2E%20Artist%20Second%20Song',
    })

    // The menu of a song follows the settings at once.
    await page.goto('/library/songs')
    await part(page, 'list-row')
        .filter({ hasText: 'Second Song' })
        .first()
        .click({ button: 'right' })
    const entries = await expectSearchLinks(page, links)
    await expect(entries.last()).toHaveText('Record shop')

    // After a reload the form shows what was saved.
    await page.goto('/admin/library')
    await expect
        .poll(() =>
            form
                .locator("[data-part='search-service-item']")
                .evaluateAll((elements) =>
                    elements.slice(0, 3).map((element) => element.dataset.item),
                ),
        )
        .toEqual(['youtube', 'youtube-music', 'spotify'])
    await expect(item('youtube')).toHaveAttribute('data-state', 'hidden')
    await expect(item('custom-1').locator("[data-field='name'] input")).toHaveValue('Record shop')
})
