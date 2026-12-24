import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import type {
    PlaylistImportPreset,
    PlaylistImportPreview,
    PlaylistMapping,
    PreviewedSong,
} from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    uploadPlaylistFile: vi.fn(),
    previewPlaylistMapping: vi.fn(),
    previewPlaylistUploadImport: vi.fn(),
    deletePlaylistUpload: vi.fn(),
    savePlaylistImportPreset: vi.fn(),
    listPlaylistImportPresets: vi.fn(),
    deletePlaylistImportPreset: vi.fn(),
    importPlaylists: vi.fn(),
}))

vi.mock('@/playlists/importApi', () => api)

const PlaylistImportDialog = (await import('../PlaylistImportDialog.vue')).default

function song(title: string, status: PreviewedSong['status'], possibleMatchCount = 0) {
    return { title, artists: ['Band'], durationMilliseconds: 200_000, status, possibleMatchCount }
}

const single: PlaylistImportPreview = {
    format: 'M3u',
    playlists: [
        {
            name: 'Road Trip',
            songs: [
                song('Opening', 'InLibrary'),
                song('Nowhere', 'Missing', 1),
                song('Again', 'Wanted'),
            ],
            songCount: 3,
            inLibraryCount: 1,
            wantedCount: 2,
            possibleMatchCount: 1,
        },
    ],
}

const library: PlaylistImportPreview = {
    format: 'AppleMusicLibrary',
    playlists: [
        {
            name: 'Mix',
            songs: [song('Opening', 'InLibrary')],
            songCount: 1,
            inLibraryCount: 1,
            wantedCount: 0,
            possibleMatchCount: 0,
        },
        {
            name: 'Car',
            songs: [song('Nowhere', 'Missing')],
            songCount: 1,
            inLibraryCount: 0,
            wantedCount: 1,
            possibleMatchCount: 0,
        },
    ],
}

/** The columns of a table as the server reads them, with one column of artists and one of titles. */
function tableMapping(overrides: Partial<PlaylistMapping> = {}): PlaylistMapping {
    return {
        delimiter: 'Semicolon',
        hasHeader: true,
        rowCount: 2,
        columns: [
            { key: '1', name: 'Band', samples: ['Alpha', 'Beta'], field: 'Artists' },
            { key: '2', name: 'Song', samples: ['Opening', 'Nowhere'], field: 'Title' },
            { key: '3', name: 'Id', samples: ['1', '2'], field: 'Ignore' },
        ],
        presetId: null,
        detectedPresets: [],
        songs: [
            { title: 'Opening', artists: ['Alpha'], playlist: 'list' },
            { title: 'Nowhere', artists: ['Beta'], durationMilliseconds: 61_000, playlist: 'list' },
        ],
        songCount: 2,
        playlistCount: 1,
        problems: [],
        canImport: true,
        ...overrides,
    }
}

const soundiiz: PlaylistImportPreset = {
    id: 'soundiiz',
    name: 'Soundiiz',
    kind: 'Shipped',
    tableKind: 'Delimited',
    columns: [],
    sources: [],
}

const mine: PlaylistImportPreset = {
    id: '0193f6a0-0000-7000-8000-000000000001',
    name: 'Mine',
    kind: 'Personal',
    tableKind: 'Delimited',
    columns: [],
    sources: [],
}

/** The server keeps the file and, for a playlist file, goes straight to the preview. */
function playlistFile(preview: PlaylistImportPreview): void {
    api.uploadPlaylistFile.mockResolvedValue({
        id: 'u1',
        format: preview.format,
        expiresAt: '2026-12-24T13:00:00Z',
        mapping: null,
    })
    api.previewPlaylistUploadImport.mockResolvedValue(preview)
}

function playlistFileAfterMapping(preview: PlaylistImportPreview): void {
    api.previewPlaylistUploadImport.mockResolvedValue(preview)
}

function tableFile(mapping: PlaylistMapping = tableMapping()): void {
    api.uploadPlaylistFile.mockResolvedValue({
        id: 'u1',
        format: 'Csv',
        expiresAt: '2026-12-24T13:00:00Z',
        mapping,
    })
}

function problem(code: string, status: number): Error {
    return Object.assign(new Error(code), { code, status: status })
}

async function mountDialog() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/playlists')
    const wrapper = mount(PlaylistImportDialog, {
        props: { open: false },
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await wrapper.setProps({ open: true })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountDialog>>

async function chooseFile(wrapper: Wrapper, name = 'mix.m3u', size = 12): Promise<void> {
    const input = wrapper.get('input[type="file"]')
    const file = new File([new Uint8Array(size)], name)
    Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
    await input.trigger('change')
    await flushPromises()
}

function stateOf(wrapper: Wrapper): string | undefined {
    return wrapper.get('[data-part="playlist-import"]').attributes('data-state')
}

function footerButton(wrapper: Wrapper, item: string) {
    return wrapper.get(`[data-part="dialog-footer"] [data-item="${item}"]`)
}

describe('PlaylistImportDialog', () => {
    beforeEach(() => {
        for (const mock of Object.values(api)) {
            mock.mockReset()
        }
        api.deletePlaylistUpload.mockResolvedValue(undefined)
        api.listPlaylistImportPresets.mockResolvedValue([soundiiz, mine])
    })

    it('shows what happens to every song of a single playlist and imports it', async () => {
        playlistFile(single)
        api.importPlaylists.mockResolvedValue({
            playlists: [
                { playlist: { id: 'p1', name: 'Summer' }, inLibraryCount: 1, wantedCount: 2 },
            ],
        })
        const wrapper = await mountDialog()
        expect(stateOf(wrapper)).toBe('choose')

        await chooseFile(wrapper)

        expect(api.uploadPlaylistFile).toHaveBeenCalledWith(expect.any(ArrayBuffer), 'mix.m3u')
        expect(api.previewPlaylistUploadImport).toHaveBeenCalledWith('u1', {})
        expect(stateOf(wrapper)).toBe('preview')
        expect(wrapper.get('[data-item="playlist-file"]').text()).toBe(
            'mix.m3u: M3U playlist, playlists: 1',
        )
        expect(wrapper.find('[data-field="import-all"]').exists()).toBe(false)
        const counts = wrapper.findAll('[data-part="import-counts"] [data-part="badge"]')
        expect(counts.map((badge) => [badge.attributes('data-state'), badge.text()])).toEqual([
            ['in-library', 'In the library: 1'],
            ['wanted', 'Wanted: 2'],
            ['possible-match', 'Possible matches: 1'],
        ])
        const songs = wrapper.findAll('[data-part="import-song"]')
        expect(songs.map((item) => item.attributes('data-state'))).toEqual([
            'in-library',
            'wanted possible-match',
            'wanted',
        ])
        expect(songs[1]!.get('[data-field="state"]').text()).toBe('Wanted, possible match')
        expect(songs[0]!.get('[data-field="duration"]').text()).toBe('3:20')

        await wrapper.get('[data-field="import-playlist-name"] input').setValue(' Summer ')
        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()

        expect(api.importPlaylists).toHaveBeenCalledOnce()
        const body = api.importPlaylists.mock.calls[0]![0]
        expect(body.playlists).toHaveLength(1)
        expect(body.playlists[0].name).toBe('Summer')
        expect(body.playlists[0].songs.map((item: PreviewedSong) => item.title)).toEqual([
            'Opening',
            'Nowhere',
            'Again',
        ])
        expect(stateOf(wrapper)).toBe('done')
        expect(wrapper.get('[data-part="import-result"]').text()).toContain(
            'In the library: 1, wanted: 2',
        )
        expect(wrapper.get('[data-part="import-result"] a').attributes('href')).toBe(
            '/playlists/p1',
        )
        expect(wrapper.emitted('imported')?.[0]?.[0]).toHaveLength(1)
        wrapper.unmount()
    })

    it('lets the profile pick the playlists of a music library', async () => {
        playlistFile(library)
        api.importPlaylists.mockResolvedValue({ playlists: [] })
        const wrapper = await mountDialog()
        await chooseFile(wrapper, 'Library.xml')

        expect(wrapper.findAll('[data-part="import-song-list"]')).toHaveLength(0)
        const choices = wrapper.findAll('[data-field="import-playlist"] input')
        expect(choices).toHaveLength(2)
        await choices[1]!.setValue(false)
        expect(
            wrapper
                .findAll('[data-part="import-playlist"]')
                .map((item) => item.attributes('data-state')),
        ).toEqual(['included', 'excluded'])
        expect(footerButton(wrapper, 'import-playlists').text()).toBe('Import (1)')

        const all = wrapper.get('[data-field="import-all"] input')
        expect((all.element as HTMLInputElement).checked).toBe(false)
        await all.setValue(true)
        expect(footerButton(wrapper, 'import-playlists').text()).toBe('Import (2)')
        await all.setValue(false)
        expect(footerButton(wrapper, 'import-playlists').attributes('disabled')).toBeDefined()
        await all.setValue(true)

        await wrapper.findAll('[data-item="toggle-import-songs"]')[1]!.trigger('click')
        expect(wrapper.findAll('[data-part="import-song"]')).toHaveLength(1)

        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()
        expect(
            api.importPlaylists.mock.calls[0]![0].playlists.map(
                (item: { name: string }) => item.name,
            ),
        ).toEqual(['Mix', 'Car'])
        wrapper.unmount()
    })

    it('asks for a name before it imports', async () => {
        playlistFile(single)
        const wrapper = await mountDialog()
        await chooseFile(wrapper)

        await wrapper.get('[data-field="import-playlist-name"] input').setValue('   ')
        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()

        expect(api.importPlaylists).not.toHaveBeenCalled()
        expect(wrapper.get('[data-part="field-error"]').text()).toBe('Please enter a name.')
        wrapper.unmount()
    })

    it.each([
        { code: 'playlist.import_unrecognized', status: 422, message: 'not a playlist' },
        { code: 'playlist.import_empty', status: 422, message: 'has no songs' },
        { code: 'request.failed', status: 413, message: 'too large' },
    ])('explains a file the server cannot read ($code)', async ({ code, status, message }) => {
        api.uploadPlaylistFile.mockRejectedValue(problem(code, status))
        const wrapper = await mountDialog()

        await chooseFile(wrapper)

        expect(stateOf(wrapper)).toBe('choose')
        expect(wrapper.get('[data-part="alert"]').text()).toContain(message)
        wrapper.unmount()
    })

    it('refuses a file that is too large without sending it', async () => {
        const wrapper = await mountDialog()

        await chooseFile(wrapper, 'huge.xml', 64 * 1024 * 1024 + 1)

        expect(api.uploadPlaylistFile).not.toHaveBeenCalled()
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The file is too large (at most 64 MB).',
        )
        wrapper.unmount()
    })

    it('keeps the preview when the import fails', async () => {
        playlistFile(single)
        api.importPlaylists.mockRejectedValue(problem('playlist.full', 409))
        const wrapper = await mountDialog()
        await chooseFile(wrapper)

        await footerButton(wrapper, 'import-playlists').trigger('click')
        await flushPromises()

        expect(stateOf(wrapper)).toBe('preview')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'A playlist has more songs than a playlist can hold.',
        )
        await footerButton(wrapper, 'other-playlist-file').trigger('click')
        expect(stateOf(wrapper)).toBe('choose')
        wrapper.unmount()
    })

    it('forgets the upload when the dialog closes', async () => {
        playlistFile(single)
        const wrapper = await mountDialog()
        await chooseFile(wrapper)

        await wrapper.setProps({ open: false })

        expect(api.deletePlaylistUpload).toHaveBeenCalledWith('u1')
        wrapper.unmount()
    })

    it('maps the columns of a table with a live preview before it compares the songs', async () => {
        tableFile()
        api.previewPlaylistMapping.mockResolvedValue(
            tableMapping({
                columns: [
                    { key: '1', name: 'Band', samples: ['Alpha', 'Beta'], field: 'Artists' },
                    { key: '2', name: 'Song', samples: ['Opening', 'Nowhere'], field: 'Title' },
                    { key: '3', name: 'Id', samples: ['1', '2'], field: 'Album' },
                ],
                songs: [{ title: 'Opening', artists: ['Alpha'], album: '1', playlist: 'list' }],
            }),
        )
        playlistFileAfterMapping(single)
        const wrapper = await mountDialog()

        await chooseFile(wrapper, 'list.csv')

        expect(stateOf(wrapper)).toBe('mapping')
        expect(api.previewPlaylistUploadImport).not.toHaveBeenCalled()
        expect(wrapper.get('[data-item="playlist-file"]').text()).toBe(
            'list.csv: CSV file, rows: 2',
        )
        const headings = wrapper.findAll('[data-part="mapping-table-heading"]')
        expect(headings.map((heading) => heading.get('[data-part="label"]').text())).toEqual([
            'Band',
            'Song',
            'Id',
        ])
        expect(headings.map((heading) => heading.attributes('data-state'))).toEqual([
            'mapped',
            'mapped',
            'ignored',
        ])
        expect(
            wrapper.findAll('[data-part="mapping-table-row"][data-state="sample"]'),
        ).toHaveLength(2)
        const rows = wrapper.findAll('[data-part="mapping-preview"] [data-part="list-row"]')
        expect(
            rows.map((row) => row.get('[data-column="title"] [data-part="label"]').text()),
        ).toEqual(['Opening', 'Nowhere'])
        expect(wrapper.get('[data-item="mapping-counts"]').text()).toBe('Songs: 2, playlists: 1')

        await headings[2]!.get('select').setValue('Album')
        await flushPromises()

        expect(api.previewPlaylistMapping).toHaveBeenCalledWith('u1', {
            delimiter: 'Semicolon',
            hasHeader: true,
            presetId: null,
            columns: [
                { column: '1', field: 'Artists' },
                { column: '2', field: 'Title' },
                { column: '3', field: 'Album' },
            ],
        })
        expect(
            wrapper.findAll('[data-part="mapping-preview"] [data-part="list-row"]'),
        ).toHaveLength(1)

        await footerButton(wrapper, 'continue-import').trigger('click')
        await flushPromises()

        expect(api.previewPlaylistUploadImport).toHaveBeenCalledWith(
            'u1',
            expect.objectContaining({
                columns: expect.arrayContaining([{ column: '3', field: 'Album' }]),
            }),
        )
        expect(stateOf(wrapper)).toBe('preview')
        await footerButton(wrapper, 'back-to-mapping').trigger('click')
        expect(stateOf(wrapper)).toBe('mapping')
        wrapper.unmount()
    })

    it('applies a preset and changes the separator of a table', async () => {
        tableFile(
            tableMapping({
                detectedPresets: [{ id: 'soundiiz', name: 'Soundiiz', kind: 'Shipped' }],
            }),
        )
        api.previewPlaylistMapping.mockResolvedValue(tableMapping({ presetId: 'soundiiz' }))
        const wrapper = await mountDialog()
        await chooseFile(wrapper, 'list.csv')

        expect(wrapper.get('[data-item="detected-presets"]').text()).toBe(
            'Detected from the column names: Soundiiz',
        )
        const preset = wrapper.get('[data-field="mapping-preset"] select')
        expect(preset.findAll('option').map((option) => option.text())).toEqual([
            'No preset',
            'Soundiiz (detected)',
            'Mine',
        ])
        await preset.setValue('soundiiz')
        await flushPromises()
        expect(api.previewPlaylistMapping).toHaveBeenLastCalledWith('u1', {
            delimiter: 'Semicolon',
            hasHeader: true,
            presetId: 'soundiiz',
            columns: null,
        })

        await wrapper.get('[data-item="table-delimiter"] [data-item="comma"]').trigger('click')
        await flushPromises()
        expect(api.previewPlaylistMapping).toHaveBeenLastCalledWith('u1', {
            delimiter: 'Comma',
            hasHeader: true,
            presetId: null,
            columns: null,
        })
        wrapper.unmount()
    })

    it('shows the problems of a mapping and keeps the import closed', async () => {
        tableFile(
            tableMapping({
                problems: [{ code: 'TitleRequired' }],
                canImport: false,
                songs: [],
                songCount: 0,
            }),
        )
        const wrapper = await mountDialog()
        await chooseFile(wrapper, 'list.csv')

        expect(wrapper.get('[data-item="mapping-problem"]').text()).toBe(
            'Choose the column with the titles of the songs.',
        )
        expect(footerButton(wrapper, 'continue-import').attributes('disabled')).toBeDefined()
        wrapper.unmount()
    })

    it('saves the mapping as a personal preset', async () => {
        tableFile()
        api.savePlaylistImportPreset.mockResolvedValue(mine)
        api.previewPlaylistMapping.mockResolvedValue(tableMapping({ presetId: mine.id }))
        const wrapper = await mountDialog()
        await chooseFile(wrapper, 'list.csv')

        await wrapper.get('[data-item="save-import-preset"]').trigger('click')
        expect(
            wrapper.get('[data-field="import-preset-name"] [data-part="field-error"]').text(),
        ).toBe('Enter a name.')
        await wrapper.get('[data-field="import-preset-name"] input').setValue(' Mine ')
        await wrapper.get('[data-part="mapping-save"]').trigger('submit')
        await flushPromises()

        expect(api.savePlaylistImportPreset).toHaveBeenCalledWith(
            'u1',
            'Mine',
            expect.objectContaining({ presetId: null }),
        )
        expect(api.previewPlaylistMapping).toHaveBeenLastCalledWith(
            'u1',
            expect.objectContaining({ presetId: mine.id, columns: null }),
        )
        expect(wrapper.get('[data-item="import-preset-saved"]').text()).toBe('Preset "Mine" saved.')
        expect(wrapper.find('[data-item="delete-import-preset"]').exists()).toBe(true)
        wrapper.unmount()
    })

    it('starts anew when the server no longer has the upload', async () => {
        tableFile()
        api.previewPlaylistMapping.mockRejectedValue(problem('playlist.upload_not_found', 404))
        const wrapper = await mountDialog()
        await chooseFile(wrapper, 'list.csv')

        await wrapper
            .findAll('[data-part="mapping-table-heading"]')[2]!
            .get('select')
            .setValue('Album')
        await flushPromises()

        expect(stateOf(wrapper)).toBe('choose')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The file is no longer on the server. Choose it again.',
        )
        wrapper.unmount()
    })
})
