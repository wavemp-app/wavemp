import { expect, test, type Page, type Route } from "./helpers/test";
import { findTrackId } from "./helpers/api";

// Deleting songs and single files of them as admin (WMP-240): the dialog that shows what goes,
// from the page of the files of a song, the review inbox and the song menu. Other specs use the
// shared test media, so the requests of the deletion are answered here and never change the media;
// the pages themselves load the real song and its files.

interface DeletionFile {
    id: string;
    relativePath: string;
    kind: string;
    sizeBytes: number;
}

interface DeletionAnswer {
    trackId: string;
    deletesSong: boolean;
    files: DeletionFile[];
    totalSizeBytes: number;
    remainingFileCount: number;
    playCount: number;
    ratingCount: number;
    playlistEntryCount: number;
    favoriteCount: number;
}

interface TrackFile {
    id: string;
    relativePath: string;
    kind: string;
    size: number;
}

async function trackFiles(page: Page, id: string): Promise<TrackFile[]> {
    const response = await page.waitForResponse(
        (candidate) =>
            new URL(candidate.url()).pathname ===
                `/api/v1/tracks/${id}/files` &&
            candidate.request().method() === "GET",
    );
    return ((await response.json()) as { items: TrackFile[] }).items;
}

function answer(
    trackId: string,
    files: TrackFile[],
    deletesSong: boolean,
    remaining: number,
) {
    return {
        trackId,
        deletesSong,
        files: files.map((file) => ({
            id: file.id,
            relativePath: file.relativePath,
            kind: file.kind,
            sizeBytes: file.size,
        })),
        totalSizeBytes: files.reduce((sum, file) => sum + file.size, 0),
        remainingFileCount: remaining,
        playCount: deletesSong ? 7 : 0,
        ratingCount: deletesSong ? 1 : 0,
        playlistEntryCount: deletesSong ? 2 : 0,
        favoriteCount: 0,
    } satisfies DeletionAnswer;
}

/**
 * Answers the deletion requests of the song with the answer of the parameter and records what the
 * page sends; the other requests of the song go to the server.
 */
async function mockDeletion(
    page: Page,
    id: string,
    body: () => DeletionAnswer,
): Promise<string[]> {
    const sent: string[] = [];
    const fulfill = (route: Route) =>
        route.fulfill({
            status: 200,
            contentType: "application/json",
            body: JSON.stringify(body()),
        });
    await page.route(
        `**/api/v1/tracks/${id}/deletion-preview`,
        async (route) => {
            sent.push("GET deletion-preview");
            await fulfill(route);
        },
    );
    await page.route(
        `**/api/v1/tracks/${id}/file-deletions**`,
        async (route) => {
            const request = route.request();
            const path = new URL(request.url()).pathname;
            const ids = (
                request.postDataJSON() as { fileIds: string[] }
            ).fileIds.join(",");
            sent.push(
                `POST ${path.endsWith("/preview") ? "file-deletions/preview" : "file-deletions"} ${ids}`,
            );
            await fulfill(route);
        },
    );
    await page.route(`**/api/v1/tracks/${id}`, async (route) => {
        if (route.request().method() !== "DELETE") {
            return route.fallback();
        }
        sent.push("DELETE track");
        await fulfill(route);
    });
    return sent;
}

async function horizontalOverflow(page: Page): Promise<number> {
    return page.evaluate(
        () =>
            document.documentElement.scrollWidth -
            document.documentElement.clientWidth,
    );
}

test("deletes a single file from the page of the files of a song", async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, "Second Song");
    let files: TrackFile[] = [];
    const sent = await mockDeletion(page, id, () => {
        const audio = files.filter((file) =>
            file.relativePath.endsWith(".flac"),
        );
        return answer(id, audio, false, files.length - audio.length);
    });
    const loaded = trackFiles(page, id);
    await page.goto(`/admin/files/${id}`);
    files = await loaded;

    const section = page.locator(
        "[data-part='section'][data-item='all-files']",
    );
    await expect(section.locator("[data-part='file-item']")).toHaveCount(
        files.length,
    );
    const flac = section.locator("[data-part='file-item']", {
        hasText: "02 - Second Song.flac",
    });
    await flac
        .locator("[data-part='file-actions'] [data-item='delete-file']")
        .click();

    const dialog = page.locator(
        "[data-part='dialog'][data-item='delete-track']",
    );
    await expect(dialog).toHaveAttribute("data-state", "keeps-song");
    await expect(dialog.locator("[data-part='dialog-title']")).toHaveText(
        "Delete files",
    );
    await expect(dialog.locator("[data-part='deletion-file']")).toHaveCount(1);
    await expect(dialog.locator("[data-part='deletion-file']")).toHaveAttribute(
        "data-state",
        "audio",
    );
    await expect(dialog.locator("[data-part='deletion-text']")).toContainText(
        `Files the song keeps: ${files.length - 1}.`,
    );
    await expect(dialog.locator("[data-part='deletion-data']")).toHaveCount(0);
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0);

    await dialog.locator("[data-item='confirm-delete-track']").click();

    await expect(dialog).toHaveCount(0);
    await expect(page.locator("[data-part='alert']")).toHaveText(
        "The file is in the trash.",
    );
    const flacId = files.find((file) =>
        file.relativePath.endsWith(".flac"),
    )!.id;
    expect(sent).toEqual([
        `POST file-deletions/preview ${flacId}`,
        `POST file-deletions ${flacId}`,
    ]);
});

test("deletes a whole song from the page of its files and leaves it", async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, "Second Song");
    let files: TrackFile[] = [];
    const sent = await mockDeletion(page, id, () => answer(id, files, true, 0));
    const loaded = trackFiles(page, id);
    await page.goto(`/admin/files/${id}`);
    files = await loaded;

    await page
        .locator("[data-part='detail-actions'] [data-item='delete-song']")
        .click();

    const dialog = page.locator(
        "[data-part='dialog'][data-item='delete-track']",
    );
    await expect(dialog).toHaveAttribute("data-state", "deletes-song");
    await expect(dialog.locator("[data-part='dialog-title']")).toHaveText(
        "Delete song",
    );
    await expect(dialog.locator("[data-part='deletion-file']")).toHaveCount(
        files.length,
    );
    await expect(dialog.locator("[data-part='deletion-data-item']")).toHaveText(
        ["Plays: 7", "Ratings: 1", "Playlist entries: 2"],
    );
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0);

    await dialog.locator("[data-item='confirm-delete-track']").click();

    await expect(page).toHaveURL(/\/admin\/files$/);
    expect(sent).toEqual(["GET deletion-preview", "DELETE track"]);
});

test("asks before it deletes a song from its menu and changes nothing on cancel", async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, "Second Song");
    const sent = await mockDeletion(page, id, () => answer(id, [], true, 0));
    await page.goto("/library/songs");

    const row = page
        .locator("[data-part='list-row']", { hasText: "Second Song" })
        .first();
    await row.click({ button: "right" });
    await page
        .locator(
            "[data-part='context-menu']:popover-open [data-item='delete-song']",
        )
        .click();

    const dialog = page.locator(
        "[data-part='dialog'][data-item='delete-track']",
    );
    await expect(dialog.locator("[data-part='dialog-title']")).toHaveText(
        "Delete song",
    );
    await expect(
        dialog.locator("[data-part='deletion-text']").first(),
    ).toContainText("“Second Song”");
    await dialog.getByRole("button", { name: "Cancel" }).click();

    await expect(dialog).toHaveCount(0);
    await expect(row).toBeVisible();
    expect(sent).toEqual(["GET deletion-preview"]);
});

test("offers to delete the files of a song of the review inbox", async ({
    page,
    request,
}) => {
    const id = await findTrackId(request, "Second Song");
    let files: TrackFile[] = [];
    const sent = await mockDeletion(page, id, () => answer(id, files, true, 0));
    const loaded = trackFiles(page, id);
    await page.goto(`/admin/review/${id}`);
    files = await loaded;

    const section = page.locator("[data-part='section'][data-item='files']");
    await expect(section.locator("[data-part='file-item']")).toHaveCount(
        files.length,
    );
    await expect(section.locator("[data-item='delete-file']")).toHaveCount(
        files.length,
    );
    expect(await horizontalOverflow(page)).toBeLessThanOrEqual(0);

    await page
        .locator("[data-part='review-actions'] [data-item='delete-song']")
        .click();

    const dialog = page.locator(
        "[data-part='dialog'][data-item='delete-track']",
    );
    await expect(dialog).toHaveAttribute("data-state", "deletes-song");
    await dialog.getByRole("button", { name: "Cancel" }).click();
    expect(sent).toEqual(["GET deletion-preview"]);
});
