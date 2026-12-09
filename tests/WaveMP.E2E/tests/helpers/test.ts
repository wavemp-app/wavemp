import { test as base, type Browser, type BrowserContext, type Page } from '@playwright/test'

export * from '@playwright/test'

/**
 * What a navigation of the tests waits for unless it names its own waitUntil: the parsed document
 * with the scripts of the app, not the load event. The load event also waits for every picture,
 * font and stylesheet the page asked for until then (covers that the server scales first, the
 * pictures of artists, the fonts of the theme), which on a busy machine can take longer than a
 * test may run, although the tests never check it. What a test needs of the page it waits for
 * itself, with web-first assertions on the state it checks (expect(locator)..., expect.poll,
 * toPass), as the page reaches it.
 */
export const navigationWaitUntil = 'domcontentloaded'

type NavigationOptions = { waitUntil?: 'load' | 'domcontentloaded' | 'networkidle' | 'commit' }

/** The navigations of a page and the position of their options among their arguments. */
const navigations = {
    goto: 1,
    reload: 0,
    goBack: 0,
    goForward: 0,
    waitForURL: 1,
} as const

const settled = new WeakSet<Page>()

/**
 * Lets the navigations of a page wait for navigationWaitUntil unless they name their own. Changes
 * the page itself, not the class of all pages.
 */
function settleNavigations(page: Page): void {
    if (settled.has(page)) {
        return
    }

    settled.add(page)
    for (const [name, index] of Object.entries(navigations)) {
        const target = page as unknown as Record<string, (...args: unknown[]) => unknown>
        const navigate = target[name].bind(page)
        target[name] = (...args: unknown[]) => {
            const options = (args[index] ?? {}) as NavigationOptions
            args[index] = { ...options, waitUntil: options.waitUntil ?? navigationWaitUntil }
            return navigate(...args)
        }
    }
}

/** Applies settleNavigations to every page of a context, the open ones and those to come. */
function settleContext(context: BrowserContext): BrowserContext {
    context.pages().forEach(settleNavigations)
    context.on('page', settleNavigations)
    return context
}

const settledBrowsers = new WeakSet<Browser>()

/** Applies settleContext to the contexts that a test opens itself (browser.newContext). */
function settleBrowser(browser: Browser): Browser {
    if (settledBrowsers.has(browser)) {
        return browser
    }

    settledBrowsers.add(browser)
    const newContext = browser.newContext.bind(browser)
    const newPage = browser.newPage.bind(browser)
    browser.newContext = async (...args) => settleContext(await newContext(...args))
    browser.newPage = async (...args) => {
        const page = await newPage(...args)
        settleNavigations(page)
        return page
    }
    return browser
}

/**
 * Registers how to put back what a test changes on the server (a profile, a playlist or a setting
 * it created or changed). A test registers it right before the change, or right after a creation
 * that returns the id. The actions run after the test, the last registered first, also after a
 * test that ran out of time: Playwright tears the fixtures of a test down in the time it gives the
 * hooks after a test (as long as the test itself may run), while a finally block in the test would
 * have no time left and leave the change to the tests that run later. Every action runs, also
 * when one before it failed; the first failure fails the test.
 */
export type Cleanup = (action: () => Promise<unknown>) => void

/**
 * The test of every spec: the one of Playwright, whose pages wait for navigationWaitUntil when
 * they navigate (page.goto, reload, goBack, goForward, waitForURL), also in contexts that a test
 * opens itself, with the fixture cleanup (see Cleanup). Specs import test and expect from here
 * instead of from @playwright/test.
 */
export const test = base.extend<{ cleanup: Cleanup }>({
    // Depends on request, so the request context of the actions is torn down after them.
    cleanup: async ({ request }, use) => {
        void request
        const actions: (() => Promise<unknown>)[] = []
        await use((action) => {
            actions.push(action)
        })
        let failure: unknown
        for (const action of actions.reverse()) {
            try {
                await action()
            } catch (error) {
                failure ??= error
            }
        }
        if (failure !== undefined) {
            throw failure
        }
    },
    browser: [
        async ({ browser }, use) => {
            await use(settleBrowser(browser))
        },
        { scope: 'worker' },
    ],
    context: async ({ context }, use) => {
        await use(settleContext(context))
    },
})
