import {
    expect,
    test,
    type APIRequestContext,
    type Locator,
    type Page,
} from "./helpers/test";
import {
    adminHeaders,
    findTrackId,
    updateLibrarySettings,
    updateTrackMetadata,
} from "./helpers/api";
import { expectLoadedView, watchViewLoads } from "./helpers/loadedView";

// The review inbox of the admins with the synthetic test media of scripts/generate-media.sh. Sorted
// by title, the inbox starts with First Song, Loose Song and Second Song (all with an audio file),
// followed by Video Only. "Save and mark as reviewed" without changes writes no file.
// The tests of this file run one after the other: they put the songs back into the inbox and
// review them, which the others would see, and the batch editor and "Save" both write the mood of
// Second Song and remove it again.
test.describe.configure({ mode: "default" });

function part(page: Page, name: string): Locator {
    return page.locator(`[data-part='app'] [data-part='${name}']`);
}

function inboxButton(page: Page): Locator {
    return page.locator(
        "[data-part='app'] > [data-part='header'] > [data-part='btn-review-inbox']",
    );
}

async function trackIds(request: APIRequestContext): Promise<string[]> {
    const response = await request.get("/api/v1/tracks?limit=100", {
        headers: await adminHeaders(request),
    });
    expect(response.status()).toBe(200);
    return ((await response.json()).items as { id: string }[]).map(
        (track) => track.id,
    );
}

/** Puts every song back into the review inbox. */
async function resetReviews(request: APIRequestContext): Promise<void> {
    const response = await request.post("/api/v1/track-reviews/batch", {
        data: { trackIds: await trackIds(request), status: "Unreviewed" },
        headers: await adminHeaders(request),
    });
    expect(response.status(), await response.text()).toBe(200);
}

async function unreviewedCount(request: APIRequestContext): Promise<number> {
    const response = await request.get("/api/v1/track-reviews/summary", {
        headers: await adminHeaders(request),
    });
    expect(response.status()).toBe(200);
    return (await response.json()).unreviewedCount;
}

async function expectNoHorizontalScroll(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () =>
            document.documentElement.scrollWidth -
            document.documentElement.clientWidth,
    );
    expect(overflow).toBeLessThanOrEqual(1);
}

test("shows the review inbox to admins in the header and the administration", async ({
    page,
}) => {
    await page.goto("/library/songs");

    const button = inboxButton(page);
    await expect(button).toBeVisible();
    await expect(button.locator("[data-part='icon']")).toHaveAttribute(
        "data-icon",
        "review-inbox",
    );
    await button.click();

    await expect(page).toHaveURL(/\/admin\/review$/);
    await expect(
        page.locator("[data-part='view'][data-view='admin-review']"),
    ).toBeVisible();
    await expect(button).toHaveAttribute("aria-current", "page");
    await expect(
        part(page, "admin-nav-item").and(
            page.locator("[data-item='admin-review']"),
        ),
    ).toHaveAttribute("aria-current", "page");
    await expect(part(page, "review-filters")).toBeVisible();
    await expect(
        page.locator("[data-item='review-filter'][role='radiogroup']"),
    ).toBeVisible();
    await expect(
        page.locator("[data-item='review-sort'][role='radiogroup']"),
    ).toBeVisible();
    await expectNoHorizontalScroll(page);
});

test("reviews three songs in a row and counts the badge down", async ({
    page,
    request,
    cleanup,
}, testInfo) => {
    test.skip(
        testInfo.project.name !== "chromium",
        "Changes the review status; runs in one project only",
    );

    await resetReviews(request);
    const total = await unreviewedCount(request);
    expect(total).toBeGreaterThanOrEqual(4);

    cleanup(() => resetReviews(request));
    await page.goto("/admin/review");
    const badge = inboxButton(page).locator("[data-part='badge']");
    await expect(badge).toHaveText(String(total));

    await page.locator("[data-item='review-sort'] [data-item='title']").click();
    const items = part(page, "review-item");
    await expect(
        items.first().locator("[data-part='review-title']"),
    ).toHaveText("First Song");
    // The untagged song shows which tags its file lacks.
    await expect(
        items
            .filter({ hasText: "Loose Song" })
            .locator("[data-part='review-tags']"),
    ).toBeVisible();

    await items.first().locator("[data-part='review-title']").click();
    await expect(page).toHaveURL(/\/admin\/review\/[0-9a-f-]+$/);

    const titles = ["First Song", "Loose Song", "Second Song"];
    for (const [index, title] of titles.entries()) {
        await expect(part(page, "detail-title")).toHaveText(title);
        const editor = page.locator(
            "[data-part='field'][data-field='title'] input",
        );
        await expect(editor).toHaveValue(title);
        await expect(page.locator("[data-field='position']")).toHaveText(
            `Song ${index + 1} of ${total}`,
        );

        await page.locator("[data-item='save-and-review']").click();

        await expect(badge).toHaveText(String(total - index - 1));
    }

    // The next song opened in place of the last one: Video Only, which has no audio file to edit.
    await expect(part(page, "detail-title")).toHaveText("Video Only");
    await expect(page.locator("[data-item='save-and-review']")).toBeDisabled();
    expect(await unreviewedCount(request)).toBe(total - 3);

    // Back returns to the list, which marks the reviewed songs.
    await page.goBack();
    await expect(page).toHaveURL(/\/admin\/review$/);
    await expect(
        items.and(page.locator("[data-state~='reviewed']")),
    ).toHaveCount(3);
    await expect(items.first()).toHaveAttribute(
        "data-state",
        /(^| )reviewed( |$)/,
    );
});

test("edits two selected songs together and writes only the changed field", async ({
    page,
    request,
    cleanup,
}, testInfo) => {
    test.skip(
        testInfo.project.name !== "chromium",
        "Writes a file; runs in one project only",
    );

    // The save and the restore after it each write the file and read it again, which takes the
    // server a while on a busy machine.
    test.slow();
    await resetReviews(request);
    const id = await findTrackId(request, "Second Song");
    // Without the file watcher, the write starts no scan that could meet the scan tests.
    await updateLibrarySettings(request, { fileWatcherEnabled: false });
    cleanup(() => updateLibrarySettings(request, { fileWatcherEnabled: true }));
    cleanup(() => updateTrackMetadata(request, id, { mood: null }));

    await page.goto("/admin/review");
    await page.locator("[data-item='review-sort'] [data-item='title']").click();
    const items = part(page, "review-item");
    const second = items.filter({ hasText: "Second Song" });
    const video = items.filter({ hasText: "Video Only" });
    await second.locator("[data-part='file-path']").click();
    await video
        .locator("[data-part='file-path']")
        .click({ modifiers: ["ControlOrMeta"] });

    await expect(second).toHaveAttribute("data-state", /(^| )selected( |$)/);
    await expect(video).toHaveAttribute("data-state", /(^| )selected( |$)/);
    await expect(page.locator("[data-field='selected-count']")).toHaveText(
        "2 selected",
    );
    await page.locator("[data-item='edit-selected']").click();

    const editor = page.locator(
        "[data-part='section'][data-item='review-batch']",
    );
    await expect(editor).toBeVisible();
    await expect(part(page, "review-workspace")).toHaveAttribute(
        "data-state",
        "editing",
    );
    const tracks = editor.locator("[data-part='review-batch-track']");
    await expect(tracks.locator("[data-field='title']")).toHaveText([
        "Second Song",
        "Video Only",
    ]);
    await expect(tracks.nth(1).locator("[data-part='badge']")).toHaveAttribute(
        "data-state",
        "no-audio",
    );
    await expect(
        editor.locator("[data-part='field'][data-field='title']"),
    ).toHaveCount(0);
    const album = editor.locator("[data-part='field'][data-field='album']");
    await expect(album).toHaveAttribute("data-values", "different");
    await expect(album.locator("input")).toHaveAttribute(
        "placeholder",
        "Different values",
    );

    // The summary of the server follows the fields: numbering, then a new mood.
    const summary = editor.locator("[data-part='review-batch-summary']");
    await expect(summary).toHaveAttribute("data-state", "empty");
    const numbered = editor.locator(
        "[data-part='field'][data-field='number'] input",
    );
    await numbered.check();
    await expect(
        summary.locator("[data-part='review-batch-change']"),
    ).toHaveAttribute("data-field", "number");
    await numbered.uncheck();
    await expect(summary).toHaveAttribute("data-state", "empty");
    await editor
        .locator("[data-part='field'][data-field='mood'] input")
        .fill("E2E Batch Mood");
    await expect(
        summary.locator("[data-part='review-batch-change']"),
    ).toHaveText(["Mood (songs: 1)"]);
    await expect(summary.locator("[data-field='total']")).toHaveText(
        "Songs that change: 1 of 2",
    );

    await editor.locator("[data-item='save-batch']").click();

    await expect(
        editor.locator("[data-part='alert'][data-state='success']"),
    ).toContainText("Written: 1, unchanged: 0, skipped: 1.");
    await expect(second).toHaveAttribute("data-state", /(^| )edited( |$)/);
    await expect(summary).toHaveAttribute("data-state", "empty");
    const response = await request.get(`/api/v1/tracks/${id}`, {
        headers: await adminHeaders(request),
    });
    expect(response.status()).toBe(200);
    expect((await response.json()).mood).toBe("E2E Batch Mood");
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

    // Second Song has no mood in the test media, and no test of another file reads or writes its
    // mood; First Song keeps E2E Mood, which the tests of the library and the editor expect.
    test.slow();
    const id = await findTrackId(request, "Second Song");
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

    await page.goto(`/admin/review/${id}`);
    await expect(part(page, "detail-title")).toHaveText("Second Song");
    const mood = page.locator("[data-part='field'][data-field='mood'] input");
    await expect(mood).toHaveValue("");
    const actions = page.locator("[data-part='review-actions']");
    await expect(
        actions.locator("[data-item='save-and-review']"),
    ).toHaveAttribute("data-variant", "primary");
    await expect(actions.locator("[data-item='save']")).not.toHaveAttribute(
        "data-variant",
        "primary",
    );

    await mood.fill("E2E Review Save");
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

test("lists copy-protected files above the inbox and leads to the files of their song", async ({
    page,
    request,
}, testInfo) => {
    // The test media hold no protected file; the list of the API is replaced by two of them.
    const trackId = await findTrackId(request, "Second Song");
    const file = (
        relativePath: string,
        kind: "Audio" | "Video",
        song: string | null,
    ) => ({
        id: crypto.randomUUID(),
        sourceId: "0193f2a0-0000-7000-8000-0000000000aa",
        sourceName: "Music",
        relativePath,
        directoryPath: relativePath.includes("/")
            ? relativePath.slice(0, relativePath.lastIndexOf("/"))
            : "",
        fileName: relativePath.slice(relativePath.lastIndexOf("/") + 1),
        kind,
        sizeBytes: 4_200_000,
        firstSeenAt: new Date(Date.now() - 86_400_000).toISOString(),
        title: song ? null : "Bought Song",
        artist: song ? null : "Test Artist",
        trackId: song,
        trackTitle: song ? "Second Song" : null,
    });
    const items = [
        file(
            "Test Artist/Test Album/03 Bought Song With A Rather Long Name.m4p",
            "Audio",
            null,
        ),
        file("Second Song.m4v", "Video", trackId),
    ];
    await page.route("**/api/v1/protected-files?**", (route) =>
        route.fulfill({
            contentType: "application/json",
            body: JSON.stringify({
                items,
                offset: 0,
                limit: 100,
                total: items.length,
            }),
        }),
    );

    await watchViewLoads(page);
    await page.goto("/admin/review");

    const section = page.locator(
        "[data-part='section'][data-item='protected-files']",
    );
    await expect(section.locator("[data-part='section-title']")).toHaveText(
        "Protected files",
    );
    const rows = section.locator("[data-part='protected-file']");
    await expect(rows).toHaveCount(2);
    await expect(rows.first()).toHaveAttribute("data-kind", "audio");
    await expect(
        rows.first().locator("[data-part='badge'][data-state='protected']"),
    ).toHaveText("Protected, not playable");
    await expect(
        rows.first().locator("[data-part='badge'] [data-part='icon']"),
    ).toHaveAttribute("data-icon", "protected-file");
    await expect(
        rows.first().locator("[data-part='protected-file-actions']"),
    ).toHaveCount(0);
    // The protected files come before the songs of the inbox.
    await expect(
        page
            .locator("[data-view='admin-review'] [data-part='section']")
            .first(),
    ).toHaveAttribute("data-item", "protected-files");
    await expectNoHorizontalScroll(page);
    // The screenshot is kept for checking by eye: it shows the review page once it has loaded.
    await expectLoadedView(
        page,
        {
            content: [
                { name: "the protected files", locator: rows, minimum: 2 },
            ],
        },
        "review inbox with protected files",
    );
    await page.screenshot({
        path: testInfo.outputPath("protected-files.png"),
        fullPage: true,
    });

    await rows.nth(1).locator("[data-item='open-song-files']").click();
    await expect(page).toHaveURL(new RegExp(`/admin/files/${trackId}$`));
});
