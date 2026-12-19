import { expect, test, type Page } from './helpers/test'
import { findTrackId } from './helpers/api'

// Merging and splitting songs as admin (WMP-241): the possible duplicates and the songs marked as
// "not the same song" on the page of a song of the review inbox, the dialog of a merge, the dialog
// of a split on the page of a song and the filter of the inbox. Other specs use the shared test
// media, so the requests that list duplicates, merge, split or mark songs are answered here and
// never change the media; the pages themselves load the real song and its files.

interface TrackFile {
    id: string
    relativePath: string
    kind: string
    size: number
}

const otherId = '0193f2a0-0000-7000-8000-0000000000aa'

async function trackFiles(page: Page, id: string): Promise<TrackFile[]> {
    const response = await page.waitForResponse(
        (candidate) =>
            new URL(candidate.url()).pathname === `/api/v1/tracks/${id}/files` &&
            candidate.request().method() === 'GET',
    )
    return ((await response.json()) as { items: TrackFile[] }).items
}

async function horizontalOverflow(page: Page): Promise<number> {
    return page.evaluate(
        () => document.documentElement.scrollWidth - document.documentElement.clientWidth,
    )
}

function page1<T>(items: T[]) {
    return { items, offset: 0, limit: 100, total: items.length }
}

/** One possible duplicate (a video of the song) and one song marked as not the same song. */
async function mockDuplicates(page: Page, id: string): Promise<string[]> {
    const sent: string[] = []
    let dismissed = false
    await page.route(`**/api/v1/tracks/${id}/duplicates**`, (route) =>
        route.fulfill({
            json: page1(
                dismissed
                    ? []
                    : [
                          {
                              trackId: otherId,
                              title: 'Second Song',
                              artistName: 'Test Artist',
                              albumTitle: 'Videos',
                              durationMilliseconds: 3000,
                              hasAudio: false,
                              hasVideo: true,
                              directoryPath: 'Videos',
                              baseName: 'Second Song (Official Video)',
                              mergeKind: 'AudioAndVideo',
                          },
                      ],
            ),
        }),
    )
    await page.route(`**/api/v1/tracks/${id}/distinctions**`, async (route) => {
        const request = route.request()
        if (request.method() !== 'GET') {
            sent.push(`${request.method()} ${new URL(request.url()).pathname.split('/').pop()}`)
            dismissed = true
            return route.fulfill({ status: 204 })
        }

        return route.fulfill({
            json: page1([
                {
                    trackId: '0193f2a0-0000-7000-8000-0000000000bb',
                    title: 'Second Song (Live)',
                    artistName: 'Test Artist',
                    durationMilliseconds: 260000,
                    hasAudio: true,
                    hasVideo: false,
                    origin: 'Split',
                    markedAt: '2026-12-01T18:00:00Z',
                },
            ]),
        })
    })
    return sent
}

function mergeAnswer(id: string, files: TrackFile[], audioFileId: string | null) {
    const audio = files.filter((file) => file.kind === 'Audio')
    const kept = audioFileId ?? audio[0]?.id ?? null
    return {
        trackId: otherId,
        kind: 'AudioAndVideo',
        tracks: [
            { trackId: otherId, title: 'Second Song', artistName: 'Test Artist', stays: true },
            { trackId: id, title: 'Second Song', artistName: 'Test Artist', stays: false },
        ],
        directoryPath: 'Videos',
        baseName: 'Second Song (Official Video)',
        files: [
            {
                id: 'video',
                trackId: otherId,
                kind: 'Video',
                relativePath: 'Videos/Second Song (Official Video).mkv',
                newRelativePath: 'Videos/Second Song (Official Video).mkv',
                action: 'Keep',
                sizeBytes: 9000000,
                width: 1920,
                height: 1080,
                tagCount: 2,
            },
            ...files
                .filter((file) => file.kind !== 'Video')
                .map((file) => {
                    const extension = file.relativePath.split('.').pop()
                    const trashed = file.kind === 'Audio' && file.id !== kept
                    return {
                        id: file.id,
                        trackId: id,
                        kind: file.kind,
                        relativePath: file.relativePath,
                        newRelativePath: trashed
                            ? null
                            : `Videos/Second Song (Official Video).${extension}`,
                        action: trashed ? 'Trash' : 'Move',
                        sizeBytes: file.size,
                        tagCount: 6,
                    }
                }),
        ],
        audioFileId: kept,
        videoFileId: 'video',
        proposedAudioFileId: audio[0]?.id ?? null,
        proposedVideoFileId: 'video',
        movedPlayCount: 7,
        movedRatingCount: 1,
        movedPlaylistEntryCount: 2,
        movedFavoriteCount: 0,
    }
}

test('lists the possible duplicates of a song of the review inbox and merges after asking', async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, 'Second Song')
    await mockDuplicates(page, id)
    let files: TrackFile[] = []
    const sent: string[] = []
    await page.route('**/api/v1/track-merges**', async (route) => {
        const request = route.request()
        const body = request.postDataJSON() as { trackIds: string[]; audioFileId: string | null }
        const path = new URL(request.url()).pathname
        sent.push(`${path.endsWith('/preview') ? 'preview' : 'merge'} ${body.trackIds.join(',')}`)
        await route.fulfill({ json: mergeAnswer(id, files, body.audioFileId) })
    })
    // The merged song stays in its place, so the page opens the song that stays (not in the media).
    await page.route(`**/api/v1/tracks/${otherId}**`, (route) => route.fulfill({ status: 404 }))
    const loaded = trackFiles(page, id)
    await page.goto(`/admin/review/${id}`)
    files = await loaded

    const duplicates = page.locator("[data-part='section'][data-item='duplicates']")
    const item = duplicates.locator("[data-part='duplicate-item']")
    await expect(item).toHaveCount(1)
    await expect(item).toHaveAttribute('data-state', 'audio-and-video')
    await expect(item.locator("[data-part='file-path']")).toHaveText(
        'Videos/Second Song (Official Video)',
    )
    const distinctions = page.locator("[data-part='section'][data-item='distinctions']")
    await expect(distinctions.locator("[data-part='duplicate-item']")).toHaveAttribute(
        'data-state',
        'split',
    )
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0)

    await item.locator("[data-item='merge-tracks']").click()

    const dialog = page.locator("[data-part='dialog'][data-item='merge-tracks']")
    await expect(dialog).toHaveAttribute('data-state', 'audio-and-video')
    await expect(dialog.locator("[data-part='merge-song']")).toHaveCount(2)
    await expect(dialog.locator("[data-part='merge-file'][data-state='keep']")).toHaveCount(1)
    await expect(dialog.locator("[data-part='merge-data-item']")).toHaveText([
        'Plays: 7',
        'Ratings: 1',
        'Playlist entries: 2',
    ])
    const audioChoices = dialog.locator("[data-part='file-choices'][data-item='audio'] [role='radio']")
    const audioCount = files.filter((file) => file.kind === 'Audio').length
    await expect(audioChoices).toHaveCount(audioCount > 1 ? audioCount : 0)
    if (audioCount > 1) {
        await audioChoices.nth(1).click()
        await expect(audioChoices.nth(1)).toHaveAttribute('aria-checked', 'true')
        await expect(dialog.locator("[data-part='merge-file'][data-state='trash']")).toHaveCount(
            audioCount - 1,
        )
    }
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0)

    await dialog.locator("[data-item='confirm-merge-tracks']").click()

    await expect(dialog).toHaveCount(0)
    expect(sent.at(-1)).toBe(`merge ${id},${otherId}`)
    expect(sent.filter((line) => line.startsWith('preview'))).toHaveLength(audioCount > 1 ? 2 : 1)
})

test('dismisses a suggestion as not the same song', async ({ page, request }) => {
    const id = await findTrackId(request, 'Second Song')
    const sent = await mockDuplicates(page, id)
    await page.goto(`/admin/review/${id}`)

    const duplicates = page.locator("[data-part='section'][data-item='duplicates']")
    await duplicates.locator("[data-item='mark-distinct']").click()

    await expect(duplicates.locator("[data-item='no-duplicates']")).toBeVisible()
    expect(sent).toEqual([`PUT ${otherId}`])
})

test('splits the video of a song off into a new song from the page of the song', async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, 'Second Song')
    let files: TrackFile[] = []
    const sent: string[] = []
    await page.route(`**/api/v1/tracks/${id}/splits**`, async (route) => {
        const request = route.request()
        const body = request.postDataJSON() as { fileIds: string[]; baseName: string | null }
        const preview = new URL(request.url()).pathname.endsWith('/preview')
        sent.push(`${preview ? 'preview' : 'split'} ${body.fileIds.join(',')}`)
        const baseName = body.baseName ?? '02 - Second Song (Video)'
        await route.fulfill({
            status: preview ? 200 : 201,
            json: {
                track: { trackId: id, title: 'Second Song', stays: true },
                newTrackId: preview ? null : otherId,
                baseName,
                proposedBaseName: '02 - Second Song (Video)',
                files: files.map((file) => {
                    const moves = body.fileIds.includes(file.id)
                    const folder = file.relativePath.slice(0, file.relativePath.lastIndexOf('/'))
                    const extension = file.relativePath.split('.').pop()
                    return {
                        id: file.id,
                        kind: file.kind,
                        relativePath: file.relativePath,
                        movesToNewTrack: moves,
                        newRelativePath: moves
                            ? `${folder}/${baseName}.${extension}`
                            : file.relativePath,
                        sizeBytes: file.size,
                    }
                }),
            },
        })
    })
    const loaded = trackFiles(page, id)
    await page.goto(`/library/tracks/${id}`)
    files = await loaded
    const video = files.find((file) => file.kind === 'Video')!

    await page.locator("[data-part='detail-actions'] [data-item='split-track']").click()

    const dialog = page.locator("[data-part='dialog'][data-item='split-track']")
    await expect(dialog).toHaveAttribute('data-state', 'ready')
    await expect(dialog.locator("[data-part='split-file']")).toHaveCount(files.length)
    const confirm = dialog.locator("[data-item='confirm-split-track']")
    await expect(confirm).toBeDisabled()

    await dialog.getByRole('checkbox', { name: video.relativePath }).check()

    await expect(dialog.locator("[data-part='split-file-target']")).toHaveText(
        `Becomes ${video.relativePath.slice(0, video.relativePath.lastIndexOf('/'))}/02 - Second Song (Video).mp4`,
    )
    await expect(dialog.locator("[data-field='base-name'] input")).toHaveAttribute(
        'placeholder',
        '02 - Second Song (Video)',
    )
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0)

    await confirm.click()

    await expect(dialog).toHaveCount(0)
    await expect(page.locator("[data-part='form-note'][data-item='split-result']")).toBeVisible()
    expect(sent).toEqual(['preview ', `preview ${video.id}`, `split ${video.id}`])
})

test('filters the review inbox to the songs with a possible duplicate', async ({ page }) => {
    await page.goto('/admin/review')
    const filtered = page.waitForRequest(
        (request) =>
            new URL(request.url()).pathname === '/api/v1/track-reviews' &&
            new URL(request.url()).searchParams.get('possibleDuplicates') === 'true',
    )

    await page
        .locator("[data-item='review-filter'] [data-part='segment'][data-item='possible-duplicates']")
        .click()

    await filtered
    await expect(
        page.locator("[data-item='review-filter'] [data-item='possible-duplicates']"),
    ).toHaveAttribute('aria-checked', 'true')
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0)
})
