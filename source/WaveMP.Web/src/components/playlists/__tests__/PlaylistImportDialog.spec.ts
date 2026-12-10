import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { PlaylistImportPreview, PreviewedSong } from '@/api/generated/models'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    previewPlaylistImport: vi.fn(),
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

function problem(code: string, status: number): Error {
    return Object.assign(new Error(code), { code, responseStatusCode: status })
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
        api.previewPlaylistImport.mockReset()
        api.importPlaylists.mockReset()
    })

    it('shows what happens to every song of a single playlist and imports it', async () => {
        api.previewPlaylistImport.mockResolvedValue(single)
        api.importPlaylists.mockResolvedValue({
            playlists: [
                { playlist: { id: 'p1', name: 'Summer' }, inLibraryCount: 1, wantedCount: 2 },
            ],
        })
        const wrapper = await mountDialog()
        expect(stateOf(wrapper)).toBe('choose')

        await chooseFile(wrapper)

        expect(api.previewPlaylistImport).toHaveBeenCalledWith(expect.any(ArrayBuffer), 'mix.m3u')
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
        api.previewPlaylistImport.mockResolvedValue(library)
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
        api.previewPlaylistImport.mockResolvedValue(single)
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
        api.previewPlaylistImport.mockRejectedValue(problem(code, status))
        const wrapper = await mountDialog()

        await chooseFile(wrapper)

        expect(stateOf(wrapper)).toBe('choose')
        expect(wrapper.get('[data-part="alert"]').text()).toContain(message)
        wrapper.unmount()
    })

    it('refuses a file that is too large without sending it', async () => {
        const wrapper = await mountDialog()

        await chooseFile(wrapper, 'huge.xml', 64 * 1024 * 1024 + 1)

        expect(api.previewPlaylistImport).not.toHaveBeenCalled()
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The file is too large (at most 64 MB).',
        )
        wrapper.unmount()
    })

    it('keeps the preview when the import fails', async () => {
        api.previewPlaylistImport.mockResolvedValue(single)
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
})
