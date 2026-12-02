import { expect, test, type Page } from './helpers/test'
import { withoutSavedPlayback } from './helpers/player'

// The groups of the library lists come from the server only: it sorts and groups every list with
// one and the same key, each entry carries its group, and the app shows these groups as they are.
// With the synthetic test media of scripts/generate-media.sh every grouped list and sort order is
// checked in both directions against the real server: no group heading appears twice, and the
// groups follow the order of the list. A second part answers the lists by page.route with names
// that start with emojis, symbols, punctuation and digits, names of symbols only and names of
// other scripts, as the server groups them, and checks that the app shows each group once, with
// its letter as the server gives it. Nothing is changed in the library.

test.beforeEach(async ({ page }) => {
    await withoutSavedPlayback(page)
})

interface GroupedList {
    readonly section: string
    readonly sorts: readonly string[]
    /** The part of a group and of an entry of the list. */
    readonly group: 'list-group' | 'tile-group'
    readonly entry: 'list-row' | 'tile-item'
    readonly title: 'list-group-title' | 'tile-group-title'
}

const songs = {
    group: 'list-group',
    entry: 'list-row',
    title: 'list-group-title',
} as const
const tiles = {
    group: 'tile-group',
    entry: 'tile-item',
    title: 'tile-group-title',
} as const

const groupedLists: readonly GroupedList[] = [
    {
        section: 'songs',
        sorts: ['AlbumArtist', 'Album', 'Title', 'Artist', 'Genre', 'Year'],
        ...songs,
    },
    { section: 'albums', sorts: ['Artist', 'Title', 'Year'], ...tiles },
    { section: 'artists', sorts: ['Name'], ...tiles },
    { section: 'genres', sorts: ['Name'], ...tiles },
]

interface ShownGroup {
    readonly kind: string | null
    readonly title: string
    readonly position: number
    readonly entries: number
}

/** The groups the list shows: kind, heading, position and number of entries of each. */
async function shownGroups(page: Page, list: GroupedList): Promise<ShownGroup[]> {
    return page.locator(`[data-part='app'] [data-part='${list.group}']`).evaluateAll(
        (groups, parts) =>
            groups.map((group) => ({
                kind: group.getAttribute('data-kind'),
                title:
                    group.querySelector(`[data-part='${parts.title}']`)?.textContent?.trim() ?? '',
                position: Number(group.getAttribute('data-position')),
                entries: group.querySelectorAll(`[data-part='${parts.entry}']`).length,
            })),
        { title: list.title, entry: list.entry },
    )
}

/** Opens a list in a sort order and waits until its entries are shown. */
async function openList(page: Page, list: GroupedList, sort: string, direction: string) {
    await page.goto(`/library/${list.section}?sort=${sort}&direction=${direction}`)
    await expect(
        page.locator(`[data-part='app'] [data-part='${list.entry}']`).first(),
    ).toBeVisible()
    await expect(page.locator("[data-part='app'] [data-part='view']")).not.toHaveAttribute(
        'aria-busy',
        'true',
    )
}

function expectEveryGroupOnce(groups: readonly ShownGroup[]): void {
    expect(groups.length).toBeGreaterThan(0)
    const names = groups.map((group) => `${group.kind}:${group.title}`)
    expect(new Set(names).size, `groups ${names.join(', ')}`).toBe(names.length)
    // The groups follow each other in the list without a gap and without overlap.
    let next = groups[0]!.position
    for (const group of groups) {
        expect(group.position).toBe(next)
        expect(group.entries).toBeGreaterThan(0)
        next += group.entries
    }
    // "#" (names without any letter or digit) is always the last group of its letters.
    const letters = groups.filter((group) => group.kind === 'letter').map((group) => group.title)
    const other = letters.indexOf('#')
    if (other >= 0) {
        expect(other).toBe(letters.length - 1)
    }
}

test.describe('the groups of the server', () => {
    for (const list of groupedLists) {
        for (const sort of list.sorts) {
            for (const direction of ['Asc', 'Desc']) {
                test(`shows every group of the ${list.section} by ${sort} ${direction} once`, async ({
                    page,
                }) => {
                    await openList(page, list, sort, direction)

                    const groups = await shownGroups(page, list)

                    expectEveryGroupOnce(groups)
                })
            }
        }
    }

    test('sorts the letters of the artists the other way round in descending order', async ({
        page,
    }) => {
        const list = groupedLists[2]!
        await openList(page, list, 'Name', 'Asc')
        const ascending = (await shownGroups(page, list)).map((group) => group.title)
        await openList(page, list, 'Name', 'Desc')
        const descending = (await shownGroups(page, list)).map((group) => group.title)

        expect(ascending.length).toBeGreaterThanOrEqual(2)
        expect(descending).toEqual([...ascending].reverse())
    })
})

// Songs sorted by title as the server answers them: the title of every song starts with something
// else, and the server gives each its group (the first letter or digit of the title; "#" for a
// title without any letter or digit, always last).
const note = '\ud83c\udfb5'
const mockedTitles: readonly [string, string][] = [
    ['2 Become 1', '2'],
    ['99 Problems', '9'],
    ['Abba Gold', 'A'],
    [`${note} Chillout`, 'C'],
    ['"Celine"', 'C'],
    ['...Closer', 'C'],
    ['(Dance) Again', 'D'],
    ['\u00c9cho', 'E'],
    ['\u00bfEres T\u00fa?', 'E'],
    ['Zebra', 'Z'],
    ['\u0416anna', '\u0416'],
    ['\u6771\u4eac', '\u6771'],
    ['!!!', '#'],
    ['\u2605\u2605', '#'],
    [note, '#'],
]

function mockedSong(index: number, title: string, letter: string) {
    const artist = {
        id: `00000000-0000-4000-8600-${String(index).padStart(12, '0')}`,
        name: 'A',
    }
    return {
        id: `00000000-0000-4000-8700-${String(index).padStart(12, '0')}`,
        title,
        artist,
        album: null,
        group: { key: letter, kind: 'Letter', letter },
        trackNumber: null,
        discNumber: null,
        year: null,
        genre: null,
        durationMilliseconds: 2000,
        hasAudio: true,
        hasVideo: false,
        hasCover: false,
        firstSeenAt: '2026-01-01T00:00:00+00:00',
        isFavorite: false,
        rating: 0,
    }
}

async function mockSongsByTitle(page: Page): Promise<void> {
    const items = mockedTitles.map(([title, letter], index) => mockedSong(index, title, letter))
    await page.route(
        (url) => url.pathname === '/api/v1/tracks',
        (route) =>
            route.fulfill({
                status: 200,
                contentType: 'application/json',
                json: { items, offset: 0, limit: 100, total: items.length },
            }),
    )
}

test.describe('names that start with symbols', () => {
    test('stand with the other names of their letter, each group once', async ({ page }) => {
        await mockSongsByTitle(page)
        await page.goto('/library/songs?sort=Title&direction=Asc')
        const list = groupedLists[0]!
        await expect(page.locator("[data-part='app'] [data-part='list-row']")).toHaveCount(
            mockedTitles.length,
        )

        const groups = await shownGroups(page, list)

        expect(groups.map((group) => group.title)).toEqual([
            '2',
            '9',
            'A',
            'C',
            'D',
            'E',
            'Z',
            '\u0416',
            '\u6771',
            '#',
        ])
        expect(groups.map((group) => group.entries)).toEqual([1, 1, 1, 3, 1, 2, 1, 1, 1, 3])
        expect(groups.every((group) => group.kind === 'letter')).toBe(true)
        expectEveryGroupOnce(groups)
        // Songs by title show no cover and details per group.
        await expect(page.locator("[data-part='app'] [data-part='list-group-info']")).toHaveCount(0)
        await expect(page.locator("[data-part='app'] [data-part='list']")).toHaveAttribute(
            'data-state',
            /\bno-group-info\b/,
        )
        // "#" is read out as what it stands for.
        const other = page
            .locator("[data-part='app'] [data-part='list-group']")
            .last()
            .locator("[data-part='list-group-title']")
        await expect(other.getByRole('button')).toHaveAccessibleName('Symbols')
    })
})
