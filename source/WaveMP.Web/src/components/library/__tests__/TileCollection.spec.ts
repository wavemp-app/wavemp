import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises, mount } from '@vue/test-utils'
import type { Component } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Artist, ListGroupPage } from '@/api/generated/schema'
import type { PageLike } from '@/api/paging'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'
import { contentAreaId } from '@/router/scroll'
import type { Tile } from '../TileList.vue'
import { fixture } from '@/api/__tests__/fixtures'

vi.mock('@/library/api', () => ({ fetchAlbumCover: vi.fn(), fetchTrackCover: vi.fn() }))

const { default: TileCollection } = await import('../TileCollection.vue')
const { default: TileGroupList } = await import('../TileGroupList.vue')

/**
 * 26 artists per letter A to Z, then 26 whose names have no letter or digit: 702 artists by name,
 * each with its letter group as the server gives it ("#" for the last 26).
 */
function artistAt(index: number): Artist {
    if (index >= 676) {
        const name = '\u2605'.repeat(1 + (index % 3))
        return fixture({
            id: `artist-${index}`,
            name,
            group: { key: '#', kind: 'Letter', letter: '#', hasCover: false },
        })
    }

    const letter = String.fromCharCode(65 + Math.floor(index / 26))
    return fixture({
        id: `artist-${index}`,
        name: `${letter}rtist ${index}`,
        group: { key: letter, kind: 'Letter', letter, hasCover: false },
    })
}

const groupOf = (artist: Artist) => artist.group

const total = 702

function fetchArtists(offset: number, limit: number): Promise<PageLike<Artist>> {
    const items = []
    for (let index = offset; index < Math.min(offset + limit, total); index++) {
        items.push(artistAt(index))
    }
    return Promise.resolve({ items, total })
}

function toTile(artist: Artist): Tile {
    return {
        id: artist.id ?? '',
        kind: 'artist',
        title: artist.name ?? '',
        to: { name: 'library-artist', params: { id: artist.id ?? '' } },
    }
}

async function mountCollection(
    props: {
        groupOf?: (artist: Artist) => Artist['group']
        fetchGroups?: (offset: number, limit: number) => Promise<ListGroupPage | undefined>
        fetchPage?: (offset: number, limit: number) => Promise<PageLike<Artist>>
    } = {},
) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    await router.push('/library/artists')
    const content = document.createElement('main')
    content.id = contentAreaId
    document.body.append(content)
    const wrapper = mount(TileCollection as unknown as Component, {
        props: { label: 'Artists', fetchPage: fetchArtists, toTile, ...props },
        global: { plugins: [router, createWaveMpI18n('en')] },
        attachTo: content,
    })
    await flushPromises()
    return wrapper
}

type Wrapper = Awaited<ReturnType<typeof mountCollection>>

/** The exposed list and groups of the collection (a generic component). */
function exposed(wrapper: Wrapper) {
    return wrapper.vm as unknown as {
        list: { jumpTo(position: number): Promise<boolean> }
        groups: { load(): Promise<void>; status: { value: string } }
    }
}

describe('TileCollection', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
    })

    afterEach(() => {
        document.body.innerHTML = ''
    })

    it('shows the tiles ungrouped while the entries carry no group of the server', async () => {
        const wrapper = await mountCollection({
            groupOf,
            fetchPage: () =>
                Promise.resolve({
                    items: [
                        fixture({ id: 'a', name: 'Alpha' }),
                        fixture({ id: 'b', name: 'Beta' }),
                    ],
                    total: 2,
                }),
        })

        expect(wrapper.find('[data-part="tile-groups"]').exists()).toBe(false)
        expect(wrapper.findAll('[data-part="tile-item"]')).toHaveLength(2)
        wrapper.unmount()
    })

    it('puts every tile under the group of the server and computes none itself', async () => {
        const items: Artist[] = [
            fixture({
                id: 'e',
                name: '\ud83c\udfb5 Chill',
                group: { key: 'C', kind: 'Letter', letter: 'C', hasCover: false },
            }),
            fixture({
                id: 'c',
                name: 'Celine',
                group: { key: 'C', kind: 'Letter', letter: 'C', hasCover: false },
            }),
            fixture({
                id: 'd',
                name: '2 Unlimited',
                group: { key: '2', kind: 'Letter', letter: '2', hasCover: false },
            }),
            fixture({
                id: 'x',
                name: '!!!',
                group: { key: '#', kind: 'Letter', letter: '#', hasCover: false },
            }),
        ]
        const wrapper = await mountCollection({
            groupOf,
            fetchPage: () => Promise.resolve({ items, total: items.length }),
        })

        const groups = wrapper.findAll('[data-part="tile-group"]')
        expect(groups.map((group) => group.get('h2').text())).toEqual(['C', '2', '#'])
        expect(groups.map((group) => group.findAll('[data-part="tile-item"]').length)).toEqual([
            2, 1, 1,
        ])
        wrapper.unmount()
    })

    it('shows the tiles ungrouped without a grouping', async () => {
        const wrapper = await mountCollection()

        expect(wrapper.find('[data-part="tile-groups"]').exists()).toBe(false)
        expect(wrapper.findAll('[data-part="tile-list"]')).toHaveLength(1)
        expect(wrapper.findAll('[data-part="tile-item"]')).toHaveLength(100)
        wrapper.unmount()
    })

    it('groups the tiles with a heading per group and the position of its first tile', async () => {
        const wrapper = await mountCollection({ groupOf })

        const groups = wrapper.findAll('[data-part="tile-group"]')
        expect(groups.map((group) => group.attributes('data-position'))).toEqual([
            '0',
            '26',
            '52',
            '78',
        ])
        expect(groups.map((group) => group.get('[data-part="tile-group-title"]').text())).toEqual([
            'A',
            'B',
            'C',
            'D',
        ])
        expect(groups[3]!.findAll('[data-part="tile-item"]')).toHaveLength(22)
        expect(groups[0]!.attributes('data-kind')).toBe('letter')
        wrapper.unmount()
    })

    it('starts at a jump target and prepends the tiles before it', async () => {
        const wrapper = await mountCollection({ groupOf })

        await exposed(wrapper).list.jumpTo(650)
        await flushPromises()

        const titles = () =>
            wrapper.findAll('[data-part="tile-group-title"]').map((title) => title.text())
        expect(titles()).toEqual(['Z', '#'])
        expect(wrapper.get('[data-part="tile-group"]').attributes('data-position')).toBe('650')
        expect(wrapper.findAll('[data-part="tile-item"]')).toHaveLength(52)

        await wrapper.get('[data-part="load-previous"]').trigger('click')
        await flushPromises()

        expect(wrapper.get('[data-part="tile-group"]').attributes('data-position')).toBe('550')
        expect(titles()).toEqual(['V', 'W', 'X', 'Y', 'Z', '#'])
        expect(wrapper.findAll('[data-part="tile-item"]')).toHaveLength(152)
        wrapper.unmount()
    })

    it('keeps the tile at the top of the content area in place while tiles are prepended', async () => {
        const wrapper = await mountCollection({ groupOf })
        await exposed(wrapper).list.jumpTo(650)
        await flushPromises()

        // Every tile is 100 pixels high; its top follows the tiles before it and the scrolling.
        const content = document.getElementById(contentAreaId)!
        let scrollTop = 0
        Object.defineProperty(content, 'scrollTop', {
            get: () => scrollTop,
            set: (value: number) => (scrollTop = value),
        })
        content.getBoundingClientRect = () => ({ top: 0, bottom: 800 }) as DOMRect
        const items = () =>
            Array.from(content.querySelectorAll<HTMLElement>('[data-part="tile-item"]'))
        for (const item of items()) {
            item.getBoundingClientRect = () => {
                const top = items().indexOf(item) * 100 - scrollTop
                return { top, bottom: top + 100 } as DOMRect
            }
        }
        scrollTop = 250

        const anchor = items()[2]!
        const before = anchor.getBoundingClientRect().top
        await wrapper.get('[data-part="load-previous"]').trigger('click')
        await flushPromises()

        expect(items()[102]).toBe(anchor)
        expect(anchor.getBoundingClientRect().top).toBe(before)
        expect(scrollTop).toBe(10250)
        wrapper.unmount()
    })

    it('loads the groups of the whole list only when asked and again after a reload', async () => {
        const fetchGroups = vi.fn().mockResolvedValue({
            items: [{ key: 'A', kind: 'Letter', letter: 'A', position: 0, count: 26 }],
            total: 1,
        })
        const wrapper = await mountCollection({
            groupOf,
            fetchGroups,
        })

        expect(fetchGroups).not.toHaveBeenCalled()
        await exposed(wrapper).groups.load()
        expect(fetchGroups).toHaveBeenCalledWith(0, 1000)
        expect(exposed(wrapper).groups.status.value).toBe('ready')

        await wrapper.setProps({ reloadKey: 'other' })
        await flushPromises()
        expect(exposed(wrapper).groups.status.value).toBe('idle')
        wrapper.unmount()
    })
})

describe('quick jump of TileCollection', () => {
    const dialogPrototype = HTMLDialogElement.prototype as Partial<HTMLDialogElement>

    beforeEach(() => {
        setActivePinia(createPinia())
        dialogPrototype.showModal = function (this: HTMLDialogElement) {
            this.setAttribute('open', '')
        }
        dialogPrototype.close = function (this: HTMLDialogElement) {
            this.removeAttribute('open')
        }
    })

    afterEach(() => {
        delete dialogPrototype.showModal
        delete dialogPrototype.close
        document.body.innerHTML = ''
    })

    /** The 27 letter groups of the 702 artists: A to Z and #, 26 artists each. */
    function letterGroups(offset: number, limit: number): Promise<ListGroupPage> {
        const letters = [...'ABCDEFGHIJKLMNOPQRSTUVWXYZ#']
        return Promise.resolve({
            items: letters.slice(offset, offset + limit).map((letter, index) => ({
                key: letter,
                kind: 'Letter' as const,
                letter,
                position: (offset + index) * 26,
                count: 26,
                hasCover: false,
            })),
            offset,
            limit,
            total: letters.length,
        })
    }

    it('offers the jump in the headings and jumps to a letter that is not loaded', async () => {
        const fetchPage = vi.fn(fetchArtists)
        const wrapper = await mountCollection({
            groupOf,
            fetchGroups: vi.fn(letterGroups),
            fetchPage,
        })

        const buttons = wrapper.findAll(
            '[data-part="tile-group-title"] [data-part="btn-group-jump"]',
        )
        expect(buttons.length).toBeGreaterThanOrEqual(2)
        expect(buttons[0]!.attributes('aria-haspopup')).toBe('dialog')

        await buttons[1]!.trigger('click')
        await flushPromises()
        const overview = wrapper.get('[data-part="group-overview"]')
        expect(overview.attributes('open')).toBeDefined()
        expect(wrapper.get('[data-part="tile-groups"]').attributes('data-state')).toBe('zoomed-out')
        const tiles = overview.findAll('[data-part="group-tile"]')
        expect(tiles.map((tile) => tile.get('[data-part="label"]').text()).join('')).toBe(
            'ABCDEFGHIJKLMNOPQRSTUVWXYZ#',
        )
        expect(tiles[1]!.attributes('aria-current')).toBe('true')
        expect(tiles[0]!.text()).toContain('Artists: 26')

        await tiles[25]!.trigger('click')
        await flushPromises()

        const offsets = fetchPage.mock.calls.map(([offset]) => offset)
        expect(offsets).toContain(650)
        expect(offsets.every((offset) => [0, 550, 650].includes(offset))).toBe(true)
        const group = wrapper.get('[data-part="tile-group"][data-position="650"]')
        expect(group.get('h2').text()).toBe('Z')
        expect(document.activeElement).toBe(group.get('[data-part="btn-group-jump"]').element)
        wrapper.unmount()
    })

    it('keeps plain headings for one group', async () => {
        const wrapper = await mountCollection({
            groupOf,
            fetchGroups: vi.fn(letterGroups),
            fetchPage: () => Promise.resolve({ items: [artistAt(0), artistAt(1)], total: 2 }),
        })

        expect(wrapper.findAll('[data-part="tile-group"]')).toHaveLength(1)
        expect(wrapper.find('[data-part="btn-group-jump"]').exists()).toBe(false)
        wrapper.unmount()
    })
})

describe('TileGroupList', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
    })

    it('names every group by its heading and reads # out', async () => {
        const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
        await router.push('/library/albums')
        const tile = (id: string): Tile => ({
            id,
            kind: 'album',
            title: id,
            to: { name: 'library-album', params: { id } },
        })
        const wrapper = mount(TileGroupList, {
            props: {
                label: 'Albums',
                groups: [
                    {
                        id: 'artist:a',
                        group: {
                            key: 'artist:a',
                            kind: 'Artist',
                            artist: { id: 'a', name: 'Alpha Band' },
                            hasCover: false,
                        },
                        position: 0,
                        items: [tile('one')],
                    },
                    {
                        id: 'unknown',
                        group: { key: 'unknown', kind: 'Unknown', letter: '#', hasCover: false },
                        position: 1,
                        items: [tile('two')],
                    },
                    {
                        id: 'year:2001',
                        group: { key: 'year:2001', kind: 'Year', year: 2001, hasCover: false },
                        position: 2,
                        items: [tile('x')],
                    },
                    {
                        id: 'genre:g',
                        group: {
                            key: 'genre:g',
                            kind: 'Genre',
                            genre: { id: 'g', name: 'Pop' },
                            hasCover: false,
                        },
                        position: 3,
                        items: [tile('y')],
                    },
                    {
                        id: '#',
                        group: { key: '#', kind: 'Letter', letter: '#', hasCover: false },
                        position: 4,
                        items: [tile('z')],
                    },
                ],
            },
            global: { plugins: [router, createWaveMpI18n('en')] },
        })

        const groups = wrapper.findAll('[data-part="tile-group"]')
        expect(wrapper.get('[data-part="tile-groups"]').attributes('aria-label')).toBe('Albums')
        expect(groups.map((group) => group.get('h2').text())).toEqual([
            'Alpha Band',
            'Unknown artist',
            '2001',
            'Pop',
            '#',
        ])
        expect(groups.map((group) => group.attributes('data-kind'))).toEqual([
            'artist',
            'unknown',
            'year',
            'genre',
            'letter',
        ])
        for (const group of groups) {
            const title = group.get('[data-part="tile-group-title"]')
            expect(group.element.tagName).toBe('SECTION')
            expect(group.attributes('aria-labelledby')).toBe(title.attributes('id'))
        }
        expect(groups[4]!.get('h2').attributes('aria-label')).toBe('Symbols')
        expect(groups[4]!.get('[data-part="tile-list"]').attributes('aria-label')).toBe('Symbols')
        expect(groups[0]!.get('h2').attributes('aria-label')).toBeUndefined()
        wrapper.unmount()
    })
})
