import {
    expect,
    test,
    type APIRequestContext,
    type Locator,
    type Page,
} from "./helpers/test";
import {
    createUser,
    deleteUser,
    findAlbumId,
    findTrackId,
    uniqueSuffix,
    type TestUser,
} from "./helpers/api";
import { homeUrl, profileTile } from "./helpers/navigation";
import { emptyStorageState } from "./helpers/storage";

// The thumbs down of songs with the synthetic test media of scripts/generate-media.sh: E2E Album
// holds First Song and Second Song, Loose Song lies in the root, Video Only has no audio. The
// thumbs down belongs to a profile, so every test selects its own new profile.
test.use({ storageState: emptyStorageState, locale: "en-US" });

let user: TestUser;

test.beforeEach(async ({ page, request }) => {
    user = await createUser(request, `Critic ${uniqueSuffix()}`);
    await page.goto("/profiles");
    await profileTile(page, user.name).click();
    await expect(page).toHaveURL(homeUrl);
});

test.afterEach(async ({ request }) => {
    await deleteUser(request, user.id);
});

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`);
}

async function trackState(
    request: APIRequestContext,
    id: string,
): Promise<{ isFavorite: boolean; isDisliked: boolean }> {
    const session = await request.post("/api/v1/sessions", {
        data: { profileId: user.id },
    });
    expect(session.status()).toBe(201);
    const response = await request.get(`/api/v1/tracks/${id}`, {
        headers: { Authorization: `Bearer ${(await session.json()).token}` },
    });
    expect(response.status()).toBe(200);
    const track = await response.json();
    return { isFavorite: track.isFavorite, isDisliked: track.isDisliked };
}

/** Opens Now Playing without loading the page again, so the player keeps its queue. */
async function openNowPlaying(page: Page): Promise<void> {
    await page
        .locator("[data-part='app'] a[href='/now-playing']")
        .filter({ visible: true })
        .click();
    await expect(page).toHaveURL(/\/now-playing$/);
}

/** Titles of the queue the user chose, without the songs autoplay adds after them. */
function queueTitles(page: Page): Locator {
    return page.locator(
        "[data-part='app'] [data-part='queue-item']:not([data-state~='autoplay']) " +
            "[data-part='queue-item-title']",
    );
}

test("heart and thumbs down of a song exclude each other and go back with one tap", async ({
    page,
    request,
}) => {
    const secondSong = await findTrackId(request, "Second Song");
    await page.goto(`/library/tracks/${secondSong}`);
    const view = part(page, "view");
    const heart = view.locator(
        "[data-part='btn-favorite'][data-item='favorite']",
    );
    const thumbsDown = view.locator(
        "[data-part='btn-dislike'][data-item='dislike']",
    );
    await expect(thumbsDown).toHaveAttribute("aria-pressed", "false");

    await heart.click();
    await expect(heart).toHaveAttribute("aria-pressed", "true");
    await expect
        .poll(() => trackState(request, secondSong))
        .toEqual({
            isFavorite: true,
            isDisliked: false,
        });

    // The thumbs down takes the heart back.
    await thumbsDown.click();
    await expect(thumbsDown).toHaveAttribute("aria-pressed", "true");
    await expect(thumbsDown).toHaveAttribute("data-state", "on");
    await expect(heart).toHaveAttribute("aria-pressed", "false");
    await expect
        .poll(() => trackState(request, secondSong))
        .toEqual({
            isFavorite: false,
            isDisliked: true,
        });

    // After loading the page again, the song keeps its thumbs down.
    await page.reload();
    await expect(thumbsDown).toHaveAttribute("aria-pressed", "true");

    // And the heart takes the thumbs down back.
    await heart.click();
    await expect(heart).toHaveAttribute("aria-pressed", "true");
    await expect(thumbsDown).toHaveAttribute("aria-pressed", "false");
    await expect
        .poll(() => trackState(request, secondSong))
        .toEqual({
            isFavorite: true,
            isDisliked: false,
        });

    // One more tap on the heart takes it back as well.
    await heart.click();
    await expect
        .poll(() => trackState(request, secondSong))
        .toEqual({
            isFavorite: false,
            isDisliked: false,
        });
});

test("gives the thumbs down in the song list and from the menu of a song", async ({
    page,
    request,
}, testInfo) => {
    test.skip(
        testInfo.project.name !== "chromium",
        "Hover, right click and the list of the desktop",
    );
    const firstSong = await findTrackId(request, "First Song");
    await page.goto("/library/songs");
    const row = part(page, "list-row").filter({ hasText: "First Song" });
    const thumbsDown = row.locator(
        "[data-column='favorite'] [data-part='btn-dislike']",
    );
    const heart = row.locator(
        "[data-column='favorite'] [data-part='btn-favorite']",
    );

    await row.hover();
    await thumbsDown.click();
    await expect(thumbsDown).toHaveAttribute("aria-pressed", "true");
    await expect
        .poll(async () => (await trackState(request, firstSong)).isDisliked)
        .toBe(true);
    // The click gives the thumbs down only, it does not open or play the song.
    await expect(page).toHaveURL(/\/library\/songs$/);
    // A thumbs down does not make the song part of "my music".
    await part(page, "scope-switch").locator("[data-item='my-music']").click();
    await expect(part(page, "list-row")).toHaveCount(0);
    await part(page, "scope-switch").locator("[data-item='all-music']").click();

    await row.click({ button: "right" });
    const entry = page.locator(
        "[data-part='context-menu'] [data-item='dislike']",
    );
    await expect(entry).toHaveText("Take back the thumbs down");
    await entry.click();
    await expect(thumbsDown).toHaveAttribute("aria-pressed", "false");
    await expect
        .poll(async () => (await trackState(request, firstSong)).isDisliked)
        .toBe(false);

    await heart.click();
    await expect(heart).toHaveAttribute("aria-pressed", "true");
    await row.click({ button: "right" });
    await expect(entry).toHaveText("Give a thumbs down");
    await entry.click();
    await expect(heart).toHaveAttribute("aria-pressed", "false");
    await expect
        .poll(() => trackState(request, firstSong))
        .toEqual({
            isFavorite: false,
            isDisliked: true,
        });
});

test("shuffle all leaves out the song with the thumbs down, the album still plays it", async ({
    page,
    request,
}) => {
    const firstSong = await findTrackId(request, "First Song");
    await page.goto(`/library/tracks/${firstSong}`);
    await part(page, "view")
        .locator("[data-part='btn-dislike'][data-item='dislike']")
        .click();
    await expect
        .poll(async () => (await trackState(request, firstSong)).isDisliked)
        .toBe(true);

    await page.goto("/library/songs");
    const shuffleAll = part(page, "library-actions").locator(
        "[data-item='shuffle-all']",
    );
    await expect(shuffleAll).toHaveText("Shuffle all");
    await shuffleAll.click();
    await expect(part(page, "now-playing-mini")).toBeVisible();
    await openNowPlaying(page);
    // Every song with audio but the one with the thumbs down, in the order of the draw.
    await expect
        .poll(async () => (await queueTitles(page).allTextContents()).sort())
        .toEqual(["Loose Song", "Second Song"]);

    // An album plays every song, also shuffled and also the one with the thumbs down.
    await page.goto(
        `/library/albums/${await findAlbumId(request, "E2E Album")}`,
    );
    await part(page, "detail-actions").locator("[data-item='shuffle']").click();
    await openNowPlaying(page);
    await expect
        .poll(async () => (await queueTitles(page).allTextContents()).sort())
        .toEqual(["First Song", "Second Song"]);
});
