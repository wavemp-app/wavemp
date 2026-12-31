import {
    expect,
    test,
    type APIRequestContext,
    type Locator,
    type Page,
} from "./helpers/test";
import { adminHeaders, uniqueSuffix } from "./helpers/api";

// The import of playlists from streaming services. No test reaches Spotify or Apple Music: the
// answers of WaveMP for the playlists of the services (list and preview) are simulated in the
// browser (page.route), and so is MusicKit, the script of Apple; the import itself goes to the
// real server, which creates the playlist and updates it on a second import of the same source.
// The API tests of the server cover the services with simulated official APIs. Every run uses an
// id of its own for the playlist of the service, so the projects can run side by side.
test.use({ locale: "en-US" });

function openDialog(page: Page): Locator {
    return page.locator(
        "[data-part='dialog'][open][data-item='service-playlist-import']",
    );
}

function footerButton(dialog: Locator, item: string): Locator {
    return dialog.locator(`[data-part='dialog-footer'] [data-item='${item}']`);
}

async function expectNoHorizontalScroll(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () =>
            document.documentElement.scrollWidth -
            document.documentElement.clientWidth,
    );
    expect(overflow).toBeLessThanOrEqual(1);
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

interface SimulatedSong {
    readonly title: string;
    readonly artist: string;
    readonly status: "InLibrary" | "Missing";
}

/** The preview of one playlist of a service, as the server would answer it. */
function previewOf(
    format: "Spotify" | "AppleMusic" | "YouTube",
    playlist: { id: string; name: string; existingPlaylistId?: string | null },
    songs: readonly SimulatedSong[],
) {
    const inLibrary = songs.filter(
        (song) => song.status === "InLibrary",
    ).length;
    return {
        format,
        playlists: [
            {
                name: playlist.name,
                source: { service: format, id: playlist.id },
                sourceKind:
                    playlist.id === "liked-songs" ? "LikedSongs" : "Playlist",
                existingPlaylistId: playlist.existingPlaylistId ?? null,
                songs: songs.map((song) => ({
                    title: song.title,
                    artists: [song.artist],
                    album: null,
                    durationMilliseconds: null,
                    path: null,
                    isrc: null,
                    status: song.status,
                    trackId: null,
                    possibleMatchCount: 0,
                })),
                songCount: songs.length,
                inLibraryCount: inLibrary,
                wantedCount: songs.length - inLibrary,
                possibleMatchCount: 0,
            },
        ],
    };
}

/** Answers the playlists of Spotify; the second list knows the playlist of the first import. */
async function simulateSpotify(
    page: Page,
    sourceId: string,
    name: string,
    imported: { id: string | null },
    songs: () => readonly SimulatedSong[],
) {
    const previews: unknown[] = [];
    await page.route("**/api/v1/me/streaming-services", (route) =>
        route.fulfill({
            json: {
                spotify: {
                    status: "Connected",
                    accountName: "e2e-listener",
                    premium: false,
                    connectedAt: "2026-12-01T10:00:00Z",
                },
                appleMusic: { available: false },
            },
        }),
    );
    await page.route("**/api/v1/me/spotify/import-playlists?**", (route) =>
        route.fulfill({
            json: {
                items: [
                    {
                        id: "liked-songs",
                        kind: "LikedSongs",
                        name: "",
                        owner: null,
                        songCount: 12,
                        imageUrl: null,
                        canImport: true,
                        importedPlaylistId: null,
                        importedPlaylistName: null,
                    },
                    {
                        id: sourceId,
                        kind: "Playlist",
                        name,
                        owner: "e2e-listener",
                        songCount: songs().length,
                        imageUrl: null,
                        canImport: true,
                        importedPlaylistId: imported.id,
                        importedPlaylistName: imported.id ? name : null,
                    },
                    {
                        id: "topHits",
                        kind: "Playlist",
                        name: "Top Hits",
                        owner: "Spotify",
                        songCount: 50,
                        imageUrl: null,
                        canImport: false,
                        importedPlaylistId: null,
                        importedPlaylistName: null,
                    },
                ],
                nextOffset: null,
            },
        }),
    );
    await page.route(
        "**/api/v1/me/spotify/playlist-import-previews",
        async (route) => {
            previews.push(route.request().postDataJSON());
            await route.fulfill({
                json: previewOf(
                    "Spotify",
                    { id: sourceId, name, existingPlaylistId: imported.id },
                    songs(),
                ),
            });
        },
    );
    return previews;
}

async function importFromSpotify(page: Page, name: string): Promise<Locator> {
    await page.goto("/playlists");
    await page
        .locator("[data-part='app'] [data-item='import-spotify-playlists']")
        .click();
    const dialog = openDialog(page);
    await expect(dialog).toBeVisible();
    const flow = dialog.locator("[data-part='playlist-import']");
    await expect(flow).toHaveAttribute("data-state", "choose");
    const row = dialog.locator("[data-part='service-playlist']", {
        hasText: name,
    });
    await row.locator("[data-field='service-playlist'] input").check();
    await expect(row).toHaveAttribute("data-state", "chosen");
    return dialog;
}

test("imports a Spotify playlist and updates it on the next import", async ({
    page,
    request,
    cleanup,
}, testInfo) => {
    const suffix = uniqueSuffix();
    const sourceId = `e2e${suffix}`;
    const name = `E2E Spotify ${suffix}`;
    cleanup(() => deletePlaylists(request, name));
    const imported: { id: string | null } = { id: null };
    let songs: SimulatedSong[] = [
        { title: "First Song", artist: "E2E Artist", status: "InLibrary" },
        {
            title: `Never Released ${suffix}`,
            artist: "E2E Nobody",
            status: "Missing",
        },
    ];
    const previews = await simulateSpotify(
        page,
        sourceId,
        name,
        imported,
        () => songs,
    );

    const dialog = await importFromSpotify(page, name);
    const rows = dialog.locator("[data-part='service-playlist']");
    await expect(rows).toHaveCount(3);
    await expect(rows.nth(0)).toHaveAttribute("data-kind", "liked-songs");
    await expect(
        rows.nth(0).locator("[data-field='service-playlist']"),
    ).toContainText("Liked Songs");
    await expect(rows.nth(2)).toHaveAttribute("data-state", "unavailable");
    await expect(rows.nth(2).locator("input")).toBeDisabled();
    await expectNoHorizontalScroll(page);
    await page.screenshot({
        path: testInfo.outputPath("service-playlists.png"),
        fullPage: true,
    });

    await footerButton(dialog, "continue-import").click();
    const flow = dialog.locator("[data-part='playlist-import']");
    await expect(flow).toHaveAttribute("data-state", "preview");
    expect(previews).toEqual([{ playlistIds: [sourceId] }]);
    await expect(dialog.locator("[data-item='service-summary']")).toHaveText(
        "Spotify, playlists: 1",
    );
    await expect(dialog.locator("[data-item='updates-playlist']")).toHaveCount(
        0,
    );
    await footerButton(dialog, "import-playlists").click();
    await expect(flow).toHaveAttribute("data-state", "done");
    const result = dialog.locator("[data-part='import-result']");
    await expect(result).toHaveAttribute("data-state", "created");
    await expect(result).toContainText("In the library: 1, wanted: 1");
    imported.id =
        (await result.locator("a").getAttribute("href"))?.split("/").pop() ??
        null;
    expect(imported.id).toBeTruthy();
    await dialog.locator("[data-part='dialog-footer'] button").click();
    await expect(dialog).toBeHidden();

    // The playlist changed at Spotify: a new song first, the song without file removed.
    songs = [
        { title: "Second Song", artist: "E2E Artist", status: "InLibrary" },
        { title: "First Song", artist: "E2E Artist", status: "InLibrary" },
    ];
    const again = await importFromSpotify(page, name);
    await expect(
        again
            .locator("[data-part='service-playlist']", { hasText: name })
            .locator("[data-part='badge'][data-state='imported']"),
    ).toHaveText(`Imported as "${name}"`);
    await footerButton(again, "continue-import").click();
    await expect(
        again.locator("[data-part='import-playlist']"),
    ).toHaveAttribute("data-update", "true");
    await expect(again.locator("[data-item='updates-playlist']")).toBeVisible();
    await expectNoHorizontalScroll(page);
    await page.screenshot({
        path: testInfo.outputPath("service-preview.png"),
        fullPage: true,
    });
    await footerButton(again, "import-playlists").click();
    const updated = again.locator("[data-part='import-result']");
    await expect(updated).toHaveAttribute("data-state", "updated");
    await expect(updated.locator("[data-part='badge']")).toHaveText("Updated");
    await page.screenshot({
        path: testInfo.outputPath("service-done.png"),
        fullPage: true,
    });
    await updated.locator("a").click();

    // The same playlist, with the songs and the order of Spotify.
    await expect(page).toHaveURL(new RegExp(`/playlists/${imported.id}$`));
    const list = page.locator("[data-part='app'] [data-part='list-row']");
    await expect(list).toHaveCount(2);
    await expect(list.nth(0)).toContainText("Second Song");
    await expect(list.nth(1)).toContainText("First Song");
    await expect(list.nth(1)).not.toHaveAttribute("data-state", /wanted/);
});

/** A stand-in for MusicKit on the web: signs in at once and hands out a Music User Token. */
const fakeMusicKit = `
(() => {
    const music = {
        isAuthorized: false,
        musicUserToken: undefined,
        isPlaying: false,
        currentPlaybackTime: 0,
        currentPlaybackDuration: 0,
        volume: 1,
        nowPlayingItem: null,
        async authorize() {
            music.isAuthorized = true
            music.musicUserToken = 'e2e-music-user-token'
            return music.musicUserToken
        },
        async unauthorize() { music.isAuthorized = false; music.musicUserToken = undefined },
        async setQueue() {},
        async play() {},
        pause() {},
        async skipToNextItem() {},
        async skipToPreviousItem() {},
        async seekToTime() {},
        addEventListener() {},
        removeEventListener() {},
        api: { async music() { return { data: { data: [], meta: { total: 0 } } } } },
    }
    window.MusicKit = { async configure() { return music } }
    document.dispatchEvent(new Event('musickitloaded'))
})()
`;

test("signs in to Apple Music and reads the playlists of the library with its token", async ({
    page,
}) => {
    const tokens: (string | undefined)[] = [];
    await page.route("**/api/v1/me/streaming-services", (route) =>
        route.fulfill({
            json: {
                spotify: {
                    status: "NotConfigured",
                    accountName: null,
                    premium: false,
                },
                appleMusic: { available: true },
            },
        }),
    );
    await page.route("**/api/v1/me/apple-music/developer-token", (route) =>
        route.fulfill({
            json: {
                token: "e2e-developer-token",
                expiresAt: "2026-12-31T00:00:00Z",
            },
        }),
    );
    await page.route("https://js-cdn.music.apple.com/**", (route) =>
        route.fulfill({ contentType: "text/javascript", body: fakeMusicKit }),
    );
    await page.route(
        "**/api/v1/me/apple-music/import-playlists?**",
        async (route) => {
            tokens.push(route.request().headers()["music-user-token"]);
            await route.fulfill({
                json: {
                    items: [
                        {
                            id: "p.road",
                            kind: "Playlist",
                            name: "Road Trip",
                            owner: null,
                            songCount: null,
                            imageUrl: null,
                            canImport: true,
                            importedPlaylistId: null,
                            importedPlaylistName: null,
                        },
                    ],
                    nextOffset: null,
                },
            });
        },
    );
    await page.route(
        "**/api/v1/me/apple-music/playlist-import-previews",
        async (route) => {
            tokens.push(route.request().headers()["music-user-token"]);
            await route.fulfill({
                json: previewOf(
                    "AppleMusic",
                    { id: "p.road", name: "Road Trip" },
                    [
                        {
                            title: "First Song",
                            artist: "E2E Artist",
                            status: "InLibrary",
                        },
                    ],
                ),
            });
        },
    );
    await page.goto("/playlists");
    await expect(
        page.locator(
            "[data-part='app'] [data-item='import-spotify-playlists']",
        ),
    ).toHaveCount(0);

    await page
        .locator("[data-part='app'] [data-item='import-apple-music-playlists']")
        .click();
    const dialog = openDialog(page);
    await expect(dialog).toHaveAttribute("data-service", "apple-music");
    const row = dialog.locator("[data-part='service-playlist']", {
        hasText: "Road Trip",
    });
    await row.locator("[data-field='service-playlist'] input").check();
    await footerButton(dialog, "continue-import").click();

    await expect(
        dialog.locator("[data-part='playlist-import']"),
    ).toHaveAttribute("data-state", "preview");
    await expect(dialog.locator("[data-item='service-summary']")).toHaveText(
        "Apple Music, playlists: 1",
    );
    expect(tokens).toEqual(["e2e-music-user-token", "e2e-music-user-token"]);
    await expectNoHorizontalScroll(page);
});

test("imports the liked music of YouTube Music, page by page", async ({
    page,
}, testInfo) => {
    const listed: string[] = [];
    const previews: unknown[] = [];
    await page.route("**/api/v1/me/youtube/connection", (route) =>
        route.fulfill({
            json: {
                status: "Connected",
                accountName: "E2E Channel",
                connectedAt: "2026-12-01T10:00:00Z",
            },
        }),
    );
    await page.route("**/api/v1/me/youtube/import-playlists?**", (route) => {
        const pageToken =
            new URL(route.request().url()).searchParams.get("pageToken") ?? "";
        listed.push(pageToken);
        const playlist = (id: string, name: string) => ({
            id,
            kind: "Playlist",
            name,
            owner: "E2E Channel",
            songCount: 4,
            imageUrl: null,
            canImport: true,
            importedPlaylistId: null,
            importedPlaylistName: null,
        });
        return route.fulfill({
            json:
                pageToken === ""
                    ? {
                          items: [
                              {
                                  ...playlist("liked-songs", ""),
                                  kind: "LikedSongs",
                                  owner: null,
                                  songCount: null,
                              },
                              playlist("PLroad", "Road Trip"),
                          ],
                          nextOffset: null,
                          nextPageToken: "CAIQAA",
                      }
                    : {
                          items: [playlist("PLwinter", "Winter")],
                          nextOffset: null,
                          nextPageToken: null,
                      },
        });
    });
    await page.route(
        "**/api/v1/me/youtube/playlist-import-previews",
        async (route) => {
            previews.push(route.request().postDataJSON());
            await route.fulfill({
                json: previewOf("YouTube", { id: "liked-songs", name: "" }, [
                    {
                        title: "Waterloo",
                        artist: "ABBA",
                        status: "Missing",
                    },
                ]),
            });
        },
    );
    await page.goto("/playlists");
    await page
        .locator("[data-part='app'] [data-item='import-youtube-playlists']")
        .click();

    const dialog = openDialog(page);
    await expect(dialog).toHaveAttribute("data-service", "youtube");
    const rows = dialog.locator("[data-part='service-playlist']");
    await expect(rows).toHaveCount(2);
    await expect(rows.nth(0)).toHaveAttribute("data-kind", "liked-songs");
    await expect(
        rows.nth(0).locator("[data-field='service-playlist']"),
    ).toContainText("Liked music");
    await dialog.locator("[data-item='more-service-playlists']").click();
    await expect(rows).toHaveCount(3);
    expect(listed).toEqual(["", "CAIQAA"]);
    await expect(
        dialog.locator("[data-item='more-service-playlists']"),
    ).toHaveCount(0);
    await rows.nth(0).locator("[data-field='service-playlist'] input").check();
    await expectNoHorizontalScroll(page);
    await page.screenshot({
        path: testInfo.outputPath("youtube-playlists.png"),
        fullPage: true,
    });
    await footerButton(dialog, "continue-import").click();

    await expect(
        dialog.locator("[data-part='playlist-import']"),
    ).toHaveAttribute("data-state", "preview");
    expect(previews).toEqual([{ playlistIds: ["liked-songs"] }]);
    await expect(dialog.locator("[data-item='service-summary']")).toHaveText(
        "YouTube Music, playlists: 1",
    );
    await expect(
        dialog.locator("[data-field='import-playlist-name'] input"),
    ).toHaveValue("Liked music");
    await expectNoHorizontalScroll(page);
    await page.screenshot({
        path: testInfo.outputPath("youtube-preview.png"),
        fullPage: true,
    });
});

test("connects the Google account in the settings and shows its channel", async ({
    page,
}, testInfo) => {
    const connection = { current: { status: "NotConnected" } as object };
    const redirects: string[] = [];
    await page.route("**/api/v1/me/youtube/connection", async (route) => {
        if (route.request().method() === "PUT") {
            expect(route.request().postDataJSON()).toEqual({
                code: "e2e-code",
                state: "e2e-state",
            });
            connection.current = {
                status: "Connected",
                accountName: "E2E Channel",
                connectedAt: "2026-12-01T10:00:00Z",
            };
        }
        await route.fulfill({ json: connection.current });
    });
    await page.route("**/api/v1/me/youtube/authorization?**", (route) => {
        redirects.push(
            new URL(route.request().url()).searchParams.get("redirectUri") ??
                "",
        );
        return route.fulfill({
            json: {
                url: "/settings/streaming/youtube?code=e2e-code&state=e2e-state",
                expiresAt: "2026-12-31T00:00:00Z",
            },
        });
    });
    await page.goto("/settings#streaming");

    const section = page.locator(
        "[data-part='app'] [data-part='streaming-connection'][data-item='youtube']",
    );
    await expect(section).toHaveAttribute("data-state", "not-connected");
    await section.scrollIntoViewIfNeeded();
    await expectNoHorizontalScroll(page);
    await page.screenshot({
        path: testInfo.outputPath("youtube-settings.png"),
        fullPage: true,
    });
    const origin = new URL(page.url()).origin;
    const accepted = /^https:|^http:\/\/(localhost|127\.0\.0\.1)[:/]/.test(
        origin + "/",
    );
    if (!accepted) {
        await expect(
            section.locator("[data-field='redirect-warning']"),
        ).toBeVisible();
        await expect(section.locator("[data-item='connect']")).toBeDisabled();
        return;
    }

    await section.locator("[data-item='connect']").click();
    await expect(page).toHaveURL(/\/playlists$/);
    expect(redirects).toEqual([`${origin}/settings/streaming/youtube`]);
    await expect(
        page.locator(
            "[data-part='app'] [data-item='import-youtube-playlists']",
        ),
    ).toBeVisible();

    await page.goto("/settings#streaming");
    await expect(section).toHaveAttribute("data-state", "connected");
    await expect(section.locator("[data-field='account']")).toHaveText(
        "Channel: E2E Channel",
    );
    await expect(
        section.locator("[data-item='google-connections']"),
    ).toBeVisible();
    await section.scrollIntoViewIfNeeded();
    await expectNoHorizontalScroll(page);
    await section.screenshot({
        path: testInfo.outputPath("youtube-connected.png"),
    });
});

test("explains that another preview of the profile is still running", async ({
    page,
}, testInfo) => {
    const suffix = uniqueSuffix();
    const name = `E2E Spotify ${suffix}`;
    await simulateSpotify(page, `e2e${suffix}`, name, { id: null }, () => []);
    // The server reads one preview of a profile at a time; the one of another tab is still running.
    await page.route(
        "**/api/v1/me/spotify/playlist-import-previews",
        (route) =>
            route.fulfill({
                status: 429,
                contentType: "application/problem+json",
                json: { status: 429, code: "request.too_many_requests" },
            }),
    );

    const dialog = await importFromSpotify(page, name);
    await footerButton(dialog, "continue-import").click();

    const flow = dialog.locator("[data-part='playlist-import']");
    await expect(flow).toHaveAttribute("data-state", "choose");
    await expect(dialog.locator("[data-part='alert'][data-state='error']")).toHaveText(
        "Another preview of your playlists is still being prepared. Wait until it is done, then try again.",
    );
    await expect(
        dialog.locator("[data-part='service-playlist']", { hasText: name }),
    ).toHaveAttribute("data-state", "chosen");
    await dialog.screenshot({
        path: testInfo.outputPath("service-preview-running.png"),
    });
});
