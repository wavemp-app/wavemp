import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter, RouterView } from 'vue-router'
import type { ProtectedFile, Track, TrackMetadata, TrackReview } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import { ApiError } from '@/api/problems'

const review = vi.hoisted(() => ({
    listTrackReviews: vi.fn(),
    getTrackReviewSummary: vi.fn(),
    getTrackReview: vi.fn(),
    setTrackReview: vi.fn(),
    setTrackReviews: vi.fn(),
    listProtectedFiles: vi.fn(),
    applyGenreProposals: vi.fn(),
    dismissGenreProposal: vi.fn(),
    startGenreLookup: vi.fn(),
}))
const library = vi.hoisted(() => ({
    getTrack: vi.fn(),
    getTrackMetadata: vi.fn(),
    updateTrackMetadata: vi.fn(),
    fetchAlbumCover: vi.fn(),
    fetchTrackCover: vi.fn(),
    fetchTrackOwnCover: vi.fn(),
    getTrackCoverState: vi.fn(),
    keepTrackEmbeddedCover: vi.fn(),
    searchPictureCandidates: vi.fn(),
    setCoverFromRelease: vi.fn(),
    setLibraryCover: vi.fn(),
}))
const online = vi.hoisted(() => ({
    fetchReleaseCover: vi.fn(),
    searchTrackOnline: vi.fn(),
    applyTrackOnline: vi.fn(),
    getOnlineMetadataSettings: vi.fn(),
}))
const versions = vi.hoisted(() => ({
    listPictureVersions: vi.fn(() => Promise.resolve({ items: [], total: 0 })),
    fetchPictureVersion: vi.fn(),
    restorePictureVersion: vi.fn(),
    pictureVersionPageSize: 12,
}))

vi.mock('@/review/api', () => review)
vi.mock('@/library/api', () => library)
vi.mock('@/library/onlineMetadata', async (importOriginal) => ({
    ...(await importOriginal<typeof import('@/library/onlineMetadata')>()),
    ...online,
}))
vi.mock('@/library/pictureVersionApi', () => versions)

const { default: AdminReviewView } = await import('../AdminReviewView.vue')
const { createWaveMpI18n } = await import('@/i18n')
const { createRoutes } = await import('@/router/routes')
const { useReviewStore } = await import('@/stores/review')

function item(trackId: string, missingTags: TrackReview['missingTags'] = []): TrackReview {
    return fixture({ trackId, title: `Song ${trackId}`, status: 'Unreviewed', missingTags })
}

function protectedFile(id: string, relativePath: string, trackId: string | null): ProtectedFile {
    const slash = relativePath.lastIndexOf('/')
    return fixture({
        id,
        sourceId: 'media',
        sourceName: 'Media',
        relativePath,
        directoryPath: slash < 0 ? '' : relativePath.slice(0, slash),
        fileName: relativePath.slice(slash + 1),
        kind: relativePath.endsWith('.m4v') ? 'Video' : 'Audio',
        sizeBytes: 4_200_000,
        firstSeenAt: '2026-12-01T10:00:00Z',
        title: trackId ? null : 'Song',
        artist: trackId ? null : 'Band',
        trackId,
        trackTitle: trackId ? 'Clip' : null,
    })
}

function track(id: string): Track {
    return fixture({ id, title: `Song ${id}`, hasAudio: true, hasCover: false })
}

function metadata(trackId: string): TrackMetadata {
    return fixture({
        trackId,
        status: 'Editable',
        audioFilePath: `Band/${trackId}.mp3`,
        title: `Song ${trackId}`,
        artist: 'Band',
        album: null,
        albumArtist: null,
        year: null,
        trackNumber: null,
        discNumber: null,
        genre: null,
    })
}

async function mountTrackView(id: string) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/admin/review')
    await router.push(`/admin/review/${id}`)
    // The router view renders the page of the route, so a new song reuses the page like in the app.
    const wrapper = mount(RouterView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return { wrapper, router }
}

describe('review inbox pages', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of [...Object.values(review), ...Object.values(library)]) {
            mock.mockReset()
        }
        review.getTrackReviewSummary.mockResolvedValue({ unreviewedCount: 3, reviewedCount: 0 })
        review.listProtectedFiles.mockResolvedValue({ items: [], total: 0 })
        review.getTrackReview.mockImplementation(async (id: string) => ({
            trackId: id,
            status: 'Unreviewed',
        }))
        review.setTrackReview.mockImplementation(async (id: string) => ({
            trackId: id,
            status: 'Reviewed',
        }))
        library.getTrack.mockImplementation(async (id: string) => track(id))
        library.getTrackMetadata.mockImplementation(async (id: string) => metadata(id))
        library.getTrackCoverState.mockResolvedValue({
            shown: 'None',
            own: 'None',
            albumHasPicture: false,
        })
        online.fetchReleaseCover.mockReset().mockResolvedValue(new Uint8Array([1]).buffer)
        online.searchTrackOnline.mockReset()
        online.applyTrackOnline.mockReset()
        online.getOnlineMetadataSettings.mockReset().mockResolvedValue({
            enabled: true,
            musicBrainzUrl: 'https://musicbrainz.org',
            coverArtArchiveUrl: 'https://coverartarchive.org',
            musicBrainzRequestIntervalMilliseconds: 1000,
            genreLookupEnabled: true,
            applyGenresAutomatically: false,
        })
    })

    describe('AdminReviewView', () => {
        async function mountList() {
            const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
            await router.push('/admin/review')
            const wrapper = mount(AdminReviewView, {
                global: { plugins: [router, createWaveMpI18n('en')] },
                attachTo: document.body,
            })
            await flushPromises()
            return { wrapper, router }
        }

        it('lists the unreviewed songs added last first and hands them to the song pages', async () => {
            review.listTrackReviews.mockResolvedValue({
                items: [item('a', ['Genre']), item('b')],
                total: 2,
            })

            const { wrapper } = await mountList()

            expect(review.listTrackReviews).toHaveBeenCalledWith({
                sort: 'FirstSeenAt',
                offset: 0,
                limit: 100,
            })
            expect(wrapper.findAll('[data-part="review-item"]')).toHaveLength(2)
            expect(useReviewStore().queueIds).toEqual(['a', 'b'])
            wrapper.unmount()
        })

        it('lists no protected files while there are none', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })

            const { wrapper } = await mountList()

            expect(review.listProtectedFiles).toHaveBeenCalledWith(0, 100)
            expect(wrapper.find('[data-item="protected-files"]').exists()).toBe(false)
            wrapper.unmount()
        })

        it('lists the protected files above the inbox as not playable', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })
            review.listProtectedFiles.mockResolvedValue({
                items: [
                    protectedFile('alone', 'Band/Album/01 Song.m4p', null),
                    protectedFile('with-song', 'Clip.m4v', 'clip'),
                ],
                total: 2,
            })

            const { wrapper } = await mountList()

            const section = wrapper.get('[data-part="section"][data-item="protected-files"]')
            expect(section.get('[data-part="section-title"]').text()).toBe('Protected files')
            expect(section.get('[data-part="form-note"]').text()).toContain('copy-protected (DRM)')
            const files = section.findAll('[data-part="protected-file"]')
            expect(files.map((file) => file.attributes('data-kind'))).toEqual(['audio', 'video'])
            expect(files[0]!.get('[data-part="protected-file-name"]').text()).toBe('01 Song.m4p')
            expect(files[0]!.get('[data-part="protected-file-path"]').text()).toBe('Band/Album')
            expect(files[0]!.get('[data-part="badge"][data-state="protected"]').text()).toBe(
                'Protected, not playable',
            )
            expect(files[0]!.get('[data-item="tags"]').text()).toBe('Band · Song')
            expect(files[0]!.find('[data-part="protected-file-actions"]').exists()).toBe(false)
            expect(files[1]!.get('[data-part="protected-file-path"]').text()).toBe('/')
            const link = files[1]!.get('[data-item="open-song-files"]')
            expect(link.attributes('href')).toBe('/admin/files/clip')
            expect(link.text()).toBe('Files of Clip')
            const sections = wrapper.findAll('[data-part="section"]')
            expect(sections.map((item) => item.attributes('data-item'))).toEqual([
                'protected-files',
                'review',
            ])
            wrapper.unmount()
        })

        it('says when the protected files cannot be loaded', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [], total: 0 })
            review.listProtectedFiles.mockRejectedValue(new Error('offline'))

            const { wrapper } = await mountList()

            expect(wrapper.get('[data-item="protected-files"] [data-part="alert"]').text()).toBe(
                'The protected files could not be loaded.',
            )
            wrapper.unmount()
        })

        it('leads to the wanted songs, which belong to the review inbox', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [], total: 0 })

            const { wrapper, router } = await mountList()

            const link = wrapper.get('[data-item="wanted-songs"] [data-item="open-wanted"]')
            expect(link.text()).toBe('Wanted songs')
            expect(link.attributes('href')).toBe('/admin/wanted')
            await router.push('/admin/wanted')
            await flushPromises()
            const entry = wrapper.get('[data-part="admin-nav-item"][data-item="admin-review"]')
            expect(entry.attributes('aria-current')).toBe('page')
            wrapper.unmount()
        })

        it('applies the genre suggestions of the selected songs and dismisses one', async () => {
            const proposal = (genre: string) => ({
                genre,
                source: 'LastFmTrack' as const,
                lookedUpAt: '2026-12-29T08:00:00Z',
            })
            review.applyGenreProposals.mockReset().mockResolvedValue({
                appliedCount: 1,
                skippedCount: 1,
                tracks: [
                    { trackId: 'a', outcome: 'Applied', genre: 'Grunge' },
                    { trackId: 'c', outcome: 'NotWritable', genre: 'Rock' },
                ],
                // The written song as the server lists it now: its genre is no longer missing.
                reviews: [{ ...item('a', ['Year']), genreProposal: null }],
            })
            review.dismissGenreProposal.mockReset().mockResolvedValue(undefined)
            review.listTrackReviews.mockResolvedValue({
                items: [
                    { ...item('a', ['Year', 'Genre']), genreProposal: proposal('Grunge') },
                    item('b'),
                    { ...item('c', ['Genre']), genreProposal: proposal('Rock') },
                ],
                total: 3,
            })
            const { wrapper } = await mountList()
            const first = () => wrapper.findAll('[data-part="review-item"]')[0]!
            expect(first().get('[data-part="review-tags"]').text()).toContain('Genre')

            await wrapper.get('[data-part="review-bulk"] input[type="checkbox"]').setValue(true)
            const apply = wrapper.get('[data-item="apply-selected-genres"]')
            expect(apply.text()).toBe('Apply genre suggestions (2)')
            await apply.trigger('click')
            await flushPromises()

            expect(review.applyGenreProposals).toHaveBeenCalledWith(['a', 'c'])
            expect(wrapper.get('[data-item="genre-notice"]').text()).toBe(
                'Genres written: 1. Skipped: 1.',
            )
            const rows = wrapper.findAll('[data-part="review-item"]')
            expect(rows[0]!.find('[data-part="genre-proposal"]').exists()).toBe(false)
            expect(rows[0]!.attributes('data-state')).toContain('genre-applied')
            expect(rows[0]!.get('[data-part="badge"][data-state="genre-applied"]').text()).toBe(
                'Genre applied: Grunge',
            )
            // The missing tags are the server's: Genre is gone, Year stays.
            expect(rows[0]!.get('[data-part="review-tags"]').text()).not.toContain('Genre')
            expect(rows[0]!.get('[data-part="review-tags"]').text()).toContain('Year')
            // A song that was not written keeps the item of the list.
            expect(rows[2]!.get('[data-part="review-tags"]').text()).toContain('Genre')
            await rows[2]!.get('[data-item="dismiss-genre"]').trigger('click')
            await flushPromises()
            expect(review.dismissGenreProposal).toHaveBeenCalledWith('c')
            expect(rows[2]!.find('[data-part="genre-proposal"]').exists()).toBe(false)
            wrapper.unmount()
        })

        it('lists only the songs with a genre suggestion and starts the lookup', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })
            review.startGenreLookup.mockReset().mockResolvedValue(undefined)
            const { wrapper } = await mountList()

            await wrapper
                .get('[data-item="review-filter"] [data-item="genre-proposals"]')
                .trigger('click')
            await flushPromises()
            await wrapper.get('[data-item="look-up-genres"]').trigger('click')
            await flushPromises()

            expect(review.listTrackReviews).toHaveBeenLastCalledWith({
                sort: 'FirstSeenAt',
                genreProposals: true,
                offset: 0,
                limit: 100,
            })
            expect(review.startGenreLookup).toHaveBeenCalledOnce()
            expect(wrapper.get('[data-item="genre-notice"]').text()).toContain(
                'started in the background',
            )
            wrapper.unmount()
        })

        it('points to the setting instead of starting the lookup while it is switched off', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })
            online.getOnlineMetadataSettings.mockResolvedValue({
                enabled: true,
                musicBrainzUrl: 'https://musicbrainz.org',
                coverArtArchiveUrl: 'https://coverartarchive.org',
                musicBrainzRequestIntervalMilliseconds: 1000,
                genreLookupEnabled: false,
                applyGenresAutomatically: false,
            })
            const { wrapper } = await mountList()

            expect(wrapper.find('[data-item="look-up-genres"]').exists()).toBe(false)
            const note = wrapper.get('[data-part="form-note"][data-item="genre-lookup-off"]')
            expect(note.attributes('data-state')).toBe('off')
            expect(note.text()).toContain('switched off')
            const link = note.get('[data-item="open-genre-lookup-settings"]')
            expect(link.attributes('href')).toBe('/admin/library#online-metadata')
            expect(link.text()).toBe('Switch it on in the online search')
            wrapper.unmount()
        })

        it('says the lookup is off instead of starting it when it was switched off meanwhile', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })
            review.startGenreLookup.mockReset().mockResolvedValue(undefined)
            const { wrapper } = await mountList()
            online.getOnlineMetadataSettings.mockResolvedValue({
                enabled: true,
                musicBrainzUrl: 'https://musicbrainz.org',
                coverArtArchiveUrl: 'https://coverartarchive.org',
                musicBrainzRequestIntervalMilliseconds: 1000,
                genreLookupEnabled: false,
                applyGenresAutomatically: false,
            })

            await wrapper.get('[data-item="look-up-genres"]').trigger('click')
            await flushPromises()

            expect(review.startGenreLookup).not.toHaveBeenCalled()
            expect(wrapper.get('[data-item="genre-notice"]').text()).toBe(
                'The lookup of missing genres is switched off in the settings of the online search.',
            )
            expect(wrapper.find('[data-item="genre-lookup-off"]').exists()).toBe(true)
            wrapper.unmount()
        })

        it('shows why the lookup could not be started', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })
            review.startGenreLookup
                .mockReset()
                .mockRejectedValue(
                    new ApiError(409, new Headers(), { code: 'job.already_running' }),
                )
            const { wrapper } = await mountList()

            await wrapper.get('[data-item="look-up-genres"]').trigger('click')
            await flushPromises()
            expect(wrapper.get('[data-item="genre-notice"]').text()).toBe(
                'The lookup of missing genres is already running.',
            )

            review.startGenreLookup.mockRejectedValue(new Error('offline'))
            await wrapper.get('[data-item="look-up-genres"]').trigger('click')
            await flushPromises()
            expect(wrapper.get('[data-item="genre-notice"]').text()).toBe(
                'The lookup of missing genres could not be started.',
            )
            wrapper.unmount()
        })

        it('filters by missing tags and sorts', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [item('a')], total: 1 })
            const { wrapper } = await mountList()

            await wrapper
                .get('[data-item="review-filter"] [data-item="missing-tags"]')
                .trigger('click')
            await flushPromises()
            await wrapper.get('[data-item="review-sort"] [data-item="album"]').trigger('click')
            await flushPromises()

            expect(review.listTrackReviews).toHaveBeenLastCalledWith({
                sort: 'Album',
                missingTags: true,
                offset: 0,
                limit: 100,
            })
            wrapper.unmount()
        })

        it('marks the selected songs as reviewed and keeps them in the list', async () => {
            review.listTrackReviews.mockResolvedValue({
                items: [item('a'), item('b'), item('c')],
                total: 3,
            })
            review.setTrackReviews.mockResolvedValue({ changedCount: 2 })
            const { wrapper } = await mountList()
            review.getTrackReviewSummary.mockResolvedValue({ unreviewedCount: 1 })

            await wrapper.get('input[aria-label="Select Song a"]').setValue(true)
            await wrapper.get('input[aria-label="Select Song c"]').setValue(true)
            await wrapper.get('[data-item="mark-selected-reviewed"]').trigger('click')
            await flushPromises()

            expect(review.setTrackReviews).toHaveBeenCalledWith(['a', 'c'], 'Reviewed')
            expect(
                wrapper
                    .findAll('[data-part="review-item"]')
                    .map((row) => row.attributes('data-state')),
            ).toEqual(['reviewed', 'unreviewed', 'reviewed'])
            expect(wrapper.get('[data-field="selected-count"]').text()).toBe('0 selected')
            expect(useReviewStore().unreviewedCount).toBe(1)
            wrapper.unmount()
        })

        it('says when every song is reviewed', async () => {
            review.listTrackReviews.mockResolvedValue({ items: [], total: 0 })

            const { wrapper } = await mountList()

            expect(wrapper.get('[data-part="empty-state"]').text()).toBe('All songs are reviewed.')
            wrapper.unmount()
        })
    })

    describe('AdminReviewTrackView', () => {
        beforeEach(() => {
            useReviewStore().setQueue([item('a', ['Year']), item('b'), item('c')], {}, 3)
        })

        it('shows the song in the metadata editor with its place in the list', async () => {
            const { wrapper } = await mountTrackView('a')

            expect(wrapper.get('[data-part="detail-title"]').text()).toBe('Song a')
            expect(wrapper.get('[data-field="review-status"]').text()).toContain('Not reviewed yet')
            expect(wrapper.get('[data-part="review-tags"]').text()).toContain('Year')
            expect(wrapper.get('[data-field="position"]').text()).toBe('Song 1 of 3')
            expect(wrapper.get('[data-field="title"] input').element).toHaveProperty(
                'value',
                'Song a',
            )
            wrapper.unmount()
        })

        it('saves, marks the song as reviewed and opens the next one in its place', async () => {
            library.updateTrackMetadata.mockImplementation(async (id: string) => ({
                ...metadata(id),
                genre: 'Rock',
            }))
            const { wrapper, router } = await mountTrackView('a')

            await wrapper.get('[data-field="genre"] input').setValue('Rock')
            await wrapper.get('form').trigger('submit')
            await flushPromises()

            expect(library.updateTrackMetadata).toHaveBeenCalledWith('a', { genre: 'Rock' })
            expect(review.setTrackReview).toHaveBeenCalledWith('a', 'Reviewed')
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/b')
            // The song replaced the history entry, so back returns to the list.
            router.back()
            await flushPromises()
            expect(router.currentRoute.value.name).toBe('admin-review')
            wrapper.unmount()
        })

        it('marks the song as reviewed without a request for unchanged tags', async () => {
            const { wrapper, router } = await mountTrackView('a')

            await wrapper.get('form').trigger('submit')
            await flushPromises()

            expect(library.updateTrackMetadata).not.toHaveBeenCalled()
            expect(review.setTrackReview).toHaveBeenCalledWith('a', 'Reviewed')
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/b')
            wrapper.unmount()
        })

        it('writes a picture found online as Song.jpg before it marks the song', async () => {
            library.searchPictureCandidates.mockResolvedValue({
                candidates: [
                    { releaseId: 'r1', album: 'Album', artist: 'Band', agreement: 90 },
                    { releaseId: 'r2', album: 'Other', artist: 'Band', agreement: 40 },
                ],
            })
            online.fetchReleaseCover.mockImplementation(async (releaseId: string) => {
                if (releaseId === 'r2') {
                    throw { status: 404, code: 'lookup.cover_not_found' }
                }
                return new Uint8Array([1]).buffer
            })
            library.setCoverFromRelease.mockResolvedValue({ storage: 'MediaFolder' })
            const { wrapper, router } = await mountTrackView('a')

            const section = wrapper.get('[data-part="section"][data-item="cover-source"]')
            expect(section.attributes('data-owner')).toBe('track')
            expect(section.get('[data-part="cover-current"]').attributes('data-shown')).toBe('none')
            await section.get('[data-item="search-pictures"]').trigger('click')
            await flushPromises()
            const candidates = section.findAll('[data-part="picture-candidate"]')
            expect(candidates).toHaveLength(2)
            expect(candidates[1]!.attributes('data-state')).toBe('missing')
            expect(candidates[1]!.attributes('aria-disabled')).toBe('true')
            await candidates[1]!.trigger('click')
            expect(section.find('[data-part="cover-source"]').exists()).toBe(false)
            await candidates[0]!.trigger('click')
            await wrapper.get('form').trigger('submit')
            await flushPromises()

            expect(library.setCoverFromRelease).toHaveBeenCalledWith('track', 'a', 'r1')
            expect(review.setTrackReview).toHaveBeenCalledWith('a', 'Reviewed')
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/b')
            wrapper.unmount()
        })

        it('keeps the song unmarked when its picture cannot be written', async () => {
            library.getTrackCoverState.mockResolvedValue({
                shown: 'Own',
                own: 'Embedded',
                albumHasPicture: false,
            })
            library.keepTrackEmbeddedCover.mockRejectedValue({
                status: 503,
                code: 'picture.backup_failed',
            })
            const { wrapper, router } = await mountTrackView('a')

            await wrapper.get('[data-item="keep-embedded"]').trigger('click')
            await wrapper.get('form').trigger('submit')
            await flushPromises()

            expect(library.keepTrackEmbeddedCover).toHaveBeenCalledWith('a')
            expect(review.setTrackReview).not.toHaveBeenCalled()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/a')
            expect(wrapper.get('[data-item="cover-source"] [data-part="alert"]').text()).toContain(
                'could not be copied to the data folder',
            )
            wrapper.unmount()
        })

        it('saves with Save and stays on the song without marking it', async () => {
            library.updateTrackMetadata.mockImplementation(async (id: string) => ({
                ...metadata(id),
                title: 'Song a (Live)',
            }))
            const { wrapper, router } = await mountTrackView('a')
            const actions = wrapper.get('[data-part="review-actions"]')
            expect(actions.get('[data-item="save-and-review"]').attributes('data-variant')).toBe(
                'primary',
            )
            expect(actions.get('[data-item="save"]').attributes('data-variant')).not.toBe('primary')
            library.getTrack.mockImplementation(async (id: string) => ({
                ...track(id),
                title: 'Song a (Live)',
            }))

            await wrapper.get('[data-field="title"] input').setValue('Song a (Live)')
            await actions.get('[data-item="save"]').trigger('click')
            await flushPromises()

            expect(library.updateTrackMetadata).toHaveBeenCalledWith('a', {
                title: 'Song a (Live)',
            })
            expect(review.setTrackReview).not.toHaveBeenCalled()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/a')
            expect(wrapper.get('[data-item="save-result"]').text()).toBe('The changes are saved.')
            expect(wrapper.get('[data-part="detail-title"]').text()).toBe('Song a (Live)')
            expect(wrapper.get('[data-field="review-status"]').text()).toContain('Not reviewed yet')
            wrapper.unmount()
        })

        it('writes a chosen picture with Save as well and says when nothing changed', async () => {
            library.getTrackCoverState.mockResolvedValue({
                shown: 'Own',
                own: 'Embedded',
                albumHasPicture: false,
            })
            library.keepTrackEmbeddedCover.mockResolvedValue({ storage: 'MediaFolder' })
            const { wrapper, router } = await mountTrackView('a')

            await wrapper.get('[data-item="keep-embedded"]').trigger('click')
            await wrapper.get('[data-item="save"]').trigger('click')
            await flushPromises()

            expect(library.updateTrackMetadata).not.toHaveBeenCalled()
            expect(library.keepTrackEmbeddedCover).toHaveBeenCalledWith('a')
            expect(wrapper.get('[data-item="save-result"]').text()).toBe('The changes are saved.')

            await wrapper.get('[data-item="save"]').trigger('click')
            await flushPromises()

            const result = wrapper.get('[data-item="save-result"]')
            expect(result.text()).toBe('Nothing has changed.')
            expect(result.attributes('data-state')).toBe('info')
            expect(review.setTrackReview).not.toHaveBeenCalled()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/a')
            wrapper.unmount()
        })

        it('searches the song online by changed terms and applies the match in place', async () => {
            const current = metadata('a')
            online.searchTrackOnline.mockImplementation(async (_id: string, terms?: object) => ({
                current,
                terms: terms
                    ? { title: 'Real Title', artist: 'Real Band', album: null }
                    : { title: 'Song a', artist: 'Band', album: null },
                matches: terms
                    ? [
                          {
                              recordingId: 'rec-1',
                              release: { id: 'rel-1', date: '2001', trackCount: 10 },
                              agreement: 95,
                              title: 'Real Title',
                              artist: 'Real Band',
                              album: 'Real Album',
                              albumArtist: 'Real Band',
                              year: 2001,
                              trackNumber: 4,
                              discNumber: null,
                              genre: null,
                          },
                      ]
                    : [],
            }))
            online.applyTrackOnline.mockResolvedValue({ cover: 'MediaFolder' })
            const { wrapper, router } = await mountTrackView('a')

            await wrapper
                .get('[data-part="section"][data-item="metadata"] [data-item="search-online"]')
                .trigger('click')
            await flushPromises()
            const dialog = wrapper.get('[data-part="dialog"][data-item="online-search"]')
            expect(online.searchTrackOnline).toHaveBeenCalledWith('a')
            const form = dialog.get('[data-part="online-search-form"]')
            await form.get('[data-field="title"] input').setValue('Real Title')
            await form.get('[data-field="artist"] input').setValue('Real Band')
            await form.trigger('submit')
            await flushPromises()

            expect(online.searchTrackOnline).toHaveBeenLastCalledWith('a', {
                title: 'Real Title',
                artist: 'Real Band',
                album: '',
            })
            for (const field of ['title', 'artist', 'album']) {
                const box = dialog.get(
                    `[data-part="online-compare-row"][data-field="${field}"] input[type="checkbox"]`,
                )
                await box.setValue(true)
            }
            library.getTrackMetadata.mockImplementation(async (id: string) => ({
                ...metadata(id),
                title: 'Real Title',
            }))
            await dialog.get('[data-item="apply"]').trigger('click')
            await flushPromises()

            expect(online.applyTrackOnline).toHaveBeenCalledWith(
                'a',
                expect.objectContaining({
                    title: 'Real Title',
                    artist: 'Real Band',
                    album: 'Real Album',
                }),
                'rel-1',
            )
            expect(
                wrapper.get(
                    '[data-part="section"][data-item="metadata"] [data-field="title"] input',
                ).element,
            ).toHaveProperty('value', 'Real Title')
            expect(library.getTrackCoverState).toHaveBeenCalledTimes(2)
            expect(review.setTrackReview).not.toHaveBeenCalled()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/a')
            wrapper.unmount()
        })

        it('skips a song without marking it and never goes back to it', async () => {
            const { wrapper, router } = await mountTrackView('a')

            await wrapper.get('[data-item="skip"]').trigger('click')
            await flushPromises()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/b')

            await wrapper.get('[data-item="mark-reviewed"]').trigger('click')
            await flushPromises()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/c')
            expect(review.setTrackReview).toHaveBeenCalledOnce()
            expect(review.setTrackReview).toHaveBeenCalledWith('b', 'Reviewed')
            wrapper.unmount()
        })

        it('says it is done after the last unreviewed song', async () => {
            const { wrapper, router } = await mountTrackView('c')

            await wrapper.get('[data-item="mark-reviewed"]').trigger('click')
            await flushPromises()

            expect(router.currentRoute.value.fullPath).toBe('/admin/review/c')
            expect(wrapper.get('[data-part="empty-state"]').attributes('data-state')).toBe(
                'finished',
            )
            wrapper.unmount()
        })

        it('keeps the song when the review cannot be saved', async () => {
            review.setTrackReview.mockRejectedValue(new Error('failed'))
            const { wrapper, router } = await mountTrackView('a')

            await wrapper.get('[data-item="mark-reviewed"]').trigger('click')
            await flushPromises()

            expect(router.currentRoute.value.fullPath).toBe('/admin/review/a')
            expect(wrapper.get('[data-part="alert"]').text()).toContain(
                'The review could not be saved.',
            )
            wrapper.unmount()
        })

        it('goes to the previous and next song without changing anything', async () => {
            const { wrapper, router } = await mountTrackView('b')

            await wrapper.get('[data-item="previous"]').trigger('click')
            await flushPromises()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/a')

            await wrapper.get('[data-item="next"]').trigger('click')
            await flushPromises()
            await wrapper.get('[data-item="next"]').trigger('click')
            await flushPromises()
            expect(router.currentRoute.value.fullPath).toBe('/admin/review/c')
            expect(wrapper.get('[data-item="next"]').attributes('disabled')).toBeDefined()
            expect(review.setTrackReview).not.toHaveBeenCalled()
            wrapper.unmount()
        })
    })
})
