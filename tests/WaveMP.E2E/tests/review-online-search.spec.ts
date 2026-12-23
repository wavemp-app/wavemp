import { expect, test, type Locator, type Page } from "./helpers/test";
import {
    adminHeaders,
    findTrackId,
    updateLibrarySettings,
    updateTrackMetadata,
} from "./helpers/api";

// The page of a song of the review inbox: the online search of the song with search terms the
// admin changes, and "Save", which writes like "Save and mark as reviewed" but stays on the song.
// The tests never reach MusicBrainz: the answers of the search and of Apply are simulated in the
// browser (see online-search.spec.ts for the search itself).

function dialog(page: Page): Locator {
    return page.locator("[data-part='dialog'][data-item='online-search']");
}

function terms(page: Page): Locator {
    return dialog(page).locator("[data-part='online-search-form']");
}

function term(page: Page, field: string): Locator {
    return terms(page).locator(
        `[data-part='field'][data-field='${field}'] input`,
    );
}

async function openSong(page: Page, id: string, title: string): Promise<void> {
    await page.goto(`/admin/review/${id}`);
    await expect(
        page.locator("[data-part='app'] [data-part='detail-title']"),
    ).toHaveText(title);
    await expect(
        page.locator("[data-part='field'][data-field='title'] input"),
    ).toHaveValue(title);
}

test("looks a song of the review inbox up online by changed terms and applies the match", async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, "Loose Song");
    const searches: URL[] = [];
    await page.route("**/api/v1/tracks/*/online-matches*", (route) => {
        const url = new URL(route.request().url());
        searches.push(url);
        const adjusted = url.searchParams.has("title");
        return route.fulfill({
            json: {
                current: {
                    trackId: id,
                    status: "Editable",
                    title: "Loose Song",
                    artist: null,
                    album: null,
                    albumArtist: null,
                    year: null,
                    trackNumber: null,
                    discNumber: null,
                    genre: null,
                },
                terms: adjusted
                    ? {
                          title: url.searchParams.get("title"),
                          artist: url.searchParams.get("artist") || null,
                          album: url.searchParams.get("album") || null,
                      }
                    : { title: "Loose Song", artist: null, album: null },
                matches: adjusted
                    ? [
                          {
                              recordingId:
                                  "d1a2b3c4-0000-4000-8000-000000000001",
                              release: null,
                              agreement: 97,
                              title: "Real Song",
                              artist: "Real Artist",
                              album: "Real Album",
                              albumArtist: "Real Artist",
                              year: 2003,
                              trackNumber: 2,
                              discNumber: 1,
                              genre: "Pop",
                          },
                      ]
                    : [],
            },
        });
    });
    let applied: unknown;
    await page.route("**/api/v1/tracks/*/online-metadata", (route) => {
        applied = route.request().postDataJSON();
        return route.fulfill({ json: { cover: "None" } });
    });

    await openSong(page, id, "Loose Song");
    const metadata = page.locator(
        "[data-part='section'][data-item='metadata']",
    );
    await metadata.locator("[data-item='search-online']").click();
    await expect(dialog(page)).toBeVisible();

    // The first search goes by the tags; the form shows what it searched by.
    await expect(term(page, "title")).toHaveValue("Loose Song");
    await expect(term(page, "artist")).toHaveValue("");
    await expect(term(page, "album")).toHaveValue("");
    await expect(dialog(page).locator("[data-part='alert']")).toHaveText(
        "MusicBrainz knows no match. Change the search terms and search again.",
    );
    expect(searches[0]?.search).toBe("");

    await term(page, "title").fill("Real Song");
    await term(page, "artist").fill("Real Artist");
    await terms(page).locator("[data-item='search']").click();

    const match = dialog(page).locator("[data-part='online-match']");
    await expect(match).toHaveCount(1);
    expect(searches.at(-1)?.searchParams.get("title")).toBe("Real Song");
    expect(searches.at(-1)?.searchParams.get("artist")).toBe("Real Artist");
    expect(searches.at(-1)?.searchParams.get("album")).toBe("");
    await expect(term(page, "artist")).toHaveValue("Real Artist");
    const title = dialog(page).locator(
        "[data-part='online-compare-row'][data-field='title']",
    );
    await expect(title).toHaveAttribute("data-state", "different");
    await title.locator("input").check();
    await expect(
        dialog(page).locator(
            "[data-part='online-compare-row'][data-field='artist'] input",
        ),
    ).toBeChecked();

    await dialog(page).locator("[data-item='apply']").click();
    await expect(
        dialog(page).locator("[data-part='online-search']"),
    ).toHaveAttribute("data-state", "applied");
    expect(applied).toEqual({
        tags: expect.objectContaining({
            title: "Real Song",
            artist: "Real Artist",
            album: "Real Album",
        }),
        coverReleaseId: null,
    });
    await dialog(page)
        .locator("[data-part='dialog-footer'] [data-part='button']")
        .click();
    await expect(dialog(page)).toBeHidden();
    await expect(page).toHaveURL(new RegExp(`/admin/review/${id}$`));
});

test("Save writes the tags and stays on the song without marking it", async ({
    page,
    request,
    cleanup,
}, testInfo) => {
    test.skip(
        testInfo.project.name !== "chromium",
        "Writes a file; runs in one project only",
    );

    test.slow();
    const id = await findTrackId(request, "First Song");
    // Without the file watcher, the write starts no scan that could meet the scan tests.
    await updateLibrarySettings(request, { fileWatcherEnabled: false });
    cleanup(() => updateLibrarySettings(request, { fileWatcherEnabled: true }));
    cleanup(() => updateTrackMetadata(request, id, { mood: null }));
    const reviews: string[] = [];
    page.on("request", (sent) => {
        if (
            sent.method() !== "GET" &&
            sent.url().includes(`/tracks/${id}/review`)
        ) {
            reviews.push(sent.url());
        }
    });

    await openSong(page, id, "First Song");
    const actions = page.locator("[data-part='review-actions']");
    await expect(
        actions.locator("[data-item='save-and-review']"),
    ).toHaveAttribute("data-variant", "primary");
    await expect(actions.locator("[data-item='save']")).not.toHaveAttribute(
        "data-variant",
        "primary",
    );

    await page
        .locator("[data-part='field'][data-field='mood'] input")
        .fill("E2E Review Save");
    await actions.locator("[data-item='save']").click();

    const result = page.locator("[data-part='alert'][data-item='save-result']");
    await expect(result).toHaveText("The changes are saved.");
    await expect(result).toHaveAttribute("data-state", "success");
    await expect(page).toHaveURL(new RegExp(`/admin/review/${id}$`));
    const response = await request.get(`/api/v1/tracks/${id}`, {
        headers: await adminHeaders(request),
    });
    expect(response.status()).toBe(200);
    expect((await response.json()).mood).toBe("E2E Review Save");

    await actions.locator("[data-item='save']").click();
    await expect(result).toHaveText("Nothing has changed.");
    await expect(result).toHaveAttribute("data-state", "info");
    await expect(page).toHaveURL(new RegExp(`/admin/review/${id}$`));
    expect(reviews).toEqual([]);
});
