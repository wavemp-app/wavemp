import type { APIRequestContext, APIResponse } from '@playwright/test'

// What the tests leave on the server when a run is killed (a stopped workflow, a reboot, Ctrl+C):
// the fixture cleanup (helpers/test.ts) and the hooks after a test then never run. Every profile,
// playlist, smart playlist and own album the tests create carries the name prefix testDataPrefix,
// so removeLeftovers finds them before the next run starts (helpers/instance.ts) and that run never
// depends on what an earlier one left behind.

/** The start of the name of every profile, playlist, smart playlist and own album of the tests. */
export const testDataPrefix = 'E2E '

/** The name with testDataPrefix in front, once. */
export function testDataName(name: string): string {
    return name.startsWith(testDataPrefix) ? name : `${testDataPrefix}${name}`
}

/** Whether a name is one the tests gave (testDataName). */
export function isTestData(name: string | null | undefined): boolean {
    return name?.startsWith(testDataPrefix) ?? false
}

/** How long a leftover organize run may still take before removeLeftovers gives up. */
const settleTimeout = 120_000

interface Page<T> {
    readonly items: T[]
    readonly total: number
}

/**
 * An organize run of the media files (GET /api/v1/organize/operations): the run of an own album
 * (OwnAlbum), its undo (Undo, with the title of the album) or a run of the whole library (Library).
 */
export interface OrganizeOperation {
    readonly id: string
    readonly kind: string
    readonly status: string
    readonly displayTitle?: string | null
    readonly undoneById?: string | null
    readonly canUndo?: boolean
}

/** The response if it succeeded; otherwise fails with what was asked and the answer. */
async function checked(response: APIResponse, what: string): Promise<APIResponse> {
    if (!response.ok()) {
        throw new Error(`${what}: HTTP ${response.status()} ${await response.text()}`)
    }

    return response
}

/** Token of a new session of the built-in admin profile, without the assertions of a test. */
async function adminHeaders(request: APIRequestContext): Promise<Record<string, string>> {
    const profiles = await checked(
        await request.get('/api/v1/profiles?limit=100'),
        'GET /api/v1/profiles',
    )
    const admin = ((await profiles.json()).items as { id: string; isBuiltIn: boolean }[]).find(
        (profile) => profile.isBuiltIn,
    )
    if (!admin) {
        throw new Error('The instance has no built-in admin profile.')
    }

    const session = await checked(
        await request.post('/api/v1/sessions', { data: { profileId: admin.id } }),
        'POST /api/v1/sessions',
    )
    return { Authorization: `Bearer ${(await session.json()).token}` }
}

/** Every item of a paged list (offset and limit). */
async function allItems<T>(
    request: APIRequestContext,
    path: string,
    headers: Record<string, string>,
): Promise<T[]> {
    const items: T[] = []
    const separator = path.includes('?') ? '&' : '?'
    while (true) {
        const url = `${path}${separator}offset=${items.length}&limit=100`
        const response = await checked(await request.get(url, { headers }), `GET ${url}`)
        const page = (await response.json()) as Page<T>
        items.push(...page.items)
        if (page.items.length === 0 || items.length >= page.total) {
            return items
        }
    }
}

async function remove(
    request: APIRequestContext,
    path: string,
    headers: Record<string, string>,
): Promise<void> {
    const response = await request.delete(path, { headers })
    // Gone already: another cleanup was quicker.
    if (response.status() !== 404) {
        await checked(response, `DELETE ${path}`)
    }
}

/** Waits until an organize run is no longer planned, queued or running and returns it. */
async function settledOperation(
    request: APIRequestContext,
    id: string,
    headers: Record<string, string>,
): Promise<OrganizeOperation> {
    const deadline = Date.now() + settleTimeout
    while (true) {
        const path = `/api/v1/organize/operations/${id}`
        const operation = (await (
            await checked(await request.get(path, { headers }), `GET ${path}`)
        ).json()) as OrganizeOperation
        if (!/^(Planning|Queued|Running)$/.test(operation.status)) {
            return operation
        }
        if (Date.now() >= deadline) {
            throw new Error(`The organize run ${id} is still ${operation.status}.`)
        }

        await new Promise((resolve) => setTimeout(resolve, 500))
    }
}

/**
 * Puts the media back that the own albums of the tests moved and removes these albums: waits for
 * their organize runs that still go on, discards their open previews, undoes every run that moved
 * files and was not undone (newest first) and deletes the own albums. `owns` chooses the albums by
 * their title, by default every title of the tests (isTestData).
 */
export async function removeOwnAlbums(
    request: APIRequestContext,
    owns: (title: string | null | undefined) => boolean = isTestData,
): Promise<void> {
    const headers = await adminHeaders(request)
    // The runs of the own albums and their undos, never one of the whole library.
    const operations = async () =>
        (await allItems<OrganizeOperation>(request, '/api/v1/organize/operations', headers)).filter(
            (operation) => operation.kind !== 'Library',
        )

    for (const operation of await operations()) {
        if (owns(operation.displayTitle) && /^(Planning|Queued|Running)$/.test(operation.status)) {
            await settledOperation(request, operation.id, headers)
        }
    }
    for (const operation of await operations()) {
        if (!owns(operation.displayTitle)) {
            continue
        }
        if (operation.status === 'Previewed') {
            await remove(request, `/api/v1/organize/operations/${operation.id}`, headers)
            continue
        }
        if (operation.kind !== 'OwnAlbum' || operation.undoneById || !operation.canUndo) {
            continue
        }

        const preview = await checked(
            await request.post(`/api/v1/organize/undo/${operation.id}`, { headers }),
            `POST /api/v1/organize/undo/${operation.id}`,
        )
        const undo = (await preview.json()) as OrganizeOperation
        await checked(
            await request.post('/api/v1/organize/apply', {
                data: { operationId: undo.id, skipConflicts: true },
                headers,
            }),
            'POST /api/v1/organize/apply',
        )
        const undone = await settledOperation(request, undo.id, headers)
        if (undone.status !== 'Completed') {
            throw new Error(`Undoing the organize run ${operation.id} ended as ${undone.status}.`)
        }
    }

    const albums = await allItems<{ id: string; title: string }>(
        request,
        '/api/v1/own-albums',
        headers,
    )
    for (const album of albums.filter((item) => owns(item.title))) {
        await remove(request, `/api/v1/own-albums/${album.id}`, headers)
    }
}

/**
 * Removes what earlier runs of the tests left on the server: the media their own albums moved and
 * these albums (removeOwnAlbums), their profiles with everything of them (playlists, favorites,
 * keys, devices ...) and the playlists and smart playlists they gave the built-in admin. Only names
 * with testDataPrefix count, so nothing else on the instance is touched. A run of the tests next
 * to another one against the same instance would lose its data, so only one runs at a time.
 */
export async function removeLeftovers(request: APIRequestContext): Promise<void> {
    await removeOwnAlbums(request)

    const headers = await adminHeaders(request)
    const users = await allItems<{ id: string; name: string; isBuiltIn: boolean }>(
        request,
        '/api/v1/users',
        headers,
    )
    for (const user of users.filter((item) => !item.isBuiltIn && isTestData(item.name))) {
        await remove(request, `/api/v1/users/${user.id}`, headers)
    }

    const query = `q=${encodeURIComponent(testDataPrefix.trim())}`
    for (const kind of ['playlists', 'smart-playlists'] as const) {
        const lists = await allItems<{ id: string; name: string }>(
            request,
            `/api/v1/me/${kind}?${query}`,
            headers,
        )
        for (const list of lists.filter((item) => isTestData(item.name))) {
            await remove(request, `/api/v1/me/${kind}/${list.id}`, headers)
        }
    }
}
