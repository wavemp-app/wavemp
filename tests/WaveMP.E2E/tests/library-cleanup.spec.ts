import { expect, test, type Page, type Route } from "./helpers/test";

// The clean-up of unused files from the library page of the administration, on the desktop and on
// the smartphone. The tests answer the requests of the clean-up themselves, so they never remove
// anything from the shared media; the first test reads the real state and accepts any number of
// files.

const categories = [
    {
        category: "UnusedPictures",
        fileCount: 2,
        totalSizeBytes: 2_000_000,
        isPreselected: true,
        removals: ["Trash"],
    },
    {
        category: "UnusedLyrics",
        fileCount: 0,
        totalSizeBytes: 0,
        isPreselected: true,
        removals: ["Trash"],
    },
    {
        category: "Cache",
        fileCount: 40,
        totalSizeBytes: 9_000_000,
        isPreselected: true,
        removals: ["Clear"],
    },
    {
        category: "UnknownFiles",
        fileCount: 1,
        totalSizeBytes: 500_000,
        isPreselected: false,
        removals: ["Trash"],
    },
];

const pictures = [
    "E2E Artist/E2E Album/folder.jpg",
    "E2E Artist/E2E Album/front.png",
].map((path) => ({
    path,
    sourceId: "0193f2a0-0000-7000-8000-0000000000aa",
    sourceName: "Music",
    sizeBytes: 1_000_000,
    modifiedAt: "2026-12-01T10:00:00Z",
    removal: "Trash",
}));

/**
 * Answers the requests of the clean-up with the categories above, one picture per page, and
 * records what the page sends; a removal answers with the code of the parameter.
 */
async function mockCleanup(
    page: Page,
    removalProblem?: string,
): Promise<string[]> {
    const sent: string[] = [];
    const json = (route: Route, body: unknown, status = 200) =>
        route.fulfill({
            status,
            contentType:
                status >= 400 ? "application/problem+json" : "application/json",
            body: JSON.stringify(body),
        });
    await page.route("**/api/v1/library-cleanup**", async (route) => {
        const request = route.request();
        const url = new URL(request.url());
        sent.push(
            `${request.method()} ${url.pathname}${url.search} ${request.postData() ?? ""}`.trim(),
        );
        if (url.pathname.endsWith("/files")) {
            const offset = Number(url.searchParams.get("offset") ?? 0);
            return json(route, {
                items: pictures.slice(offset, offset + 1),
                offset,
                limit: 1,
                total: pictures.length,
            });
        }
        if (url.pathname.endsWith("/removals")) {
            if (removalProblem) {
                return json(route, { status: 409, code: removalProblem }, 409);
            }
            return json(route, {
                categories: [
                    {
                        category: "UnusedPictures",
                        removedCount: 2,
                        removedSizeBytes: 2_000_000,
                        failedCount: 0,
                    },
                    {
                        category: "UnknownFiles",
                        removedCount: 0,
                        removedSizeBytes: 0,
                        failedCount: 1,
                    },
                ],
                removedCount: 2,
                removedSizeBytes: 2_000_000,
                failedCount: 1,
            });
        }
        return json(route, {
            categories,
            fileCount: 43,
            totalSizeBytes: 11_500_000,
            checkedAt: new Date().toISOString(),
        });
    });
    return sent;
}

async function openCleanup(page: Page) {
    await page.goto("/admin/library");
    const section = page.locator("[data-part='section'][data-item='cleanup']");
    await section
        .getByRole("button", { name: "Clean up unused files" })
        .click();
    return page.locator("[data-part='dialog'][data-item='library-cleanup']");
}

async function expectNoHorizontalScrolling(page: Page): Promise<void> {
    const overflow = await page.evaluate(
        () =>
            document.documentElement.scrollWidth -
            document.documentElement.clientWidth,
    );
    expect(overflow).toBeLessThanOrEqual(0);
}

test("looks at the real library and lists every category without removing anything", async ({
    page,
}) => {
    const answer = page.waitForResponse(
        (response) =>
            new URL(response.url()).pathname === "/api/v1/library-cleanup",
    );
    const dialog = await openCleanup(page);

    const overview = (await (await answer).json()) as {
        categories: { category: string; isPreselected: boolean }[];
    };
    await expect(dialog).toHaveAttribute("data-state", "select");
    await expect(dialog.locator("[data-part='cleanup-category']")).toHaveCount(
        overview.categories.length,
    );
    await expect(
        dialog.locator(
            "[data-part='cleanup-category'][data-item='unknown-files']",
        ),
    ).not.toHaveAttribute("data-state", "selected");
    await dialog.getByRole("button", { name: "Cancel" }).click();
    await expect(dialog).not.toBeVisible();
});

test("shows the categories with their files and removes only the selected ones after the confirmation", async ({
    page,
}) => {
    const sent = await mockCleanup(page);
    const dialog = await openCleanup(page);

    await expect(dialog.locator("[data-part='dialog-title']")).toHaveText(
        "Clean up unused files",
    );
    await expect(dialog.locator("[data-part='cleanup-total']")).toContainText(
        "Files: 43, 11.5 MB",
    );
    const category = (token: string) =>
        dialog.locator(`[data-part='cleanup-category'][data-item='${token}']`);
    await expect(category("unused-pictures")).toHaveAttribute(
        "data-state",
        "selected",
    );
    await expect(
        category("unused-pictures").locator("[data-item='amount']"),
    ).toHaveText("Files: 2, 2 MB");
    await expect(
        category("unused-lyrics").getByRole("checkbox"),
    ).toBeDisabled();
    await expect(
        category("unknown-files").getByRole("checkbox"),
    ).not.toBeChecked();

    await category("unused-pictures")
        .getByRole("button", { name: "Show files of Unused pictures" })
        .click();
    const files = category("unused-pictures").locator(
        "[data-part='cleanup-file']",
    );
    await expect(files).toHaveCount(1);
    await category("unused-pictures")
        .getByRole("button", { name: "Show more (1 of 2)" })
        .click();
    await expect(files.locator("[data-part='file-path']")).toHaveText(
        pictures.map((p) => p.path),
    );
    await expectNoHorizontalScrolling(page);

    await category("cache").getByRole("checkbox").uncheck();
    await category("unknown-files").getByRole("checkbox").check();
    await dialog.getByRole("button", { name: "Continue" }).click();

    await expect(dialog).toHaveAttribute("data-state", "confirm");
    await expect(
        dialog.locator(
            "[data-part='cleanup-summary-item'] [data-item='category']",
        ),
    ).toHaveText(["Unused pictures", "Unknown files"]);
    expect(sent.some((line) => line.startsWith("POST"))).toBe(false);
    await expectNoHorizontalScrolling(page);

    await dialog.getByRole("button", { name: "Remove files" }).click();

    await expect(dialog).toHaveAttribute("data-state", "result");
    await expect(dialog.locator("[data-part='dialog-title']")).toHaveText(
        "Clean-up done",
    );
    await expect(
        dialog.locator(
            "[data-part='cleanup-result'][data-item='unknown-files']",
        ),
    ).toHaveAttribute("data-state", "partial");
    expect(sent).toContain(
        'POST /api/v1/library-cleanup/removals {"categories":["UnusedPictures","UnknownFiles"]}',
    );
    await expectNoHorizontalScrolling(page);
});

test("keeps the files while a scan runs and says why", async ({ page }) => {
    await mockCleanup(page, "cleanup.busy");
    const dialog = await openCleanup(page);

    await dialog.getByRole("button", { name: "Continue" }).click();
    await dialog.getByRole("button", { name: "Remove files" }).click();

    await expect(dialog).toHaveAttribute("data-state", "confirm");
    await expect(
        dialog.locator("[data-part='alert'][data-state='error']"),
    ).toHaveText(
        "A scan or a move of files is running. Try again when it has finished.",
    );
});
