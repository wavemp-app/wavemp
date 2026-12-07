// The time limits of the E2E tests (timeout and expect.timeout of playwright.config.ts and of its
// project "themes"; the assertions of playwright.themes.config.ts), measured in full runs without
// retries with two workers next to two busy loops while the .NET data tests ran again and again on
// the same machine. Tests that take longer because of the work they watch set limits of their own
// (README, "Tests under load").

/**
 * How long an assertion waits for the page to show the state it checks (expect(locator),
 * expect.poll) unless it names a time of its own, instead of the 5 seconds of Playwright.
 *
 * The first state after a navigation includes the start of the app: the page waits only for the
 * parsed document (navigationWaitUntil in test.ts), so the assertion also waits for the scripts of
 * the app, the settings and the theme of the profile and the data of the view. Without load this
 * takes about a second; under the load above, the first song of the list
 * (transport-layout.spec.ts) took up to 5.1 seconds and the live preview of the layout template
 * on the library page of the administration (the theme regression) more than 5 seconds.
 *
 * A wait for data or for playback never names a shorter time. Only the phases of the marquee
 * (full-player.spec.ts) keep limits of their own below it, as they bound how long a phase of the
 * animation lasts.
 */
export const assertionTimeout = 15_000

/**
 * How long a test may run unless it sets a limit of its own, instead of the 30 seconds of
 * Playwright. Under the load above, tests with many steps and pages took up to 28 seconds: the
 * visualization that changes presets and views, the touch targets and form fields of a theme on a
 * phone, every page of the iPad fitting its screen, a playlist created, filled, played and
 * deleted.
 */
export const testTimeout = 60_000

/**
 * How long an assertion of the project "themes" (and of the screenshots for theme designers,
 * playwright.themes.config.ts) waits, instead of assertionTimeout. Its two workers both lay out
 * every view of a theme, the long list of 6000 songs and the overview of its 900 groups among
 * them, which next to the load above took a single step up to 30 seconds (the click that opens the
 * overview). Meanwhile the test beside it hardly gets the processor: the long list of the
 * scrollbar tests took up to 23.7 seconds to show its first row (5 to 8 seconds otherwise), and in
 * one of three full runs the editor of a smart playlist of the theme regression, answered by the
 * test itself, showed no rule within 15 seconds (at most 4 seconds otherwise). The limit covers
 * such a step of the neighbor with room to spare. Run one at a time (workers: 1), the slowest of
 * these steps took half as long, but the project took twice as long, too long for the time limit
 * of its job in the CI.
 */
export const themeAssertionTimeout = 45_000
