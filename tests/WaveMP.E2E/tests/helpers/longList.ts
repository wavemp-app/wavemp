import { expect } from './test'

// The tests with a long list answered by page.route instead of the server (the 250 songs of
// scroll-position.spec.ts and layout-options.spec.ts, the 6000 songs in 900 groups of
// group-jump.spec.ts) watch the app lay out hundreds of rows of the list, on the desktop with all
// its columns, and the 900 tiles of the group overview. Without load this takes the browser up to
// a second per step; next to busy loops on every core a single step (the first page of the list,
// the overview, a click that waits until the rows stand still) took up to 10.5 seconds and the
// whole test up to 61 seconds, while an assertion waits 15 seconds and a test may run 60 seconds
// by default (helpers/limits.ts).

/** The time limit of a test with a long list, measured next to busy loops on every core. */
export const longListTestTimeout = 120_000

/** The time an assertion of a test with a long list waits for the page to show its state. */
export const longListAssertionTimeout = 20_000

/** expect with the time an assertion of a test with a long list waits (longListAssertionTimeout). */
export const longListExpect = expect.configure({ timeout: longListAssertionTimeout })
