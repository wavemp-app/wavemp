import {
    expect,
    test,
    type APIRequestContext,
    type Page,
} from "./helpers/test";
import { adminHeaders, findTrackId, uniqueSuffix } from "./helpers/api";

// Pictures the web app uploads as raw bytes go to the server with their own content type, and the
// server keeps them: the own cover of a playlist and the cover of an own album. Both covers lie in
// the data folder of the server (an own album writes its cover into the media only when it is
// applied, which these tests never do), so the tests send the requests to the server itself and
// remove their playlist and their own album afterwards.
test.use({ locale: "en-US" });

/** A small PNG drawn in the browser: the test brings no picture files of its own. */
async function drawnPng(page: Page): Promise<Buffer> {
    const dataUrl = await page.evaluate(() => {
        const canvas = document.createElement("canvas");
        canvas.width = 120;
        canvas.height = 90;
        const context = canvas.getContext("2d")!;
        context.fillStyle = "#d4602a";
        context.fillRect(0, 0, 120, 90);
        context.fillStyle = "#ffffff";
        context.fillRect(20, 30, 80, 30);
        return canvas.toDataURL("image/png");
    });
    return Buffer.from(dataUrl.slice(dataUrl.indexOf(",") + 1), "base64");
}

/** Waits for the upload of a cover and returns the content type it was sent with. */
async function coverUpload(
    page: Page,
    path: RegExp,
): Promise<() => Promise<string>> {
    const sent = page.waitForResponse(
        (response) =>
            response.request().method() === "PUT" &&
            path.test(new URL(response.url()).pathname),
    );
    return async () => {
        const response = await sent;
        expect(response.status()).toBe(200);
        return (await response.request().headerValue("content-type")) ?? "";
    };
}

async function createPlaylist(
    request: APIRequestContext,
    name: string,
): Promise<string> {
    const response = await request.post("/api/v1/me/playlists", {
        data: { name, trackIds: [await findTrackId(request, "First Song")] },
        headers: await adminHeaders(request),
    });
    expect(response.status()).toBe(201);
    return (await response.json()).id;
}

async function createOwnAlbum(
    request: APIRequestContext,
    title: string,
): Promise<string> {
    const response = await request.post("/api/v1/own-albums", {
        data: { title, albumArtist: "E2E Upload Artist" },
        headers: await adminHeaders(request),
    });
    expect(response.status()).toBe(201);
    return (await response.json()).id;
}

test("uploads the own cover of a playlist with its content type", async ({
    page,
    request,
}) => {
    const id = await createPlaylist(request, `E2E Upload ${uniqueSuffix()}`);
    try {
        await page.goto(`/playlists/${id}`);
        await page
            .locator("[data-part='detail-actions'] [data-item='cover']")
            .click();
        const dialog = page.locator(
            "[data-part='dialog'][open][data-item='playlist-cover']",
        );
        await expect(dialog).toBeVisible();

        const contentType = await coverUpload(
            page,
            /^\/api\/v1\/me\/playlists\/[^/]+\/cover$/,
        );
        await dialog.locator("[data-field='image-file']").setInputFiles({
            name: "cover.png",
            mimeType: "image/png",
            buffer: await drawnPng(page),
        });

        expect(await contentType()).toBe("image/png");
        await expect(dialog).toHaveCount(0);
        await expect(
            page.locator(
                "[data-part='detail-actions'] [data-item='remove-cover']",
            ),
        ).toBeVisible();

        const headers = await adminHeaders(request);
        const playlist = await request.get(`/api/v1/me/playlists/${id}`, {
            headers,
        });
        expect((await playlist.json()).cover.kind).toBe("Custom");
        const cover = await request.get(
            `/api/v1/me/playlists/${id}/cover?size=96`,
            { headers },
        );
        expect(cover.status()).toBe(200);
        expect(cover.headers()["content-type"]).toBe("image/webp");
    } finally {
        const response = await request.delete(`/api/v1/me/playlists/${id}`, {
            headers: await adminHeaders(request),
        });
        expect([204, 404]).toContain(response.status());
    }
});

test("uploads the cover of an own album with its content type", async ({
    page,
    request,
}) => {
    const id = await createOwnAlbum(request, `E2E Upload ${uniqueSuffix()}`);
    try {
        await page.goto(`/admin/organize/albums/${id}`);
        const field = page.locator("[data-part='cover-drop']");
        await expect(field).toBeVisible();
        await field.locator("[data-field='cover-file']").setInputFiles({
            name: "cover.png",
            mimeType: "image/png",
            buffer: await drawnPng(page),
        });

        const contentType = await coverUpload(
            page,
            /^\/api\/v1\/own-albums\/[^/]+\/cover$/,
        );
        await page
            .locator("[data-item='own-album-actions'] [data-item='save']")
            .click();

        expect(await contentType()).toBe("image/png");
        await expect(
            page.locator("[data-item='own-album-actions'] [data-item='save']"),
        ).toBeDisabled();

        const headers = await adminHeaders(request);
        const album = await request.get(`/api/v1/own-albums/${id}`, {
            headers,
        });
        expect((await album.json()).hasCover).toBe(true);
        const cover = await request.get(`/api/v1/own-albums/${id}/cover`, {
            headers,
        });
        expect(cover.status()).toBe(200);
        // The server writes every new picture anew as JPEG.
        expect(cover.headers()["content-type"]).toBe("image/jpeg");
    } finally {
        const response = await request.delete(`/api/v1/own-albums/${id}`, {
            headers: await adminHeaders(request),
        });
        expect([204, 404]).toContain(response.status());
    }
});
