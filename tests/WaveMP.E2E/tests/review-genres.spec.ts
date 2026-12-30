import { expect, test, type Locator, type Page, type Route } from "./helpers/test";
import { findTrackId } from "./helpers/api";

// The proposed genres of the review inbox. The test never reaches MusicBrainz, Last.fm or Discogs
// and writes no file: the list of the inbox with its proposals and the answers of applying and
// dismissing them are simulated in the browser, like the server answers them (applying answers with
// the written songs as the inbox lists them now), and so is the setting that switches the lookup
// on; everything else comes from the instance.

interface Proposed {
    readonly id: string;
    readonly title: string;
    readonly genre: string;
    readonly source: string;
}

function rows(page: Page): Locator {
    return page.locator("[data-part='app'] [data-part='review-item']");
}

function row(page: Page, title: string): Locator {
    return rows(page).filter({ hasText: title });
}

/** A song of the inbox; once its genre was written, the server lists it without the missing genre. */
function reviewItem(song: Proposed, written = false): unknown {
    return {
        trackId: song.id,
        title: song.title,
        artist: null,
        album: null,
        directoryPath: "",
        baseName: song.title,
        hasAudio: true,
        hasVideo: false,
        hasCover: false,
        firstSeenAt: "2026-12-29T08:00:00Z",
        missingTags: written ? ["Year"] : ["Year", "Genre"],
        songSegmentNotice: null,
        status: "Unreviewed",
        reviewedAt: null,
        reviewedBy: null,
        possibleMatchCount: 0,
        genreProposal: written
            ? null
            : {
                  genre: song.genre,
                  source: song.source,
                  identification: "Search",
                  lookedUpAt: "2026-12-29T08:00:00Z",
              },
    };
}

/** The settings of the online search of the instance, with the lookup of missing genres on or off. */
async function simulateLookupSetting(page: Page, enabled: boolean): Promise<void> {
    await page.route("**/api/v1/settings/online-metadata", async (route: Route) => {
        if (route.request().method() !== "GET") {
            return route.fallback();
        }
        const response = await route.fetch();
        const settings = (await response.json()) as Record<string, unknown>;
        return route.fulfill({ response, json: { ...settings, genreLookupEnabled: enabled } });
    });
}

test("shows proposed genres with their source and applies one and many", async ({
    page,
    request,
}, testInfo) => {
    const songs: Proposed[] = [
        {
            id: await findTrackId(request, "First Song"),
            title: "First Song",
            genre: "Grunge",
            source: "MusicBrainzRecording",
        },
        {
            id: await findTrackId(request, "Loose Song"),
            title: "Loose Song",
            genre: "Shoegaze",
            source: "LastFmArtist",
        },
        {
            id: await findTrackId(request, "Second Song"),
            title: "Second Song",
            genre: "Dream pop",
            source: "Discogs",
        },
    ];
    await simulateLookupSetting(page, true);
    const listed: URL[] = [];
    await page.route("**/api/v1/track-reviews?*", (route: Route) => {
        listed.push(new URL(route.request().url()));
        return route.fulfill({
            json: {
                items: songs.map((song) => reviewItem(song)),
                total: songs.length,
                offset: 0,
                limit: 100,
            },
        });
    });
    const applied: string[][] = [];
    await page.route("**/api/v1/genre-proposals/applications", (route: Route) => {
        const ids = (route.request().postDataJSON() as { trackIds: string[] }).trackIds;
        applied.push(ids);
        return route.fulfill({
            json: {
                appliedCount: ids.length,
                skippedCount: 0,
                tracks: ids.map((trackId) => ({
                    trackId,
                    outcome: "Applied",
                    genre: songs.find((song) => song.id === trackId)?.genre,
                })),
                reviews: songs
                    .filter((song) => ids.includes(song.id))
                    .map((song) => reviewItem(song, true)),
            },
        });
    });

    await page.goto("/admin/review");
    await page
        .locator("[data-item='review-filter'] [data-item='genre-proposals']")
        .click();
    await expect.poll(() => listed.at(-1)?.searchParams.get("genreProposals")).toBe("true");

    // The lookup is on: its button is offered. The button shows as well while the setting is not
    // read yet, so the state says that the answer arrived.
    await expect(
        page.locator("[data-part='view-actions'][data-item='genre-lookup']"),
    ).toHaveAttribute("data-state", "on");
    await expect(page.locator("[data-item='look-up-genres']")).toBeVisible();
    await expect(page.locator("[data-item='genre-lookup-off']")).toHaveCount(0);

    // Each song shows its proposal with the source it comes from.
    const first = row(page, "First Song").locator("[data-part='genre-proposal']");
    await expect(first.locator("[data-field='genre']")).toHaveText("Suggested genre: Grunge");
    await expect(first.locator("[data-field='genre-source']")).toHaveText(
        "From MusicBrainz (song)",
    );
    await expect(first).toHaveAttribute("data-state", "music-brainz-recording");
    await expect(
        row(page, "Loose Song").locator("[data-field='genre-source']"),
    ).toHaveText("From Last.fm (artist tags)");
    await expect(
        row(page, "Second Song").locator("[data-field='genre-source']"),
    ).toHaveText("From Discogs");
    await page.screenshot({
        path: testInfo.outputPath("genre-proposals.png"),
        fullPage: true,
    });
    await row(page, "Loose Song").screenshot({
        path: testInfo.outputPath("genre-proposal-row.png"),
    });

    // One song.
    await first.locator("[data-item='apply-genre']").click();
    await expect(page.locator("[data-item='genre-notice']")).toHaveText(
        "Genres written: 1. Skipped: 0.",
    );
    expect(applied).toEqual([[songs[0]!.id]]);
    await expect(row(page, "First Song")).toHaveAttribute("data-state", /genre-applied/);
    await expect(
        row(page, "First Song").locator("[data-part='badge'][data-state='genre-applied']"),
    ).toHaveText("Genre applied: Grunge");
    await expect(row(page, "First Song").locator("[data-part='genre-proposal']")).toHaveCount(0);
    // The row shows the song as the server answered: the genre is no longer missing.
    const tags = row(page, "First Song").locator("[data-part='review-tags']");
    await expect(tags).toContainText("Year");
    await expect(tags).not.toContainText("Genre");
    await expect(row(page, "Loose Song").locator("[data-part='review-tags']")).toContainText("Genre");
    await row(page, "First Song").screenshot({
        path: testInfo.outputPath("genre-applied-row.png"),
    });

    // Many songs at once: the selected songs that still show a proposal.
    await page
        .locator("[data-part='review-bulk'] input[type='checkbox']")
        .check();
    const bulk = page.locator("[data-item='apply-selected-genres']");
    await expect(bulk).toHaveText("Apply genre suggestions (2)");
    await bulk.click();
    await expect(page.locator("[data-item='genre-notice']")).toHaveText(
        "Genres written: 2. Skipped: 0.",
    );
    expect(applied.at(-1)?.toSorted()).toEqual([songs[1]!.id, songs[2]!.id].toSorted());
    await expect(page.locator("[data-part='app'] [data-part='genre-proposal']")).toHaveCount(0);
    await expect(rows(page).locator("[data-part='review-tags']")).toHaveCount(3);
    for (const tagsOfSong of await rows(page).locator("[data-part='review-tags']").all()) {
        await expect(tagsOfSong).not.toContainText("Genre");
    }
    await expect(bulk).toBeDisabled();
    await page.screenshot({
        path: testInfo.outputPath("genre-proposals-applied.png"),
        fullPage: true,
    });
});

test("dismisses a proposed genre", async ({ page, request }) => {
    const song: Proposed = {
        id: await findTrackId(request, "Loose Song"),
        title: "Loose Song",
        genre: "Shoegaze",
        source: "MusicBrainzArtist",
    };
    await page.route("**/api/v1/track-reviews?*", (route: Route) =>
        route.fulfill({ json: { items: [reviewItem(song)], total: 1, offset: 0, limit: 100 } }),
    );
    const dismissed: string[] = [];
    await page.route("**/api/v1/tracks/*/genre-proposal", (route: Route) => {
        dismissed.push(`${route.request().method()} ${new URL(route.request().url()).pathname}`);
        return route.fulfill({ status: 204 });
    });

    await page.goto("/admin/review");
    const proposal = row(page, "Loose Song").locator("[data-part='genre-proposal']");
    await expect(proposal.locator("[data-field='genre-source']")).toHaveText(
        "From MusicBrainz (artist)",
    );
    await proposal.locator("[data-item='dismiss-genre']").click();

    await expect(proposal).toHaveCount(0);
    expect(dismissed).toEqual([`DELETE /api/v1/tracks/${song.id}/genre-proposal`]);
});

test("points to the setting instead of the lookup while it is switched off", async ({
    page,
}, testInfo) => {
    await simulateLookupSetting(page, false);
    let started = false;
    await page.route("**/api/v1/jobs/genre-lookup/runs", (route: Route) => {
        started = true;
        return route.fallback();
    });

    await page.goto("/admin/review");
    const note = page.locator("[data-part='form-note'][data-item='genre-lookup-off']");
    await expect(note).toHaveAttribute("data-state", "off");
    await expect(note).toContainText("The lookup of missing genres is switched off");
    await expect(page.locator("[data-item='look-up-genres']")).toHaveCount(0);
    await note.screenshot({ path: testInfo.outputPath("genre-lookup-off.png") });
    await page.screenshot({
        path: testInfo.outputPath("genre-lookup-off-page.png"),
        fullPage: true,
    });

    await note.locator("[data-item='open-genre-lookup-settings']").click();
    await expect(page).toHaveURL(/\/admin\/library#online-metadata$/);
    // Unchecked and locked while the settings load: enabled, the box shows the answer.
    const lookupSetting = page.locator("[data-field='genre-lookup-enabled'] input");
    await expect(lookupSetting).toBeEnabled();
    await expect(lookupSetting).not.toBeChecked();
    expect(started).toBe(false);
});
