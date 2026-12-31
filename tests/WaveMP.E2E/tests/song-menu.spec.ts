import {
    expect,
    test,
    type APIRequestContext,
    type Locator,
    type Page,
} from "./helpers/test";
import { prepareProfile, send, sessionHeaders } from "../screenshots/helpers";
import {
    adminHeaders,
    createUser,
    deleteUser,
    findTrackId,
    uniqueSuffix,
    type TestUser,
} from "./helpers/api";
import { testDataName } from "./helpers/leftovers";
import { homeUrl, profileTile } from "./helpers/navigation";
import { savePausedQueue, withoutSavedPlayback } from "./helpers/player";
import { emptyStorageState } from "./helpers/storage";

// The one menu of a song (WMP-231) in every place that shows songs, with the synthetic test media
// of scripts/generate-media.sh. Each place shows the same base entries in the same order, and
// after them the entries of the place. A profile of its own (with playlists, favorites, ratings and
// plays) sees the entries every profile has; the built-in admin also sees the entries of the
// administration, which the server allows through the permissions of the session.

/** The base entries of a song with audio and an album, in their order, for every profile. */
const baseEntries = [
    "play-next",
    "add-to-queue",
    "add-to-playlist",
    "album",
    "artist",
    "details",
    "watch-video",
    "search-on",
    "favorite",
    "dislike",
    "rate",
    "start-radio",
];

/** The base entries an admin sees in addition. */
const adminEntries = [
    "edit-metadata",
    "show-files",
    "add-to-own-album",
    "delete-song",
];

/** The groups of the base entries (data-group of their menu-item). */
const baseGroups = ["queue", "add", "go", "opinion", "radio", "admin"];

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`);
}

function openMenu(page: Page): Locator {
    return page.locator(
        "[data-part='context-menu']:popover-open:not([data-kind='submenu'])",
    );
}

/** The ids of the top-level entries of the open menu, split into base and place entries. */
async function menuEntries(
    menu: Locator,
): Promise<{ base: string[]; place: string[] }> {
    return menu
        .locator(":scope > [data-part='menu-item']")
        .evaluateAll((elements, groups) => {
            const base: string[] = [];
            const place: string[] = [];
            for (const element of elements as HTMLElement[]) {
                const id = element.dataset.item ?? "";
                const group = element.dataset.group ?? "";
                if (group === "lead") {
                    continue;
                }

                // One entry per artist: the further artists of a song do not change the order.
                if (/^artist-\d+$/.test(id)) {
                    continue;
                }

                (groups.includes(group) ? base : place).push(id);
            }
            return { base, place };
        }, baseGroups);
}

interface SongMenu {
    readonly place: string;
    /** The base entries of an admin (the built-in admin). */
    readonly admin?: boolean;
    /** The entries of the place, in their order. */
    readonly placeEntries?: readonly string[];
    /** Whether "Play" leads the menu (not where the song plays already). */
    readonly play?: boolean;
}

/** Checks the open menu: a song menu of the place with the base entries in their order. */
async function expectSongMenu(
    page: Page,
    expected: SongMenu,
): Promise<Locator> {
    const menu = openMenu(page);
    await expect(menu).toHaveAttribute("data-target", "song");
    await expect(menu).toHaveAttribute("data-place", expected.place);
    await expect
        .poll(() => menuEntries(menu))
        .toEqual({
            base: expected.admin
                ? [...baseEntries, ...adminEntries]
                : baseEntries,
            place: [...(expected.placeEntries ?? [])],
        });
    await expect(menu.locator(":scope > [data-item='play']")).toHaveCount(
        expected.play === false ? 0 : 1,
    );
    return menu;
}

async function closeMenu(page: Page): Promise<void> {
    await page.keyboard.press("Escape");
    await expect(openMenu(page)).toHaveCount(0);
}

/** Right clicks an element and checks the song menu it opens. */
async function checkByRightClick(
    page: Page,
    element: Locator,
    expected: SongMenu,
): Promise<void> {
    await expect(element).toBeVisible();
    await element.click({ button: "right" });
    await expectSongMenu(page, expected);
    await closeMenu(page);
}

/**
 * Clicks the button "More options" of an element on the desktop, where it shows only while the
 * pointer is on the element: the pointer goes onto the element first, and the click starts once
 * the button shows. Clicked while it is still hidden (the hover of a right click comes back only
 * after its menu has closed), the click would try again, and Playwright scrolls the element to
 * the end, the center or the start of the view before each new try: away from the pointer, so
 * the button stays hidden until the test runs out of time.
 */
async function clickMenuButton(
    element: Locator,
    button: Locator = element.locator("[data-part='btn-item-menu']"),
): Promise<void> {
    await element.hover();
    await expect(button).toBeVisible();
    await button.click();
}

async function selectProfile(page: Page, user: TestUser): Promise<void> {
    await page.goto("/profiles");
    await profileTile(page, user.name).click();
    await expect(page).toHaveURL(homeUrl);
}

async function createdId(
    request: APIRequestContext,
    headers: Record<string, string>,
    url: string,
    data: unknown,
): Promise<string> {
    const response = await request.post(url, { headers, data });
    expect(response.status(), await response.text()).toBe(201);
    return ((await response.json()) as { id: string }).id;
}

/** A row of a list of songs with the title. */
function songRow(page: Page, title: string): Locator {
    return part(page, "list-row").filter({ hasText: title }).first();
}

test.describe("in the places of a profile", () => {
    test.use({ storageState: emptyStorageState, locale: "en-US" });

    test.beforeEach(({}, testInfo) => {
        test.skip(
            testInfo.project.name !== "chromium",
            "Right click of the desktop",
        );
    });

    let user: TestUser | undefined;
    let headers: Record<string, string> = {};

    test.beforeEach(async ({ request }, testInfo) => {
        if (testInfo.project.name !== "chromium") {
            return;
        }

        user = await createUser(request, `Song Menu ${uniqueSuffix()}`);
        headers = await sessionHeaders(request, user.id);
        await send(request, headers, "patch", "/api/v1/me/settings", {
            language: "en",
        });
        await prepareProfile(request, headers);
    });

    test.afterEach(async ({ request }) => {
        if (user) {
            await deleteUser(request, user.id);
            user = undefined;
        }
    });

    test("opens the same menu in every list of songs and on the home page", async ({
        page,
        request,
    }) => {
        test.slow();
        const smartPlaylist = await createdId(
            request,
            headers,
            "/api/v1/me/smart-playlists",
            {
                name: "Rated",
                match: "All",
                rules: [{ field: "Rating", operator: "AtLeast", number: 4 }],
                sort: "Rating",
                direction: "Desc",
            },
        );
        await selectProfile(page, user!);

        // Home: the songs played last, as tiles.
        const recent = part(page, "shelf").and(
            page.locator("[data-item='recently-played']"),
        );
        await checkByRightClick(
            page,
            recent.locator("[data-part='tile-item']").first(),
            {
                place: "tile",
            },
        );

        // The lists with a song of each: Loose Song is the favorite song of the profile.
        const lists = [
            ["/library/songs", "First Song"],
            ["/library/genres/E2E%20Genre", "First Song"],
            ["/library/moods/E2E%20Mood", "First Song"],
            ["/library/search?q=First", "First Song"],
            ["/library/favorites", "Loose Song"],
            ["/playlists/recently-played", "First Song"],
            [`/playlists/smart/${smartPlaylist}`, "First Song"],
        ];
        for (const [path, title] of lists) {
            await page.goto(path!);
            await checkByRightClick(page, songRow(page, title!), {
                place: "list",
            });
        }

        // An album and its artist, reached from the menu of the song.
        await page.goto("/library/songs");
        await songRow(page, "First Song").click({ button: "right" });
        await openMenu(page).locator("[data-item='album']").click();
        await expect(page).toHaveURL(/\/library\/albums\/[0-9a-f-]+$/);
        await checkByRightClick(page, songRow(page, "Second Song"), {
            place: "list",
        });

        await songRow(page, "Second Song").click({ button: "right" });
        await openMenu(page).locator("[data-item='artist']").click();
        await expect(page).toHaveURL(/\/library\/artists\/[0-9a-f-]+$/);
        await checkByRightClick(page, songRow(page, "First Song"), {
            place: "list",
        });

        // On the desktop "More options" shows while the pointer is on the row.
        await page.goto("/library/songs");
        const row = songRow(page, "First Song");
        await page.mouse.move(0, 0);
        await expect(row.locator("[data-part='btn-item-menu']")).toBeHidden();
        await row.hover();
        const button = row.locator("[data-part='btn-item-menu']");
        await expect(button).toBeVisible();
        await button.click();
        await expectSongMenu(page, { place: "list" });
        await closeMenu(page);
    });

    test("moves and removes the songs of a playlist from their menu", async ({
        page,
        request,
    }) => {
        const first = await findTrackId(request, "First Song");
        const second = await findTrackId(request, "Second Song");
        const playlist = await createdId(
            request,
            headers,
            "/api/v1/me/playlists",
            {
                name: "Menu Mix",
                trackIds: [first, second],
            },
        );
        await selectProfile(page, user!);
        await page.goto(`/playlists/${playlist}`);
        const titles = part(page, "list-row").locator(
            "[data-column='title'] > [data-part='label']",
        );
        await expect(titles).toHaveText(["First Song", "Second Song"]);

        await part(page, "list-row").first().click({ button: "right" });
        const menu = await expectSongMenu(page, {
            place: "playlist",
            placeEntries: ["move-up", "move-down", "remove-from-playlist"],
        });
        await expect(menu.locator("[data-item='move-up']")).toBeDisabled();
        await menu.locator("[data-item='move-down']").click();
        await expect(titles).toHaveText(["Second Song", "First Song"]);

        await part(page, "list-row").last().click({ button: "right" });
        await openMenu(page)
            .locator("[data-item='remove-from-playlist']")
            .click();
        await expect(titles).toHaveText(["Second Song"]);
    });

    test("opens the menu of a song in the statistics", async ({ page }) => {
        await selectProfile(page, user!);
        await page.goto("/recap/statistics");
        const rows = page.locator(
            "[data-part='app'] [data-item='top-tracks'] [data-part='stats-table-row']:not([data-state='header'])",
        );
        await checkByRightClick(page, rows.first(), { place: "statistics" });

        await clickMenuButton(rows.first());
        await expectSongMenu(page, { place: "statistics" });
        await closeMenu(page);
    });
});

test.describe("around the player", () => {
    test.use({ storageState: emptyStorageState, locale: "en-US" });

    test.beforeEach(({}, testInfo) => {
        test.skip(
            testInfo.project.name !== "chromium",
            "Right click of the desktop",
        );
    });

    let user: TestUser | undefined;

    test.beforeEach(async ({ page, request }, testInfo) => {
        if (testInfo.project.name !== "chromium") {
            return;
        }

        user = await createUser(request, `Song Menu Player ${uniqueSuffix()}`);
        const headers = await sessionHeaders(request, user.id);
        await send(request, headers, "patch", "/api/v1/me/settings", {
            language: "en",
        });
        // E2E Album waits paused at First Song; autoplay keeps Video Only waiting after it.
        const album = [
            await findTrackId(request, "First Song"),
            await findTrackId(request, "Second Song"),
        ];
        await savePausedQueue(page, request, user.id, {
            trackIds: album,
            keepAutoplay: true,
        });
        await selectProfile(page, user);
        await expect(part(page, "now-playing-title")).toHaveText("First Song");
    });

    test.afterEach(async ({ request }) => {
        if (user) {
            await deleteUser(request, user.id);
            user = undefined;
        }
    });

    test("opens the menu of the current song, of the queue and of autoplay", async ({
        page,
    }) => {
        // The transport bar: the current song, without "Play".
        await checkByRightClick(page, part(page, "now-playing-mini"), {
            place: "transport",
            play: false,
        });
        // The menu key on the song; the transport bar of the desktop has no button for it.
        await expect(
            part(page, "now-playing-actions").locator(
                "[data-part='btn-item-menu']",
            ),
        ).toBeHidden();
        await part(page, "now-playing-mini").press("Shift+F10");
        await expectSongMenu(page, { place: "transport", play: false });
        await closeMenu(page);

        await page
            .locator("[data-part='app'] a[href='/now-playing']")
            .filter({ visible: true })
            .click();
        await expect(page).toHaveURL(/\/now-playing$/);

        // Now Playing: the current song with the views and the full screen.
        await part(page, "stage-views").click({ button: "right" });
        const stage = await expectSongMenu(page, {
            place: "now-playing",
            play: false,
            placeEntries: [
                "view-cover",
                "view-video",
                "view-visualization",
                "view-lyrics",
                "fullscreen",
            ],
        });
        await expect(stage.locator("[data-item='view-video']")).toBeDisabled();
        await closeMenu(page);

        // The queue: the song of an entry, with the entries of the queue.
        const entries = part(page, "queue-item");
        const titles = entries.locator("[data-part='queue-item-title']");
        await expect(titles).toHaveText(["First Song", "Second Song"]);
        await entries.last().click({ button: "right" });
        const queue = await expectSongMenu(page, {
            place: "queue",
            placeEntries: [
                "move-next",
                "move-up",
                "move-down",
                "remove-from-queue",
            ],
        });
        await expect(queue.locator(":scope > [data-item='play']")).toHaveText(
            "Play from here",
        );
        await expect(queue.locator("[data-item='move-down']")).toBeDisabled();
        await queue.locator("[data-item='move-up']").click();
        await expect(titles).toHaveText(["Second Song", "First Song"]);

        // Autoplay: the song that waits, which can be taken out.
        const waiting = part(page, "autoplay-item");
        await expect(
            waiting.locator("[data-part='autoplay-item-title']"),
        ).toHaveText(["Video Only"]);
        await waiting.click({ button: "right" });
        const autoplay = openMenu(page);
        await expect(autoplay).toHaveAttribute("data-place", "autoplay");
        await expect(
            autoplay.locator("[data-item='remove-from-autoplay']"),
        ).toHaveText("Remove from autoplay");
        await expect(autoplay.locator("[data-item='album']")).toBeDisabled();
        await closeMenu(page);
    });

    test("opens the menu of the current song in the mini player of the window", async ({
        page,
    }) => {
        // Like Firefox and Safari: no floating windows, the mini player shows in the window.
        await page.addInitScript(() => {
            delete (window as { documentPictureInPicture?: unknown })
                .documentPictureInPicture;
        });
        await page.reload();
        await expect(part(page, "now-playing-title")).toHaveText("First Song");
        await part(page, "btn-compact").click();
        const player = page.locator("[data-part='compact-player']");
        await expect(player).toHaveAttribute("data-kind", "inline");

        await checkByRightClick(
            page,
            player.locator("[data-part='compact-player-info']"),
            {
                place: "compact-player",
                play: false,
            },
        );
        await clickMenuButton(
            player,
            player.locator(
                "[data-part='compact-player-panel'] > [data-part='btn-item-menu']",
            ),
        );
        await expectSongMenu(page, { place: "compact-player", play: false });
        await openMenu(page).locator("[data-item='details']").click();

        // The song page opens in the app behind the mini player.
        await player.locator("[data-part='btn-compact-close']").click();
        await expect(page).toHaveURL(/\/library\/tracks\/[0-9a-f-]+$/);
        await expect(part(page, "detail-title")).toHaveText("First Song");
    });
});

test.describe("in the lists of the administration", () => {
    test.beforeEach(async ({ page }, testInfo) => {
        test.skip(
            testInfo.project.name !== "chromium",
            "Right click of the desktop",
        );
        await withoutSavedPlayback(page);
    });

    test("opens the menu of a song in the library check, the inbox and the files", async ({
        page,
    }) => {
        await page.goto("/admin/checks");
        const issue = page
            .locator("[data-part='library-issue-item']")
            .filter({ has: page.locator("[data-part='btn-item-menu']") })
            .first();
        await checkByRightClick(page, issue, {
            place: "library-check",
            admin: true,
        });

        await page.goto("/admin/files");
        await page
            .getByRole("searchbox", { name: "Search songs" })
            .fill("First Song");
        const file = page.locator("[data-part='file-selection-item']");
        await expect(file).toHaveCount(1);
        await checkByRightClick(page, file, { place: "files", admin: true });
    });

    test("opens the menu of a song of the review inbox", async ({ page }) => {
        // The inbox lists the unreviewed songs, which the test of the inbox may mark reviewed at
        // the same time: the page gets the reviewed songs as well, so it always lists some.
        await page.route(
            (url) => url.pathname === "/api/v1/track-reviews",
            async (route) => {
                const url = new URL(route.request().url());
                const pages = [];
                for (const status of ["Unreviewed", "Reviewed"]) {
                    url.searchParams.set("status", status);
                    const response = await route.fetch({ url: url.toString() });
                    pages.push(
                        (await response.json()) as {
                            items: unknown[];
                            total?: number;
                        },
                    );
                }
                const items = pages.flatMap((page) => page.items);
                await route.fulfill({
                    json: { ...pages[0], items, total: items.length },
                });
            },
        );
        await page.goto("/admin/review");
        const items = part(page, "review-item");
        await expect(items.first()).toBeVisible();
        await checkByRightClick(page, items.first(), {
            place: "review",
            admin: true,
        });
        await clickMenuButton(items.first());
        await expectSongMenu(page, { place: "review", admin: true });
        await closeMenu(page);
    });

    test("opens the menu of a song in an own album with its removal", async ({
        page,
        request,
        cleanup,
    }) => {
        const headers = await adminHeaders(request);
        const title = testDataName(`Menu Album ${uniqueSuffix()}`);
        const album = await createdId(request, headers, "/api/v1/own-albums", {
            title,
            albumArtist: "Menu Artist",
        });
        cleanup(() =>
            request.delete(`/api/v1/own-albums/${album}`, { headers }),
        );
        await send(
            request,
            headers,
            "post",
            `/api/v1/own-albums/${album}/tracks`,
            {
                trackIds: [
                    await findTrackId(request, "First Song"),
                    await findTrackId(request, "Second Song"),
                ],
            },
        );

        await page.goto(`/admin/organize/albums/${album}`);
        const tracks = part(page, "own-album-track");
        await expect(tracks).toHaveCount(2);
        await tracks.first().click({ button: "right" });
        const menu = await expectSongMenu(page, {
            place: "own-album",
            admin: true,
            placeEntries: ["remove-from-own-album"],
        });
        await menu.locator("[data-item='remove-from-own-album']").click();
        await expect(tracks).toHaveCount(1);
        await expect(tracks.first()).toContainText("Second Song");
    });

    test("opens the menu of the song a wanted song may be", async ({
        page,
        request,
        cleanup,
    }) => {
        const suffix = uniqueSuffix();
        const headers = await adminHeaders(request);
        const name = testDataName(`Menu Wanted ${suffix}`);
        const imported = await request.post("/api/v1/me/playlist-imports", {
            headers,
            data: {
                playlists: [
                    {
                        name,
                        songs: [
                            {
                                title: `Second Song (Demo ${suffix})`,
                                artists: ["E2E Artist"],
                            },
                        ],
                    },
                ],
            },
        });
        expect(imported.ok(), await imported.text()).toBe(true);
        cleanup(async () => {
            const lists = await request.get(
                `/api/v1/me/playlists?limit=100&q=${encodeURIComponent(name)}`,
                { headers },
            );
            for (const playlist of (await lists.json()).items as {
                id: string;
                name: string;
            }[]) {
                if (playlist.name === name) {
                    await request.delete(
                        `/api/v1/me/playlists/${playlist.id}`,
                        { headers },
                    );
                }
            }
        });

        await page.goto("/admin/wanted");
        const searched = page.waitForResponse(
            (response) =>
                new URL(response.url()).pathname === "/api/v1/wanted-tracks" &&
                new URL(response.url()).searchParams.get("q") === suffix,
        );
        await part(page, "wanted-filters")
            .locator("input[type='search']")
            .fill(suffix);
        await searched;
        const match = part(page, "wanted-match").first();
        await checkByRightClick(page, match, { place: "wanted", admin: true });
    });
});

test.describe("on a phone", () => {
    test.use({ storageState: emptyStorageState, locale: "en-US" });

    test.beforeEach(({}, testInfo) => {
        test.skip(
            testInfo.project.name !== "mobile",
            "The touch screen of a phone",
        );
    });

    let user: TestUser | undefined;

    test.beforeEach(async ({ page, request }, testInfo) => {
        if (testInfo.project.name !== "mobile") {
            return;
        }

        user = await createUser(request, `Song Menu Phone ${uniqueSuffix()}`);
        const headers = await sessionHeaders(request, user.id);
        await send(request, headers, "patch", "/api/v1/me/settings", {
            language: "en",
        });
        await savePausedQueue(page, request, user.id, {
            trackIds: [await findTrackId(request, "First Song")],
        });
        await selectProfile(page, user);
    });

    test.afterEach(async ({ request }) => {
        if (user) {
            await deleteUser(request, user.id);
            user = undefined;
        }
    });

    test("opens the menu of the current song in the mini and the full-screen player", async ({
        page,
    }) => {
        const mini = part(page, "now-playing-mini");
        await expect(part(page, "now-playing-title")).toHaveText("First Song");

        // A long press on the mini player.
        const box = (await mini.boundingBox())!;
        const x = box.x + box.width / 2;
        const y = box.y + box.height / 2;
        await mini.dispatchEvent("pointerdown", {
            pointerType: "touch",
            isPrimary: true,
            button: 0,
            clientX: x,
            clientY: y,
        });
        await expectSongMenu(page, { place: "transport", play: false });
        await mini.dispatchEvent("pointerup", {
            pointerType: "touch",
            clientX: x,
            clientY: y,
        });
        await closeMenu(page);

        // The button in the actions of the full-screen player.
        await mini.tap();
        await expect(part(page, "transport")).toHaveAttribute(
            "data-state",
            /\bexpanded\b/,
        );
        await part(page, "now-playing-actions")
            .locator("[data-part='btn-item-menu']")
            .tap();
        // With the full screen, which the cover of the player does not have.
        const player = await expectSongMenu(page, {
            place: "transport",
            play: false,
            placeEntries: ["fullscreen"],
        });
        await expect(player.locator("[data-item='fullscreen']")).toBeDisabled();
        await closeMenu(page);
    });

    test("opens the menu of a song of the queue with its button", async ({
        page,
    }) => {
        await page
            .locator("[data-part='app'] a[href='/now-playing']")
            .filter({ visible: true })
            .tap();
        const entry = part(page, "queue-item").first();
        await entry.locator("[data-part='btn-item-menu']").tap();
        await expectSongMenu(page, {
            place: "queue",
            placeEntries: [
                "move-next",
                "move-up",
                "move-down",
                "remove-from-queue",
            ],
        });
        await closeMenu(page);
    });
});
