import { expect, type APIRequestContext } from '@playwright/test'
import { testDataName } from './leftovers'

// Test data through the API, independent of the browser state of the tests.

export interface TestUser {
    readonly id: string
    readonly name: string
}

/** A short random text for unique profile names. */
export function uniqueSuffix(): string {
    return Math.random().toString(36).slice(2, 8)
}

/** Token of a new session of the built-in admin profile. */
export async function adminToken(request: APIRequestContext): Promise<string> {
    const profiles = await request.get('/api/v1/profiles?limit=100')
    expect(profiles.status()).toBe(200)
    const admin = ((await profiles.json()).items as { id: string; isBuiltIn: boolean }[]).find(
        (profile) => profile.isBuiltIn,
    )
    expect(admin).toBeDefined()

    const session = await request.post('/api/v1/sessions', { data: { profileId: admin!.id } })
    expect(session.status()).toBe(201)
    return (await session.json()).token
}

function authorization(token: string) {
    return { Authorization: `Bearer ${token}` }
}

/**
 * Creates a profile; role User unless the test needs an admin (e.g. to change its avatar). Its name
 * starts with the prefix of the test data (testDataName), so the next run removes it if a killed
 * run left it behind (helpers/leftovers.ts); the returned name is the one of the profile.
 */
export async function createUser(
    request: APIRequestContext,
    name: string,
    role: 'User' | 'Admin' = 'User',
): Promise<TestUser> {
    return createProfile(request, testDataName(name), role)
}

/**
 * Creates a profile with exactly this name, without the prefix of the test data: for the
 * screenshots, which show the names (screenshots/helpers.ts). Tests use createUser.
 */
export async function createProfile(
    request: APIRequestContext,
    name: string,
    role: 'User' | 'Admin' = 'User',
): Promise<TestUser> {
    const response = await request.post('/api/v1/users', {
        data: { name, role },
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(201)
    const user = await response.json()
    return { id: user.id, name: user.name }
}

export async function findUserByName(
    request: APIRequestContext,
    name: string,
): Promise<TestUser | undefined> {
    const response = await request.get('/api/v1/users?limit=100', {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return ((await response.json()).items as TestUser[]).find((user) => user.name === name)
}

/** Sets the PIN of a profile with a session of the profile itself (PUT /api/v1/me/pin). */
export async function setUserPin(
    request: APIRequestContext,
    userId: string,
    pin: string,
): Promise<void> {
    const session = await request.post('/api/v1/sessions', { data: { profileId: userId } })
    expect(session.status()).toBe(201)
    const response = await request.put('/api/v1/me/pin', {
        data: { pin },
        headers: authorization((await session.json()).token),
    })
    expect(response.status(), await response.text()).toBe(200)
}

/** Deletes a user; a user that is already gone is fine. */
export async function deleteUser(request: APIRequestContext, id: string): Promise<void> {
    const response = await request.delete(`/api/v1/users/${id}`, {
        headers: authorization(await adminToken(request)),
    })
    expect([204, 404]).toContain(response.status())
}

// Scans and library settings

export interface ScanSummary {
    readonly id: string
    readonly status: string
    readonly statistics?: { readonly tracksTotal: number; readonly filesFound: number } | null
}

/** True while a scan is queued or running. */
export async function isScanActive(request: APIRequestContext): Promise<boolean> {
    const response = await request.get('/api/v1/scans/current', {
        headers: authorization(await adminToken(request)),
    })
    expect([200, 404]).toContain(response.status())
    return response.status() === 200
}

/** Waits until no scan is queued or running, e.g. the periodic scan after the start. */
export async function waitForIdleScan(request: APIRequestContext): Promise<void> {
    await expect
        .poll(() => isScanActive(request), { timeout: 120_000, intervals: [500] })
        .toBe(false)
}

/** The newest scan, or undefined if there was none. */
export async function latestScan(request: APIRequestContext): Promise<ScanSummary | undefined> {
    const response = await request.get('/api/v1/scans?limit=1', {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return ((await response.json()).items as ScanSummary[])[0]
}

/** Id of the newest run of a job, or undefined. */
export async function latestJobRunId(
    request: APIRequestContext,
    jobId: string,
): Promise<string | undefined> {
    const response = await request.get(`/api/v1/jobs/${jobId}/runs?limit=1`, {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return ((await response.json()).items as { id: string }[])[0]?.id
}

export async function updateLibrarySettings(
    request: APIRequestContext,
    changes: Record<string, unknown>,
): Promise<void> {
    const response = await request.patch('/api/v1/settings/library', {
        data: changes,
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
}

/** The library settings as the server has them now. */
export async function librarySettings(
    request: APIRequestContext,
): Promise<Record<string, unknown>> {
    const response = await request.get('/api/v1/settings/library', {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return response.json()
}

/** Restores the defaults of the settings the tests of the library page change. */
export async function resetLibrarySettings(request: APIRequestContext): Promise<void> {
    await updateLibrarySettings(request, {
        scanIntervalMinutes: 360,
        subsonicDownloads: false,
        placeholderGenres: defaultPlaceholderGenres,
    })
}

/** The placeholder genres of a new installation: genres that count as no genre. */
export const defaultPlaceholderGenres = ['Music', 'Other', 'Unknown', 'Misc', 'Default', 'None']

// Library

/**
 * Scans the media folder and waits until the scan has finished. A scan that is already running
 * (e.g. the periodic one) counts as well.
 */
export async function scanLibrary(request: APIRequestContext): Promise<void> {
    await waitForIdleScan(request)
    const response = await request.post('/api/v1/scans', {
        headers: authorization(await adminToken(request)),
    })
    expect([202, 409]).toContain(response.status())
    await waitForIdleScan(request)
}

/** Titles of all tracks of the library, in the default order. */
export async function listTrackTitles(request: APIRequestContext): Promise<string[]> {
    const response = await request.get('/api/v1/tracks?limit=100', {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return ((await response.json()).items as { title: string }[]).map((track) => track.title)
}

/** Id of the track with exactly this title. */
export async function findTrackId(request: APIRequestContext, title: string): Promise<string> {
    const response = await request.get(`/api/v1/tracks?q=${encodeURIComponent(title)}&limit=100`, {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    const track = ((await response.json()).items as { id: string; title: string }[]).find(
        (item) => item.title === title,
    )
    expect(track, `The library has no song "${title}".`).toBeDefined()
    return track!.id
}

/** Duration of a track in milliseconds as the library knows it, null when it is unknown. */
export async function trackDurationMilliseconds(
    request: APIRequestContext,
    id: string,
): Promise<number | null> {
    const response = await request.get(`/api/v1/tracks/${id}`, {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return (
        ((await response.json()) as { durationMilliseconds?: number | null })
            .durationMilliseconds ?? null
    )
}

/** Writes metadata into the audio file of a track; null removes a value. */
export async function updateTrackMetadata(
    request: APIRequestContext,
    id: string,
    changes: Record<string, string | number | null>,
): Promise<void> {
    const response = await request.patch(`/api/v1/tracks/${id}/metadata`, {
        data: changes,
        headers: authorization(await adminToken(request)),
    })
    expect(response.status(), await response.text()).toBe(200)
}

/** Id of the album with exactly this title. */
export async function findAlbumId(request: APIRequestContext, title: string): Promise<string> {
    const response = await request.get(`/api/v1/albums?q=${encodeURIComponent(title)}&limit=100`, {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    const album = ((await response.json()).items as { id: string; title: string }[]).find(
        (item) => item.title === title,
    )
    expect(album, `The library has no album "${title}".`).toBeDefined()
    return album!.id
}

// Cache

export interface CacheUsage {
    readonly isAvailable: boolean
    readonly sizeBytes: number
    readonly entryCount: number
    readonly maxSizeBytes: number
}

export async function getCacheUsage(request: APIRequestContext): Promise<CacheUsage> {
    const response = await request.get('/api/v1/cache', {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return (await response.json()) as CacheUsage
}

export async function updateCacheSettings(
    request: APIRequestContext,
    changes: Record<string, unknown>,
): Promise<void> {
    const response = await request.patch('/api/v1/settings/cache', {
        data: changes,
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
}

/** Restores the default size limit of the cache. */
export async function resetCacheSettings(request: APIRequestContext): Promise<void> {
    await updateCacheSettings(request, { maxSizeMegabytes: 2000 })
}

/** A request with the session of the built-in admin profile, e.g. for pictures. */
export async function adminHeaders(
    request: APIRequestContext,
    headers: Record<string, string> = {},
): Promise<Record<string, string>> {
    return { ...authorization(await adminToken(request)), ...headers }
}

// Backups

export interface BackupItem {
    readonly id: string
    readonly fileName: string
    readonly sizeBytes: number
    readonly trigger: string
}

export async function listBackups(request: APIRequestContext): Promise<BackupItem[]> {
    const response = await request.get('/api/v1/backups?limit=100', {
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
    return ((await response.json()) as { items: BackupItem[] }).items
}

export async function deleteBackup(request: APIRequestContext, id: string): Promise<void> {
    const response = await request.delete(`/api/v1/backups/${encodeURIComponent(id)}`, {
        headers: authorization(await adminToken(request)),
    })
    expect([204, 404]).toContain(response.status())
}

/** Changes the given settings of the database backups, like another admin would. */
export async function updateBackupSettings(
    request: APIRequestContext,
    changes: { scheduleTime?: string; retentionCount?: number },
): Promise<void> {
    const response = await request.patch('/api/v1/settings/backup', {
        data: changes,
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
}

/** Restores the default time and number of kept exports of the database backups. */
export async function resetBackupSettings(request: APIRequestContext): Promise<void> {
    await updateBackupSettings(request, { scheduleTime: '03:00', retentionCount: 7 })
}

/** Puts the settings of the import folder back to the given values. */
export async function updateImportFolderSettings(
    request: APIRequestContext,
    settings: { enabled?: boolean; pollingIntervalSeconds?: number; duplicateHandling?: string },
): Promise<void> {
    const response = await request.patch('/api/v1/settings/import-folder', {
        data: settings,
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
}

/** Changes how many days files stay in the trash of the media folders. */
export async function updateTrashSettings(
    request: APIRequestContext,
    retentionDays: number,
): Promise<void> {
    const response = await request.patch('/api/v1/settings/trash', {
        data: { retentionDays },
        headers: authorization(await adminToken(request)),
    })
    expect(response.status()).toBe(200)
}
