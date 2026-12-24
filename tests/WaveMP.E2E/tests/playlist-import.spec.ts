import {
    expect,
    test,
    type APIRequestContext,
    type Locator,
    type Page,
} from "./helpers/test";
import { adminHeaders, uniqueSuffix } from "./helpers/api";

// Imports a playlist file with the synthetic test media of scripts/generate-media.sh: E2E Album of
// E2E Artist holds First Song and Second Song. The file names First Song (in the library), a
// version of Second Song the library does not have (a possible match) and a song nobody has. Every
// run uses titles of its own, so the tests can run in parallel and again on the same server; the
// wanted songs a run leaves behind lose their last playlist with it and go with the next scan.

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`);
}

function openDialog(page: Page): Locator {
    return page.locator(
        "[data-part='dialog'][open][data-item='playlist-import']",
    );
}

function playlistFile(suffix: string): Buffer {
    return Buffer.from(
        [
            "#EXTM3U",
            "#EXTINF:-1,E2E Artist - First Song",
            "Somewhere/Else/First Song.mp3",
            `#EXTINF:-1,E2E Artist - Second Song (Demo ${suffix})`,
            `Somewhere/Else/Second Song Demo ${suffix}.mp3`,
            `#EXTINF:183,E2E Nobody - Never Released ${suffix}`,
            `Somewhere/Else/Never Released ${suffix}.mp3`,
            "",
        ].join("\n"),
        "utf8",
    );
}

async function deletePlaylists(
    request: APIRequestContext,
    name: string,
): Promise<void> {
    const headers = await adminHeaders(request);
    const response = await request.get(
        `/api/v1/me/playlists?limit=100&q=${encodeURIComponent(name)}`,
        { headers },
    );
    expect(response.status()).toBe(200);
    for (const playlist of (await response.json()).items as {
        id: string;
        name: string;
    }[]) {
        if (playlist.name === name) {
            await request.delete(`/api/v1/me/playlists/${playlist.id}`, {
                headers,
            });
        }
    }
}

async function expectNoHorizontalScroll(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () =>
            document.documentElement.scrollWidth -
            document.documentElement.clientWidth,
    );
    expect(overflow).toBeLessThanOrEqual(1);
}

function wantedItem(page: Page, title: string): Locator {
    return part(page, "wanted-item").filter({
        has: page.locator(`[data-part='wanted-title']`, { hasText: title }),
    });
}

test("imports a playlist and keeps the songs without file as wanted songs", async ({
    page,
    request,
    cleanup,
}) => {
    const suffix = uniqueSuffix();
    const name = `E2E Import ${suffix}`;
    cleanup(() => deletePlaylists(request, name));
    await page.goto("/playlists");
    await page
        .locator("[data-part='app'] [data-item='import-playlists']")
        .click();
    const dialog = openDialog(page);
    await expect(dialog).toBeVisible();
    await expect(
        dialog.locator("[data-part='import-source']"),
    ).toBeVisible();

    await dialog.locator("[data-field='playlist-file']").setInputFiles({
        name: "road-trip.m3u",
        mimeType: "audio/x-mpegurl",
        buffer: playlistFile(suffix),
    });

    const flow = dialog.locator("[data-part='playlist-import']");
    await expect(flow).toHaveAttribute("data-state", "preview");
    await expect(dialog.locator("[data-item='playlist-file']")).toHaveText(
        "road-trip.m3u: M3U playlist, playlists: 1",
    );
    const badges = dialog.locator(
        "[data-part='import-counts'] > [data-part='badge']",
    );
    await expect(badges).toHaveText([
        "In the library: 1",
        "Wanted: 2",
        "Possible matches: 1",
    ]);
    await expect(dialog.locator("[data-part='import-song']")).toHaveCount(
        3,
    );
    await expect(
        dialog
            .locator("[data-part='import-song']")
            .evaluateAll((songs) =>
                songs.map((song) => song.getAttribute("data-state")),
            ),
    ).resolves.toEqual(["in-library", "wanted possible-match", "wanted"]);
    await expectNoHorizontalScroll(page);

    await dialog
        .locator("[data-field='import-playlist-name'] input")
        .fill(name);
    await dialog
        .locator(
            "[data-part='dialog-footer'] [data-item='import-playlists']",
        )
        .click();
    await expect(flow).toHaveAttribute("data-state", "done");
    await expect(
        dialog.locator("[data-part='import-result']"),
    ).toContainText("In the library: 1, wanted: 2");
    await dialog.locator("[data-part='import-result'] a").click();

    // The playlist keeps all three songs in their order; the two without file are greyed out.
    await expect(page).toHaveURL(/\/playlists\/[^/]+$/);
    const rows = part(page, "list-row");
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(0)).not.toHaveAttribute("data-state", /wanted/);
    await expect(rows.nth(1)).toHaveAttribute("data-state", "wanted");
    await expect(rows.nth(2)).toHaveAttribute("data-state", "wanted");
    await expect(
        rows.nth(2).locator("[data-part='wanted-mark']"),
    ).toHaveAttribute("title", "Not in the library yet");
    await expect(
        part(page, "meta-item")
            .and(page.locator("[data-field='wanted']"))
            .locator("[data-part='meta-value']"),
    ).toHaveText("2");
    const playlistUrl = page.url();

    // The admin reaches the wanted songs from the review inbox and sees who wants them and that
    // the library may have one of them. The list changes only once the search has loaded.
    await page.goto("/admin/review");
    await part(page, "form-note")
        .and(page.locator("[data-item='wanted-songs']"))
        .locator("[data-item='open-wanted']")
        .click();
    await expect(page).toHaveURL(/\/admin\/wanted$/);
    await expect(
        part(page, "admin-nav-item").and(
            page.locator("[data-item='admin-review']"),
        ),
    ).toHaveAttribute("aria-current", "page");
    const searched = page.waitForResponse(
        (response) =>
            new URL(response.url()).pathname === "/api/v1/wanted-tracks" &&
            new URL(response.url()).searchParams.get("q") === suffix,
    );
    await part(page, "wanted-filters")
        .locator("input[type='search']")
        .fill(suffix);
    await searched;
    const demo = wantedItem(page, `Second Song (Demo ${suffix})`);
    const never = wantedItem(page, `Never Released ${suffix}`);
    await expect(demo).toHaveAttribute(
        "data-state",
        "wanted possible-match",
    );
    await expect(never).toHaveAttribute("data-state", "wanted");
    await expect(never.locator("[data-part='wanted-wish']")).toContainText(
        name,
    );
    await expect(
        demo.locator(
            "[data-part='wanted-compare-row'][data-field='title'] td[data-side='library']",
        ),
    ).toHaveText("Second Song");
    await expectNoHorizontalScroll(page);

    await never.locator("[data-item='decline-wanted']").click();
    await expect(never).toHaveAttribute("data-state", "declined");
    await expect(
        never.locator("[data-part='badge'][data-state='declined']"),
    ).toHaveText("Will not be added");

    await demo.locator("[data-item='confirm-match']").click();
    await expect(demo).toHaveCount(0);

    // The confirmed song now plays from the library; the declined one shows its red mark.
    await page.goto(playlistUrl);
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(1)).not.toHaveAttribute("data-state", /wanted/);
    await expect(
        rows.nth(1).locator("[data-column='title'] > [data-part='label']"),
    ).toHaveText("Second Song");
    await expect(rows.nth(2)).toHaveAttribute(
        "data-state",
        "wanted declined",
    );
    await expect(
        rows.nth(2).locator("[data-part='wanted-mark']"),
    ).toHaveAttribute("title", "Will not be added to the library");
});

/** A table in the column layout of the example export of Soundiiz; the rows are synthetic. */
function exportTable(suffix: string): Buffer {
    return Buffer.from(
        [
            "title,artist,album,isrc,platform,trackId,duration,addedDate,addedBy,url",
            "First Song,E2E Artist,E2E Album,,deezer,1,3s,,,",
            `Never Released ${suffix},E2E Nobody,,,deezer,2,183s,,,`,
            "",
        ].join("\n"),
        "utf8",
    );
}

test("maps the columns of a table with a preset and a live preview", async ({
    page,
    request,
    cleanup,
}) => {
    const suffix = uniqueSuffix();
    const name = `E2E Table ${suffix}`;
    cleanup(() => deletePlaylists(request, name));
    await page.goto("/playlists");
    await page
        .locator("[data-part='app'] [data-item='import-playlists']")
        .click();
    const dialog = openDialog(page);
    await dialog.locator("[data-field='playlist-file']").setInputFiles({
        name: "deezer-export.csv",
        mimeType: "text/csv",
        buffer: exportTable(suffix),
    });

    const flow = dialog.locator("[data-part='playlist-import']");
    await expect(flow).toHaveAttribute("data-state", "mapping");
    await expect(dialog).toHaveAttribute("data-state", "mapping");
    await expect(dialog.locator("[data-item='playlist-file']")).toHaveText(
        "deezer-export.csv: CSV file, rows: 2",
    );
    await expect(dialog.locator("[data-item='detected-presets']")).toHaveText(
        "Detected from the column names: Soundiiz",
    );
    const preset = dialog.locator("[data-field='mapping-preset'] select");
    await expect(preset).toHaveValue("soundiiz");
    const headings = dialog.locator("[data-part='mapping-table-heading']");
    await expect(headings).toHaveCount(10);
    await expect(
        headings.locator("[data-part='field'] > [data-part='label']"),
    ).toHaveText([
        "title",
        "artist",
        "album",
        "isrc",
        "platform",
        "trackId",
        "duration",
        "addedDate",
        "addedBy",
        "url",
    ]);
    await expect(headings.nth(5)).toHaveAttribute("data-state", "ignored");
    const preview = dialog.locator(
        "[data-part='mapping-preview'] [data-part='list-row']",
    );
    await expect(
        preview.locator("[data-column='title'] > [data-part='label']"),
    ).toHaveText(["First Song", `Never Released ${suffix}`]);
    await expect(dialog.locator("[data-item='mapping-counts']")).toHaveText(
        "Songs: 2, playlists: 1",
    );

    // A changed column leaves the preset; the server reads the table again for the preview.
    await headings.nth(5).locator("select").selectOption("TrackNumber");
    await expect(preset).toHaveValue("");
    await expect(headings.nth(5)).toHaveAttribute("data-field", "TrackNumber");
    await headings.nth(0).locator("select").selectOption("Ignore");
    await expect(
        dialog.locator("[data-item='mapping-problem']"),
    ).toHaveText("Choose the column with the titles of the songs.");
    const compare = dialog.locator(
        "[data-part='dialog-footer'] [data-item='continue-import']",
    );
    await expect(compare).toBeDisabled();
    await headings.nth(0).locator("select").selectOption("Title");
    await expect(dialog.locator("[data-item='mapping-problem']")).toHaveCount(
        0,
    );
    await expect(preview).toHaveCount(2);
    await expectNoHorizontalScroll(page);

    await compare.click();
    await expect(flow).toHaveAttribute("data-state", "preview");
    await expect(
        dialog.locator("[data-part='import-counts'] > [data-part='badge']"),
    ).toHaveText(["In the library: 1", "Wanted: 1"]);
    await dialog
        .locator("[data-part='dialog-footer'] [data-item='back-to-mapping']")
        .click();
    await expect(flow).toHaveAttribute("data-state", "mapping");
    await expect(headings.nth(5)).toHaveAttribute("data-field", "TrackNumber");
    await compare.click();
    await expect(flow).toHaveAttribute("data-state", "preview");

    await dialog
        .locator("[data-field='import-playlist-name'] input")
        .fill(name);
    await dialog
        .locator(
            "[data-part='dialog-footer'] [data-item='import-playlists']",
        )
        .click();
    await expect(flow).toHaveAttribute("data-state", "done");
    await expect(
        dialog.locator("[data-part='import-result']"),
    ).toContainText("In the library: 1, wanted: 1");
});
