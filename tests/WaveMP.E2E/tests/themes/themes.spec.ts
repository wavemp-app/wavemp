import { existsSync } from 'node:fs'
import { expect, test } from '../helpers/test'
import { checkContrast, formatContrastFailures } from '../../screenshots/contrast'
import {
    createThemeProfile,
    deleteThemeProfile,
    detailLocator,
    screenshotMasking,
    shippedThemeTargets,
    targetKey,
    themeViews,
    visitThemeViews,
    type ThemeProfile,
} from '../../screenshots/themes'
import { cutStatLabels, formatCutLabels } from '../helpers/labels'
import { appOverflow, formatAppOverflow } from '../helpers/overflow'

// Screenshot and contrast regression of the shipped themes: every theme and variant shows the
// views of screenshots/themes.ts on the desktop and on a phone, with a profile of its own that
// uses the theme. Each view must reach the contrast of WCAG 2.2 AA (screenshots/contrast.ts), show
// the labels of its status tiles in full, keep every part inside the app (helpers/overflow.ts;
// the indicator of the bottom navigation of Accent and Meadow reached a pixel below the screen,
// the play button of Daylight two) and match its baseline in tests/themes/baselines. Areas
// a view names in `details` (e.g. the bottom navigation on the phone) have baselines of their own.
//
// The baselines are taken in the Playwright image of the CI (fonts and rendering of Linux), so
// the screenshots are compared only there (CI) or when E2E_VISUAL=1 asks for it, and only views
// with a baseline; `npm run test:themes:update` takes the baselines again in that image. The
// contrast check runs everywhere.

const compare = !!process.env.CI || process.env.E2E_VISUAL === '1'

test.describe.configure({ mode: 'parallel' })

for (const target of shippedThemeTargets()) {
    test(`theme ${target.theme} (${target.variant})`, async ({ browser, request, cleanup }, testInfo) => {
        // Every view of the theme on the desktop and on a phone, each loaded, checked for contrast
        // and photographed: next to two busy loops and the .NET data tests a theme took up to 324
        // seconds (Clear Glass), more than the 300 seconds it had before.
        test.setTimeout(600_000)
        const updating =
            testInfo.config.updateSnapshots === 'all' ||
            testInfo.config.updateSnapshots === 'changed'
        let profile: ThemeProfile | undefined
        cleanup(() => deleteThemeProfile(request, profile))
        profile = await createThemeProfile(request, target)
        await visitThemeViews(
            browser,
            request,
            target,
            profile,
            themeViews.filter((view) => view.stable),
            async (page, view) => {
                await expect(page.locator(':root')).toHaveAttribute('data-theme', target.theme)
                await expect(page.locator(':root')).toHaveAttribute(
                    'data-theme-variant',
                    target.variant,
                )

                const contrast = await checkContrast(page)
                expect
                    .soft(
                        contrast.failures,
                        `Contrast of ${targetKey(target)} on ${view.name}:\n` +
                            formatContrastFailures(contrast.failures),
                    )
                    .toEqual([])

                const cut = await cutStatLabels(page)
                expect
                    .soft(
                        cut,
                        `Cut off labels of ${targetKey(target)} on ${view.name}:\n${formatCutLabels(cut)}`,
                    )
                    .toEqual([])

                const overflow = await appOverflow(page)
                expect
                    .soft(
                        Math.max(overflow.below, overflow.right, 0),
                        `Parts of ${targetKey(target)} beyond the app on ${view.name}:\n` +
                            formatAppOverflow(overflow),
                    )
                    .toBe(0)

                // The view, and the areas of it photographed on their own.
                const shots = [
                    { name: `${targetKey(target)}-${view.name}.png`, subject: page },
                    ...(view.details ?? []).map((detail) => ({
                        name: `${targetKey(target)}-${view.name}-${detail}.png`,
                        subject: detailLocator(page, detail),
                    })),
                ]
                for (const { name, subject } of shots) {
                    if (
                        updating ||
                        (compare &&
                            existsSync(
                                testInfo.snapshotPath(name, {
                                    kind: 'screenshot',
                                }),
                            ))
                    ) {
                        await expect.soft(subject).toHaveScreenshot(name, {
                            animations: 'disabled',
                            caret: 'hide',
                            ...screenshotMasking(page, view),
                            maxDiffPixelRatio: 0.005,
                        })
                    }
                }
            },
        )
    })
}
