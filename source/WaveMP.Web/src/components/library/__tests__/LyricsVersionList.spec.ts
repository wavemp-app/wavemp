import { beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import { createWaveMpI18n } from '@/i18n'

const api = vi.hoisted(() => ({
    listLyricsVersions: vi.fn(),
    restoreLyricsVersion: vi.fn(),
    lyricsVersionPageSize: 12,
}))

vi.mock('@/lyrics/versionApi', () => api)

const LyricsVersionList = (await import('../LyricsVersionList.vue')).default

const current = {
    id: 'current',
    fileName: 'Song.lrc',
    replacedAt: new Date('2026-11-30T10:15:00Z'),
    size: 1500,
    isCurrent: true,
    type: 'Static',
    lineCount: 2,
    preview: ['Written by hand', 'Second line'],
}
const kept = {
    id: 'kept',
    fileName: 'Song.lrc',
    replacedAt: new Date('2026-12-06T21:40:00Z'),
    size: 2_400,
    isCurrent: false,
    type: 'LineSynchronized',
    lineCount: 30,
    preview: ['First line', 'Second line', 'Third line'],
}

function mountList(props: Record<string, unknown> = {}) {
    return mount(LyricsVersionList, {
        props: { trackId: 'song-1', ...props },
        global: { plugins: [createWaveMpI18n('en')] },
    })
}

function problem(code: string) {
    return Object.assign(new Error(code), { code })
}

describe('LyricsVersionList', () => {
    beforeEach(() => {
        api.listLyricsVersions.mockReset()
        api.restoreLyricsVersion.mockReset()
    })

    it('shows nothing while no lyrics file was replaced', async () => {
        api.listLyricsVersions.mockResolvedValue({ items: [], total: 0 })

        const wrapper = mountList()
        await flushPromises()

        expect(api.listLyricsVersions).toHaveBeenCalledWith('song-1', 0, 12)
        expect(wrapper.find('[data-part="lyrics-versions"]').exists()).toBe(false)
    })

    it('lists the replaced files with time, file, kind, first lines and the one in use', async () => {
        api.listLyricsVersions.mockResolvedValue({ items: [kept, current], total: 2 })

        const wrapper = mountList()
        await flushPromises()

        const section = wrapper.get('[data-part="lyrics-versions"]')
        expect(section.attributes('data-state')).toBe('ready')
        expect(section.get('[data-part="lyrics-versions-title"]').text()).toBe('Replaced lyrics')
        const items = wrapper.findAll('[data-part="lyrics-version"]')
        expect(items.map((item) => item.attributes('data-state'))).toEqual(['kept', 'current'])
        expect(items.map((item) => item.attributes('data-type'))).toEqual([
            'LineSynchronized',
            'Static',
        ])
        expect(items[1]?.attributes('aria-current')).toBe('true')
        expect(items[0]?.get('[data-part="lyrics-version-details"]').text()).toBe(
            'Song.lrc, 2.4 kB, Synchronized line by line',
        )
        expect(items[0]?.get('[data-part="lyrics-version-date"]').text()).toContain('2026')
        expect(
            items[0]?.findAll('[data-part="lyrics-version-line"]').map((line) => line.text()),
        ).toEqual(['First line', 'Second line', 'Third line'])
        expect(items[0]?.find('[data-item="restore-lyrics"]').exists()).toBe(true)
        expect(items[1]?.find('[data-item="restore-lyrics"]').exists()).toBe(false)
        expect(items[1]?.get('[data-part="lyrics-version-state"]').text()).toBe('In use now')
    })

    it('names lyrics the server stored itself instead of a file', async () => {
        api.listLyricsVersions.mockResolvedValue({
            items: [
                { ...kept, origin: 'Database' },
                { ...current, origin: 'File' },
            ],
            total: 2,
        })

        const wrapper = mountList()
        await flushPromises()

        const items = wrapper.findAll('[data-part="lyrics-version"]')
        expect(items.map((item) => item.attributes('data-origin'))).toEqual(['Database', 'File'])
        expect(items[0]?.get('[data-part="lyrics-version-details"]').text()).toBe(
            'stored by WaveMP, 2.4 kB, Synchronized line by line',
        )
        expect(items[1]?.get('[data-part="lyrics-version-details"]').text()).toBe(
            'Song.lrc, 1.5 kB, Not synchronized',
        )
    })

    it('restores a file, hands on the lyrics and loads the list again', async () => {
        api.listLyricsVersions
            .mockResolvedValueOnce({ items: [kept, current], total: 2 })
            .mockResolvedValueOnce({
                items: [
                    { ...current, id: 'new', isCurrent: false },
                    { ...kept, isCurrent: true },
                ],
                total: 2,
            })
        const lyrics = { trackId: 'song-1', type: 'LineSynchronized', source: 'File', lines: [] }
        api.restoreLyricsVersion.mockResolvedValue(lyrics)

        const wrapper = mountList()
        await flushPromises()
        await wrapper.get('[data-item="restore-lyrics"]').trigger('click')
        await flushPromises()

        expect(api.restoreLyricsVersion).toHaveBeenCalledWith('song-1', 'kept')
        expect(wrapper.emitted('restored')).toEqual([[lyrics]])
        expect(api.listLyricsVersions).toHaveBeenCalledTimes(2)
        expect(wrapper.get('[data-part="alert"]').text()).toBe('The lyrics were restored.')
        expect(
            wrapper
                .findAll('[data-part="lyrics-version"]')
                .map((item) => item.attributes('data-state')),
        ).toEqual(['kept', 'current'])
    })

    it.each([
        ['lyrics.backup_failed', 'the current lyrics could not be copied to the data folder'],
        ['lyrics.version_damaged', 'is damaged and was not restored'],
        ['lyrics.version_not_found', 'are no longer kept'],
        ['lyrics.file_not_writable', 'Check the permissions of the media folder'],
        ['something.else', 'could not be restored'],
    ])('explains a restore that failed with %s', async (code, message) => {
        api.listLyricsVersions.mockResolvedValue({ items: [kept], total: 1 })
        api.restoreLyricsVersion.mockRejectedValue(problem(code))

        const wrapper = mountList()
        await flushPromises()
        await wrapper.get('[data-item="restore-lyrics"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="alert"]').text()).toContain(message)
        expect(wrapper.emitted('restored')).toBeUndefined()
        expect(wrapper.get('[data-part="lyrics-version"]').attributes('data-state')).toBe('kept')
    })

    it('loads more files and loads again when the song or the reload key changes', async () => {
        api.listLyricsVersions
            .mockResolvedValueOnce({ items: [kept], total: 2 })
            .mockResolvedValueOnce({ items: [current], total: 2 })
            .mockResolvedValue({ items: [kept], total: 1 })

        const wrapper = mountList()
        await flushPromises()
        await wrapper.get('[data-item="more-lyrics-versions"]').trigger('click')
        await flushPromises()

        expect(api.listLyricsVersions).toHaveBeenLastCalledWith('song-1', 1, 12)
        expect(wrapper.findAll('[data-part="lyrics-version"]')).toHaveLength(2)
        expect(wrapper.find('[data-item="more-lyrics-versions"]').exists()).toBe(false)

        await wrapper.setProps({ reloadKey: 1 })
        await flushPromises()
        expect(api.listLyricsVersions).toHaveBeenLastCalledWith('song-1', 0, 12)
        await wrapper.setProps({ trackId: 'song-2' })
        await flushPromises()
        expect(api.listLyricsVersions).toHaveBeenLastCalledWith('song-2', 0, 12)
    })

    it('says when the list cannot be loaded', async () => {
        api.listLyricsVersions.mockRejectedValue(new Error('offline'))

        const wrapper = mountList()
        await flushPromises()

        expect(wrapper.get('[data-part="lyrics-versions"]').attributes('data-state')).toBe('error')
        expect(wrapper.get('[data-part="alert"]').text()).toBe(
            'The replaced lyrics could not be loaded.',
        )
    })
})
