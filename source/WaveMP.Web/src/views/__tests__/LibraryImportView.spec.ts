import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { LibraryImport, LibraryImportPlaylist } from '@/api/generated/schema'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

const api = vi.hoisted(() => ({
    previewLibraryImport: vi.fn(),
    importLibrary: vi.fn(),
}))

vi.mock('@/libraryImports/api', () => api)

const LibraryImportView = (await import('../LibraryImportView.vue')).default

const roadTrip: LibraryImportPlaylist = {
    name: 'Road Trip',
    status: 'New',
    songCount: 3,
    inLibraryCount: 2,
    wantedCount: 1,
}
const old: LibraryImportPlaylist = {
    name: 'Old',
    status: 'Exists',
    songCount: 1,
    inLibraryCount: 1,
    wantedCount: 0,
}

const preview: LibraryImport = {
    songCount: 4,
    matchedCount: 3,
    unmatchedCount: 2,
    unmatchedSongs: [{ title: 'Gone', artists: ['Nobody'], album: 'Nowhere' }],
    ratingCount: 2,
    newRatingCount: 1,
    playedSongCount: 2,
    playCount: 5,
    earlierDateAddedCount: 1,
    mayChangeDatesAdded: false,
    playlists: [roadTrip, old],
}

function problem(code: string, status: number): Error {
    return Object.assign(new Error(code), { code, status })
}

async function mountView() {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/settings/library-import')
    const wrapper = mount(LibraryImportView, {
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: document.body,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountView>>

async function chooseFile(wrapper: Wrapper, size = 12): Promise<void> {
    const input = wrapper.get('input[type="file"]')
    const file = new File([new Uint8Array(size)], 'Library.xml')
    Object.defineProperty(input.element, 'files', { value: [file], configurable: true })
    await input.trigger('change')
    await flushPromises()
}

function stateOf(wrapper: Wrapper): string | undefined {
    return wrapper.get('[data-view="settings-library-import"]').attributes('data-state')
}

function checkbox(wrapper: Wrapper, field: string) {
    return wrapper.get<HTMLInputElement>(`[data-field="${field}"] input`)
}

describe('LibraryImportView', () => {
    beforeEach(() => {
        api.previewLibraryImport.mockReset()
        api.importLibrary.mockReset()
    })

    it('shows what the file has, imports the chosen parts and reports what it took over', async () => {
        api.previewLibraryImport.mockResolvedValue(preview)
        api.importLibrary.mockResolvedValue({
            ...preview,
            newRatingCount: 1,
            playCount: 0,
            earlierDateAddedCount: 0,
            playlists: [{ ...roadTrip, status: 'Imported', playlistId: 'p1' }, old],
        } satisfies LibraryImport)
        const wrapper = await mountView()
        expect(stateOf(wrapper)).toBe('choose')
        expect(wrapper.get('input[type="file"]').attributes('accept')).toBe('.xml')
        expect(wrapper.find('[data-item="choose-library-file"]').exists()).toBe(true)

        await chooseFile(wrapper)

        expect(stateOf(wrapper)).toBe('preview')
        const songs = wrapper.findAll('[data-item="library-songs"] [data-part="stat-item"]')
        expect(songs.map((item) => [item.attributes('data-item'), item.get('dd').text()])).toEqual([
            ['songs', '4'],
            ['matched', '3'],
            ['unmatched', '2'],
        ])
        expect(checkbox(wrapper, 'import-playlists').element.checked).toBe(true)
        expect(checkbox(wrapper, 'import-ratings').element.checked).toBe(true)
        expect(wrapper.get('[data-field="import-plays"]').text()).toContain(
            'Play counts (5 plays of 2 songs)',
        )
        // Only an admin may change the dates added.
        expect(checkbox(wrapper, 'import-dates-added').element.disabled).toBe(true)
        expect(wrapper.get('[data-field="import-dates-added"]').text()).toContain(
            'Only an admin can take over the dates added',
        )
        const playlists = wrapper.findAll('[data-part="library-import-playlist"]')
        expect(playlists.map((item) => item.attributes('data-state'))).toEqual(['new', 'exists'])
        expect(playlists[0]!.get('[data-field="playlist-counts"]').text()).toBe(
            'Songs: 3, in the library: 2, wanted: 1',
        )
        const unmatched = wrapper.findAll('[data-part="library-import-song"]')
        expect(unmatched.map((item) => item.text())).toEqual(['GoneNobodyNowhere'])
        expect(wrapper.get('[data-item="unlisted-songs"]').text()).toBe('Songs not listed: 1')

        await checkbox(wrapper, 'import-plays').setValue(false)
        await wrapper.get('[data-item="import-library"]').trigger('click')
        await flushPromises()

        expect(api.importLibrary).toHaveBeenCalledWith(expect.any(ArrayBuffer), {
            playlists: true,
            ratings: true,
            plays: false,
            datesAdded: false,
        })
        expect(stateOf(wrapper)).toBe('done')
        expect(wrapper.get('[data-item="library-import-done"]').text()).toBe(
            'The library file was imported.',
        )
        const results = wrapper.findAll(
            '[data-item="library-import-parts"] [data-part="stat-item"]',
        )
        expect(results.map((item) => item.get('dd').text())).toEqual(['1', '0', '0'])
        const imported = wrapper.get('[data-part="library-import-playlist"][data-state="imported"]')
        expect(imported.get('a[data-field="playlist-name"]').attributes('href')).toBe(
            '/playlists/p1',
        )
    })

    it('tells why a file cannot be read and stays at the choice of the file', async () => {
        api.previewLibraryImport.mockRejectedValue(problem('libraryimport.unrecognized', 422))
        const wrapper = await mountView()

        await chooseFile(wrapper)

        expect(stateOf(wrapper)).toBe('choose')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'This file is not a library file of the Music app or of iTunes. Choose the exported Library.xml.',
        )
    })

    it('refuses a file that is too large without sending it', async () => {
        const wrapper = await mountView()

        await chooseFile(wrapper, 64 * 1024 * 1024 + 1)

        expect(api.previewLibraryImport).not.toHaveBeenCalled()
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The file is too large or has too many songs or plays.',
        )
    })

    it('keeps the preview when the import fails and disables the import without a part', async () => {
        api.previewLibraryImport.mockResolvedValue({
            ...preview,
            newRatingCount: 0,
            playedSongCount: 0,
            playlists: [roadTrip],
        })
        api.importLibrary.mockRejectedValue(problem('libraryimport.too_large', 413))
        const wrapper = await mountView()
        await chooseFile(wrapper)

        expect(checkbox(wrapper, 'import-ratings').element.disabled).toBe(true)
        await checkbox(wrapper, 'import-playlists').setValue(false)
        expect(wrapper.get('[data-item="import-library"]').attributes('disabled')).toBeDefined()
        await checkbox(wrapper, 'import-playlists').setValue(true)
        await wrapper.get('[data-item="import-library"]').trigger('click')
        await flushPromises()

        expect(stateOf(wrapper)).toBe('preview')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The file is too large or has too many songs or plays.',
        )

        await wrapper.get('[data-item="other-library-file"]').trigger('click')
        expect(stateOf(wrapper)).toBe('choose')
    })
})
