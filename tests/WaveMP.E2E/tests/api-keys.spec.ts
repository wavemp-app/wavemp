import { expect, test, type APIRequestContext, type Page } from './helpers/test'
import { createUser, deleteUser, uniqueSuffix, type TestUser } from './helpers/api'
import { homeUrl, profileTile } from './helpers/navigation'
import { adminStorageState, emptyStorageState } from './helpers/storage'

// Personal API keys: a profile creates a key on the settings page, a tool uses it with the header
// X-API-Key within its permissions, and the profile or the admin revokes it again. The test
// changes the keys of its own profile, so it starts without the shared admin session.
test.use({ storageState: emptyStorageState, locale: 'en-US' })

let user: TestUser

test.beforeEach(async ({ request }) => {
    user = await createUser(request, `Kai ${uniqueSuffix()} Keys`)
})

test.afterEach(async ({ request }) => {
    await deleteUser(request, user.id)
})

async function selectProfile(page: Page): Promise<void> {
    await page.goto('/profiles')
    await profileTile(page, user.name).click()
    await expect(page).toHaveURL(homeUrl)
}

/** Status of a request of a tool with the key. */
async function statusWithKey(
    request: APIRequestContext,
    key: string,
    method: 'GET' | 'POST',
    path: string,
): Promise<number> {
    const response = await request.fetch(path, {
        method,
        headers: { 'X-API-Key': key },
        data: method === 'POST' ? { name: 'From a tool' } : undefined,
    })
    return response.status()
}

/** Creates a key on the settings page and returns it as the page shows it once. */
async function createKey(page: Page, name: string, controlPlayback: boolean): Promise<string> {
    const section = page.locator("[data-part='section'][data-item='api-keys']")
    await section.locator("button[data-item='create-api-key']").click()
    const dialog = page.locator("dialog[data-item='create-api-key'][open]")
    await expect(dialog.locator("[data-part='dialog-title']")).toHaveText('New API key')
    await expect(dialog.locator("[data-field^='api-key-permission-']")).toHaveCount(3)
    await expect(
        dialog.locator("[data-field='api-key-permission-read-library'] input"),
    ).toBeChecked()
    await dialog.locator("[data-field='api-key-name'] input").fill(name)
    if (controlPlayback) {
        await dialog.locator("[data-field='api-key-permission-control-playback'] input").check()
    }
    await dialog.locator("[data-item='confirm-create-api-key']").click()
    await expect(dialog).toHaveCount(0)

    const shown = section.locator("[data-field='api-key-secret'] [data-part='stat-value']")
    await expect(shown).toHaveText(/^wmp_[A-Za-z0-9]{40}$/)
    await expect(section.locator("[data-item='api-key-once']")).toContainText(
        'only shown this once',
    )
    return (await shown.textContent())!.trim()
}

test('creates a key that tools use within its permissions and revokes it', async ({
    page,
    request,
}) => {
    await selectProfile(page)
    await page.goto('/settings')

    const section = page.locator("[data-part='section'][data-item='api-keys']")
    await expect(section.locator("[data-part='section-title']")).toHaveText('API keys')
    await expect(section.locator("[data-part='empty-state']")).toHaveText(
        'This profile has no API keys yet.',
    )

    const key = await createKey(page, 'Home Assistant', true)
    const item = section.locator("[data-part='api-key-item']")
    await expect(item).toHaveCount(1)
    await expect(item.locator("[data-part='api-key-name']")).toHaveText('Home Assistant')
    await expect(item.locator("[data-field='api-key-prefix']")).toHaveText(
        `Starts with ${key.slice(0, 12)}`,
    )
    await expect(item.locator("[data-part='badge']")).toHaveText([
        'Read the library',
        'Control playback',
    ])
    await expect(item.locator("[data-field='api-key-last-used']")).toHaveText('Never used')

    expect(await statusWithKey(request, key, 'GET', '/api/v1/tracks')).toBe(200)
    expect(await statusWithKey(request, key, 'GET', '/api/v1/me/playback-state')).not.toBe(403)
    expect(await statusWithKey(request, key, 'POST', '/api/v1/me/playlists')).toBe(403)
    expect(await statusWithKey(request, key, 'GET', '/api/v1/me/api-keys')).toBe(403)

    // Hide key removes the key from the page at once, with its buttons.
    await section.locator("button[data-item='hide-api-key']").click()
    await expect(section.locator("[data-field='api-key-secret']")).toHaveCount(0)
    await expect(section.locator("button[data-item='copy-api-key']")).toHaveCount(0)
    await expect(section.locator("button[data-item='hide-api-key']")).toHaveCount(0)

    // After a reload the key is gone from the page for good; its last use shows.
    await page.reload()
    await expect(section.locator("[data-field='api-key-secret']")).toHaveCount(0)
    await expect(item.locator("[data-field='api-key-last-used']")).toContainText('Last used')

    await item.locator("[data-item='revoke-api-key']").click()
    const dialog = page.locator("dialog[data-item='revoke-api-key'][open]")
    await expect(dialog).toContainText('Home Assistant')
    await dialog.locator("[data-item='confirm-revoke-api-key']").click()
    await expect(section.locator("[data-part='alert']")).toContainText('was revoked')
    await expect(item).toHaveCount(0)
    expect(await statusWithKey(request, key, 'GET', '/api/v1/tracks')).toBe(401)
})

test('lets the admin see and revoke the keys of all profiles', async ({
    page,
    browser,
    request,
}) => {
    await selectProfile(page)
    await page.goto('/settings')
    const key = await createKey(page, 'n8n', false)

    const context = await browser.newContext({
        storageState: adminStorageState,
    })
    try {
        const admin = await context.newPage()
        await admin.goto('/admin/users')

        const section = admin.locator("[data-part='section'][data-item='api-keys']")
        await expect(section.locator("[data-part='section-title']")).toHaveText('API keys')
        const item = section.locator("[data-part='api-key-item']").filter({
            has: admin.locator("[data-field='api-key-profile']", {
                hasText: user.name,
            }),
        })
        await expect(item).toHaveCount(1)
        await expect(item.locator("[data-part='api-key-name']")).toHaveText('n8n')
        await expect(item.locator("[data-part='badge']")).toHaveText(['Read the library'])

        await item.locator("[data-item='revoke-api-key']").click()
        await admin
            .locator(
                "dialog[data-item='revoke-api-key'][open] [data-item='confirm-revoke-api-key']",
            )
            .click()
        await expect(section.locator("[data-part='alert']")).toHaveText(
            `The API key "n8n" of ${user.name} was revoked.`,
        )
        await expect(item).toHaveCount(0)
        expect(await statusWithKey(request, key, 'GET', '/api/v1/tracks')).toBe(401)
    } finally {
        await context.close()
    }
})
