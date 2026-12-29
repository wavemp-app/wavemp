import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Component } from 'vue'
import type {
    TrackMetadataBatchPreview,
    TrackMetadataBatchResult,
    TrackReview,
} from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import { fixture } from '@/api/__tests__/fixtures'

const api = vi.hoisted(() => ({
    listTrackReviews: vi.fn(),
    getTrackReviewSummary: vi.fn(),
    getTrackReview: vi.fn(),
    setTrackReview: vi.fn(),
    setTrackReviews: vi.fn(),
    previewTrackMetadataBatch: vi.fn(),
    updateTrackMetadataBatch: vi.fn(),
}))

vi.mock('@/review/api', () => api)

const { default: ReviewInboxButton } = await import('../ReviewInboxButton.vue')
const { default: ReviewList } = await import('../ReviewList.vue')
const { default: ReviewBulkBar } = await import('../ReviewBulkBar.vue')
const { default: ReviewFilters } = await import('../ReviewFilters.vue')
const { default: ReviewActions } = await import('../ReviewActions.vue')
const { default: ReviewNav } = await import('../ReviewNav.vue')
const { default: ReviewBatchEditor } = await import('../ReviewBatchEditor.vue')
const { useReviewStore } = await import('@/stores/review')
const { useSessionStore } = await import('@/stores/session')
const { useContextMenuStore } = await import('@/stores/contextMenu')

async function mountWithRouter(
    component: Component,
    props: Record<string, unknown> = {},
    path = '/',
) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push(path)
    const wrapper = mount(component, {
        props,
        global: { plugins: [router, createWaveMpI18n('en')] },
    })
    await flushPromises()
    return { wrapper, router }
}

const items: TrackReview[] = [
    fixture({
        trackId: 'a',
        title: 'First',
        artist: { id: 'artist', name: 'Artist' },
        album: fixture({ id: 'album', title: 'Album' }),
        directoryPath: 'Artist/Album',
        baseName: '01 First',
        hasCover: false,
        firstSeenAt: new Date(Date.UTC(2026, 10, 16)).toISOString(),
        missingTags: ['Year', 'Genre'],
        status: 'Unreviewed',
    }),
    fixture({
        trackId: 'b',
        title: 'Second',
        artist: null,
        album: null,
        directoryPath: '',
        baseName: 'Second',
        hasCover: false,
        missingTags: [],
        status: 'Unreviewed',
    }),
]

describe('ReviewInboxButton', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
    })

    it('shows the number of unreviewed songs of the session as badge', async () => {
        api.getTrackReviewSummary.mockResolvedValue({ unreviewedCount: 12, reviewedCount: 0 })
        useSessionStore().token = 'admin'

        const { wrapper } = await mountWithRouter(ReviewInboxButton)

        const button = wrapper.get('a[data-part="btn-review-inbox"]')
        expect(button.attributes('href')).toBe('/admin/review')
        expect(button.attributes('data-state')).toBe('pending')
        expect(button.attributes('aria-label')).toBe('Review, 12 unreviewed songs')
        expect(button.get('[data-part="icon"]').attributes('data-icon')).toBe('review-inbox')
        expect(button.get('[data-part="badge"]').text()).toBe('12')
        wrapper.unmount()
    })

    it('shows no badge while every song is reviewed and marks the pages of the inbox', async () => {
        api.getTrackReviewSummary.mockResolvedValue({ unreviewedCount: 0, reviewedCount: 4 })
        useSessionStore().token = 'admin'

        const { wrapper } = await mountWithRouter(ReviewInboxButton, {}, '/admin/review/a')

        const button = wrapper.get('[data-part="btn-review-inbox"]')
        expect(button.find('[data-part="badge"]').exists()).toBe(false)
        expect(button.attributes('data-state')).toBe('empty active')
        expect(button.attributes('aria-current')).toBe('page')
        wrapper.unmount()
    })

    it('does not load the number for previews', async () => {
        useReviewStore().unreviewedCount = 3

        const { wrapper } = await mountWithRouter(ReviewInboxButton, { poll: false })

        expect(api.getTrackReviewSummary).not.toHaveBeenCalled()
        expect(wrapper.get('[data-part="badge"]').text()).toBe('3')
        wrapper.unmount()
    })
})

describe('ReviewList', () => {
    beforeEach(() => setActivePinia(createPinia()))

    it('shows cover, title, artist, album and the missing tags of each song', async () => {
        const { wrapper } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(),
            selected: new Set(['a']),
            label: 'Songs',
        })

        const rows = wrapper.findAll('[data-part="review-item"]')
        expect(rows).toHaveLength(2)
        expect(rows[0]!.attributes('data-state')).toBe('unreviewed selected missing-tags')
        expect(rows[0]!.find('[data-part="cover"]').exists()).toBe(true)
        expect(rows[0]!.get('[data-part="review-title"]').attributes('href')).toBe(
            '/admin/review/a',
        )
        expect(rows[0]!.get('[data-field="context"]').text()).toBe('Artist · Album')
        expect(rows[0]!.get('[data-part="file-path"]').text()).toBe('Artist/Album/01 First')
        expect(
            rows[0]!
                .findAll('[data-state="missing-tag"]')
                .map((badge) => [badge.attributes('data-field'), badge.text()]),
        ).toEqual([
            ['year', 'Year'],
            ['genre', 'Genre'],
        ])
        expect(rows[1]!.attributes('data-state')).toBe('unreviewed')
        expect(rows[1]!.find('[data-part="review-tags"]').exists()).toBe(false)
        expect(rows[1]!.find('[data-field="context"]').exists()).toBe(false)
        wrapper.unmount()
    })

    it('opens the song menu of a song once the song is loaded', async () => {
        const menu = useContextMenuStore()
        const openTrack = vi.spyOn(menu, 'openTrack').mockResolvedValue()
        const { wrapper } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(),
            selected: new Set(),
            label: 'Songs',
        })
        const rows = wrapper.findAll('[data-part="review-item"]')

        await rows[1]!.trigger('contextmenu', { clientX: 8, clientY: 9 })
        await rows[0]!.get('[data-part="btn-item-menu"]').trigger('click')

        expect(openTrack.mock.calls[0]).toEqual(['b', 8, 9, { place: 'review' }])
        expect(openTrack.mock.calls[1]?.[0]).toBe('a')
        wrapper.unmount()
    })

    it('links a song that may be a wanted song to its comparison', async () => {
        const { wrapper } = await mountWithRouter(ReviewList, {
            items: [{ ...items[1]!, possibleMatchCount: 2 }],
            reviewed: new Set(),
            selected: new Set(),
            label: 'Songs',
        })

        const row = wrapper.get('[data-part="review-item"]')
        expect(row.attributes('data-state')).toBe('unreviewed possible-match')
        const link = row.get('a[data-part="badge"][data-state="possible-match"]')
        expect(link.text()).toBe('Possible wanted song')
        expect(link.attributes('href')).toBe('/admin/wanted?trackId=b')
        wrapper.unmount()
    })

    it('shows a proposed genre with its source and applies or dismisses it', async () => {
        const proposal = {
            genre: 'Grunge',
            source: 'MusicBrainzReleaseGroup' as const,
            lookedUpAt: '2026-12-29T08:00:00Z',
        }
        const { wrapper } = await mountWithRouter(ReviewList, {
            items: [
                { ...items[0]!, genreProposal: proposal },
                { ...items[1]!, genreProposal: proposal },
                { ...items[1]!, trackId: 'c', title: 'Third', genreProposal: null },
            ],
            reviewed: new Set(),
            selected: new Set(),
            settledGenres: new Map([
                ['b', 'applied'],
                ['c', 'applied'],
            ]),
            appliedGenres: new Map([['c', 'Shoegaze']]),
            label: 'Songs',
        })

        const rows = wrapper.findAll('[data-part="review-item"]')
        expect(rows[0]!.attributes('data-state')).toContain('genre-proposal')
        const shown = rows[0]!.get('[data-part="genre-proposal"]')
        expect(shown.attributes('data-state')).toBe('music-brainz-release-group')
        expect(shown.get('[data-field="genre"]').text()).toBe('Suggested genre: Grunge')
        expect(shown.get('[data-field="genre-source"]').text()).toBe('From MusicBrainz (album)')
        await shown.get('[data-item="apply-genre"]').trigger('click')
        await shown.get('[data-item="dismiss-genre"]').trigger('click')
        expect(wrapper.emitted('applyGenre')).toEqual([['a']])
        expect(wrapper.emitted('dismissGenre')).toEqual([['a']])
        expect(wrapper.emitted('choose')).toBeUndefined()

        expect(rows[1]!.attributes('data-state')).toContain('genre-applied')
        expect(rows[1]!.find('[data-part="genre-proposal"]').exists()).toBe(false)
        expect(rows[1]!.get('[data-part="badge"][data-state="genre-applied"]').text()).toBe(
            'Genre applied: Grunge',
        )
        // The server's item of a written song has no proposal; the genre comes from the answer.
        expect(rows[2]!.get('[data-part="badge"][data-state="genre-applied"]').text()).toBe(
            'Genre applied: Shoegaze',
        )
        wrapper.unmount()
    })

    it('marks songs whose song analysis is unsure or whose video does not match', async () => {
        const { wrapper } = await mountWithRouter(ReviewList, {
            items: [
                { ...items[0]!, songSegmentNotice: 'LowConfidence' },
                { ...items[1]!, songSegmentNotice: 'Mismatch' },
            ],
            reviewed: new Set(),
            selected: new Set(),
            label: 'Songs',
        })

        const rows = wrapper.findAll('[data-part="review-item"]')
        expect(rows[0]!.attributes('data-state')).toContain('song-segment')
        const unsure = rows[0]!.get('[data-part="badge"][data-state="song-segment-unsure"]')
        expect(unsure.text()).toBe('Song start unsure')
        expect(unsure.find('[data-icon="song-segment-notice"]').exists()).toBe(true)
        expect(rows[1]!.get('[data-part="badge"][data-state="song-segment-mismatch"]').text()).toBe(
            'Video does not match the song',
        )
        wrapper.unmount()
    })

    it('marks reviewed songs and does not let them be selected', async () => {
        const { wrapper } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(['b']),
            selected: new Set(),
            label: 'Songs',
        })

        const row = wrapper.findAll('[data-part="review-item"]')[1]!
        expect(row.attributes('data-state')).toBe('reviewed')
        expect(row.get('[data-state="reviewed"]').text()).toBe('Reviewed')
        expect(row.get('input[data-part="checkbox"]').attributes('disabled')).toBeDefined()
        expect(row.get('[data-part="review-select"]').attributes('data-state')).toBe('disabled')
        wrapper.unmount()
    })

    it('puts the checkbox in an area of its own that takes the touch', async () => {
        const { wrapper } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(),
            selected: new Set(),
            label: 'Songs',
        })

        const area = wrapper.findAll('[data-part="review-select"]')[0]!
        expect(area.element.tagName).toBe('LABEL')
        expect(area.attributes('data-state')).toBeUndefined()
        expect(area.get('input[data-part="checkbox"]').attributes('aria-label')).toBe(
            'Select First',
        )
        wrapper.unmount()
    })

    it('tells which song was selected', async () => {
        const { wrapper } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(),
            selected: new Set(),
            label: 'Songs',
        })

        const checkbox = wrapper.get('input[aria-label="Select First"]')
        await checkbox.setValue(true)

        expect(wrapper.emitted('select')).toEqual([['a', true]])
        wrapper.unmount()
    })

    it('chooses a song with a click outside its links, with Ctrl and Shift for more', async () => {
        const { wrapper, router } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(['b']),
            selected: new Set(),
            label: 'Songs',
        })
        const rows = wrapper.findAll('[data-part="review-item"]')

        await rows[0]!.get('[data-part="review-info"]').trigger('click')
        await rows[0]!.get('[data-part="file-path"]').trigger('click', { ctrlKey: true })
        await rows[0]!.get('[data-part="review-info"]').trigger('click', { shiftKey: true })
        await rows[1]!.get('[data-part="review-info"]').trigger('click')
        await rows[0]!.get('[data-part="review-title"]').trigger('click')
        await flushPromises()

        expect(wrapper.emitted('choose')).toEqual([
            ['a', 'only'],
            ['a', 'toggle'],
            ['a', 'range'],
        ])
        expect(router.currentRoute.value.path).toBe('/admin/review/a')
        wrapper.unmount()
    })

    it('adds and removes songs with a tap in the selection mode, also on the title', async () => {
        const { wrapper, router } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(),
            selected: new Set(),
            selecting: true,
            label: 'Songs',
        })

        expect(wrapper.get('[data-part="review-list"]').attributes('data-state')).toBe('selecting')
        await wrapper.findAll('[data-part="review-title"]')[1]!.trigger('click')
        await flushPromises()

        expect(wrapper.emitted('choose')).toEqual([['b', 'toggle']])
        expect(router.currentRoute.value.path).toBe('/')
        wrapper.unmount()
    })

    it('opens the menu of all selected songs with the entry that edits them together', async () => {
        const menu = useContextMenuStore()
        const openTracks = vi.spyOn(menu, 'openTracks').mockResolvedValue()
        const openTrack = vi.spyOn(menu, 'openTrack').mockResolvedValue()
        const { wrapper } = await mountWithRouter(ReviewList, {
            items,
            reviewed: new Set(),
            selected: new Set(['a', 'b']),
            selectionOrder: ['b', 'a'],
            edited: new Set(['a']),
            label: 'Songs',
        })
        const rows = wrapper.findAll('[data-part="review-item"]')

        expect(rows[0]!.attributes('data-state')).toContain('edited')
        expect(rows[0]!.find('[data-part="badge"][data-state="edited"]').exists()).toBe(true)
        await rows[0]!.trigger('contextmenu', { clientX: 4, clientY: 5 })

        expect(openTrack).not.toHaveBeenCalled()
        const [ids, x, y, place] = openTracks.mock.calls[0]!
        expect([ids, x, y]).toEqual([['b', 'a'], 4, 5])
        expect(place?.place).toBe('review')
        place?.reviewEntry?.editTogether()
        expect(wrapper.emitted('editSelection')).toHaveLength(1)
        wrapper.unmount()
    })
})

describe('ReviewBulkBar', () => {
    it('marks the selected songs and selects all of them', async () => {
        const wrapper = mount(ReviewBulkBar, {
            props: { selectedCount: 2, selectableCount: 5 },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        expect(wrapper.get('[data-part="review-bulk"]').attributes('data-state')).toBe('selected')
        expect(wrapper.get('[data-field="selected-count"]').text()).toBe('2 selected')
        await wrapper.get('[data-item="mark-selected-reviewed"]').trigger('click')
        await wrapper.get('input[type="checkbox"]').setValue(true)

        expect(wrapper.emitted('markReviewed')).toHaveLength(1)
        expect(wrapper.emitted('selectAll')).toEqual([[true]])
    })

    it('opens the editor of the selection and turns the selection mode on', async () => {
        const wrapper = mount(ReviewBulkBar, {
            props: { selectedCount: 2, selectableCount: 5, selecting: false, editing: true },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        const mode = wrapper.get('[data-item="selection-mode"]')
        expect(mode.attributes('aria-pressed')).toBe('false')
        expect(wrapper.get('[data-item="edit-selected"]').attributes('aria-pressed')).toBe('true')
        await mode.trigger('click')
        await wrapper.get('[data-item="edit-selected"]').trigger('click')

        expect(wrapper.emitted('selecting')).toEqual([[true]])
        expect(wrapper.emitted('edit')).toHaveLength(1)
    })

    it('applies the genre suggestions of the selection while some of them have one', async () => {
        const wrapper = mount(ReviewBulkBar, {
            props: { selectedCount: 3, selectableCount: 5, genreCount: 2 },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        const apply = wrapper.get('[data-item="apply-selected-genres"]')
        expect(apply.text()).toBe('Apply genre suggestions (2)')
        await apply.trigger('click')
        expect(wrapper.emitted('applyGenres')).toHaveLength(1)

        await wrapper.setProps({ genreCount: 0 })
        expect(apply.attributes('disabled')).toBeDefined()
    })

    it('offers nothing without a selection', () => {
        const wrapper = mount(ReviewBulkBar, {
            props: { selectedCount: 0, selectableCount: 0 },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        expect(wrapper.get('[data-part="review-bulk"]').attributes('data-state')).toBe('empty')
        expect(
            wrapper.get('[data-item="mark-selected-reviewed"]').attributes('disabled'),
        ).toBeDefined()
        expect(wrapper.get('input[type="checkbox"]').attributes('disabled')).toBeDefined()
    })
})

describe('ReviewFilters', () => {
    it('offers the filters and sort orders as segmented controls', async () => {
        const wrapper = mount(ReviewFilters, {
            props: { search: '', filter: 'all', sort: 'FirstSeenAt' },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        const filter = wrapper.get('[data-item="review-filter"]')
        expect(filter.attributes('role')).toBe('radiogroup')
        expect(filter.findAll('[data-part="segment"]').map((segment) => segment.text())).toEqual([
            'All',
            'Missing tags',
            'Complete tags',
            'Possible duplicates',
            'Genre suggestions',
        ])
        const sort = wrapper.get('[data-item="review-sort"]')
        expect(sort.findAll('[data-part="segment"]').map((segment) => segment.text())).toEqual([
            'Date added',
            'Artist',
            'Album',
            'Title',
        ])

        await filter.get('[data-item="missing-tags"]').trigger('click')
        await sort.get('[data-item="artist"]').trigger('click')

        expect(wrapper.emitted('update:filter')).toEqual([['missing']])
        expect(wrapper.emitted('update:sort')).toEqual([['Artist']])
    })
})

describe('ReviewActions and ReviewNav', () => {
    it('submit the editor, mark as reviewed and skip', async () => {
        const wrapper = mount(ReviewActions, {
            props: { formId: 'editor', canSave: false },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        const save = wrapper.get('[data-item="save-and-review"]')
        expect(save.attributes('type')).toBe('submit')
        expect(save.attributes('form')).toBe('editor')
        expect(save.attributes('disabled')).toBeDefined()
        await wrapper.get('[data-item="mark-reviewed"]').trigger('click')
        await wrapper.get('[data-item="skip"]').trigger('click')

        expect(wrapper.emitted('markReviewed')).toHaveLength(1)
        expect(wrapper.emitted('skip')).toHaveLength(1)
    })

    it('go to the previous and next song and tell the position', async () => {
        const wrapper = mount(ReviewNav, {
            props: { index: 0, count: 3, hasPrevious: false, hasNext: true },
            global: { plugins: [createWaveMpI18n('en')] },
        })

        expect(wrapper.get('[data-field="position"]').text()).toBe('Song 1 of 3')
        expect(wrapper.get('[data-item="previous"]').attributes('disabled')).toBeDefined()
        await wrapper.get('[data-item="next"]').trigger('click')

        expect(wrapper.emitted('next')).toHaveLength(1)
        await wrapper.setProps({ index: -1 })
        expect(wrapper.find('[data-field="position"]').exists()).toBe(false)
    })
})

function batchPreview(
    overrides: Partial<TrackMetadataBatchPreview> = {},
): TrackMetadataBatchPreview {
    return {
        trackCount: 3,
        editableCount: 2,
        noAudioCount: 1,
        notWritableCount: 0,
        missingCount: 0,
        changedTrackCount: 0,
        values: {
            artists: { state: 'Same', artists: [{ name: 'Band', role: 'Main' }] },
            album: { state: 'Same', value: 'Album' },
            albumArtists: { state: 'Same', names: ['Band'] },
            year: { state: 'Different', value: null },
            discNumber: { state: 'Same', value: null },
            genre: { state: 'Same', value: 'Rock' },
            mood: { state: 'Same', value: null },
        },
        changes: [],
        tracks: [
            {
                trackId: 'b',
                title: 'Second',
                status: 'Editable',
                trackNumber: 2,
                changedFields: [],
            },
            { trackId: 'a', title: 'First', status: 'Editable', trackNumber: 1, changedFields: [] },
            {
                trackId: 'v',
                title: 'Clip',
                status: 'NoAudio',
                trackNumber: null,
                changedFields: [],
            },
        ],
        ...overrides,
    }
}

const batchResult: TrackMetadataBatchResult = {
    writtenCount: 2,
    unchangedCount: 0,
    skippedCount: 1,
    coverCount: 0,
    coverFailedCount: 0,
    tracks: [],
}

describe('ReviewBatchEditor', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        vi.useFakeTimers()
        api.previewTrackMetadataBatch.mockReset().mockResolvedValue(batchPreview())
        api.updateTrackMetadataBatch.mockReset().mockResolvedValue(batchResult)
    })

    afterEach(() => vi.useRealTimers())

    async function mountEditor() {
        const { wrapper } = await mountWithRouter(ReviewBatchEditor, { trackIds: ['b', 'a', 'v'] })
        await flushPromises()
        return wrapper
    }

    function input(wrapper: Awaited<ReturnType<typeof mountEditor>>, field: string) {
        return wrapper.get(`[data-part="field"][data-field="${field}"] input`)
    }

    it('shows the shared values and marks the fields whose songs differ', async () => {
        const wrapper = await mountEditor()

        expect(api.previewTrackMetadataBatch).toHaveBeenCalledWith({
            trackIds: ['b', 'a', 'v'],
            changes: {},
            numberInSelectionOrder: false,
            setCover: false,
        })
        expect(wrapper.find('[data-field="title"] input').exists()).toBe(false)
        expect((input(wrapper, 'album').element as HTMLInputElement).value).toBe('Album')
        expect((input(wrapper, 'genre').element as HTMLInputElement).value).toBe('Rock')
        const year = wrapper.get('[data-part="field"][data-field="year"]')
        expect(year.attributes('data-values')).toBe('different')
        expect(year.get('input').attributes('placeholder')).toBe('Different values')
        expect(
            wrapper
                .findAll('[data-part="review-batch-track"]')
                .map((track) => [track.attributes('data-state'), track.text()]),
        ).toEqual([
            ['editable unchanged', '2SecondMore options'],
            ['editable unchanged', '1FirstMore options'],
            ['not-editable unchanged', 'ClipVideo onlyMore options'],
        ])
        expect(wrapper.get('[data-part="review-batch-summary"]').attributes('data-state')).toBe(
            'empty',
        )
        expect(wrapper.find('[data-part="alert"][data-state="info"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('asks what a change changes and shows it before saving', async () => {
        const wrapper = await mountEditor()
        api.previewTrackMetadataBatch.mockResolvedValue(
            batchPreview({
                changedTrackCount: 2,
                changes: [
                    { field: 'Year', trackCount: 1 },
                    { field: 'TrackNumber', trackCount: 2 },
                ],
            }),
        )

        await input(wrapper, 'year').setValue('2001')
        await wrapper.get('[data-field="number"] input').setValue(true)
        await vi.advanceTimersByTimeAsync(300)
        await flushPromises()

        expect(api.previewTrackMetadataBatch).toHaveBeenLastCalledWith({
            trackIds: ['b', 'a', 'v'],
            changes: { year: 2001 },
            numberInSelectionOrder: true,
            setCover: false,
        })
        expect(
            wrapper.get('[data-part="field"][data-field="year"]').attributes('data-changed'),
        ).toBe('true')
        const summary = wrapper.get('[data-part="review-batch-summary"]')
        expect(summary.attributes('data-state')).toBe('changes')
        expect(summary.get('[data-field="total"]').text()).toBe('Songs that change: 2 of 3')
        expect(
            summary
                .findAll('[data-part="review-batch-change"]')
                .map((change) => [change.attributes('data-field'), change.text()]),
        ).toEqual([
            ['year', 'Year (songs: 1)'],
            ['number', 'Track number in selection order (songs: 2)'],
        ])
        wrapper.unmount()
    })

    it('saves only the changed fields and goes on with Save and next', async () => {
        const wrapper = await mountEditor()

        await input(wrapper, 'genre').setValue('')
        await wrapper.get('[data-item="save-batch-and-next"]').trigger('click')
        await flushPromises()

        expect(api.updateTrackMetadataBatch).toHaveBeenCalledWith({
            trackIds: ['b', 'a', 'v'],
            changes: { genre: null },
            numberInSelectionOrder: false,
        })
        expect(wrapper.emitted('saved')).toEqual([[batchResult, true]])
        wrapper.unmount()
    })

    it('stays with Save, shows what was written and forgets the changes', async () => {
        const wrapper = await mountEditor()

        await input(wrapper, 'album').setValue('Other')
        await wrapper.get('form').trigger('submit')
        await flushPromises()

        expect(wrapper.emitted('saved')).toEqual([[batchResult, false]])
        expect(wrapper.get('[data-part="alert"][data-state="success"]').text()).toContain(
            'Written: 2, unchanged: 0, skipped: 1.',
        )
        expect(api.previewTrackMetadataBatch).toHaveBeenLastCalledWith(
            expect.objectContaining({ changes: {} }),
        )
        expect(
            wrapper.get('[data-part="field"][data-field="album"]').attributes('data-changed'),
        ).toBeUndefined()
        wrapper.unmount()
    })

    it('goes on without a request when nothing changed', async () => {
        const wrapper = await mountEditor()

        await wrapper.get('[data-item="save-batch"]').trigger('click')
        await wrapper.get('form').trigger('submit')
        await wrapper.get('[data-item="save-batch-and-next"]').trigger('click')
        await flushPromises()

        expect(api.updateTrackMetadataBatch).not.toHaveBeenCalled()
        expect(wrapper.emitted('saved')).toEqual([[null, true]])
        wrapper.unmount()
    })

    it('rejects a number out of range before saving', async () => {
        const wrapper = await mountEditor()

        await input(wrapper, 'disc').setValue('0')
        await wrapper.get('form').trigger('submit')
        await flushPromises()

        expect(api.updateTrackMetadataBatch).not.toHaveBeenCalled()
        expect(wrapper.find('[data-field="disc"] [data-part="field-error"]').exists()).toBe(true)
        wrapper.unmount()
    })
})
