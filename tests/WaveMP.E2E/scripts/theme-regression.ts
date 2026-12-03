// Runs the screenshot and contrast regression of the shipped themes (tests/themes) in the
// Playwright image of the CI, so the screenshots match the baselines (fonts and rendering of
// Linux), against a running WaveMP instance with the synthetic test media:
//   npm run test:themes                 compares with the baselines and checks the contrast
//   npm run test:themes:update          takes the baselines again (tests/themes/baselines)
// Further arguments go to `playwright test`, e.g. `-- --grep accent`. How the container reaches
// the instance is described in playwright-image.ts. Needs Docker and `npm ci` in tests/WaveMP.E2E.

import { runInPlaywrightImage } from './playwright-image.ts'

const args = process.argv.slice(2)
const update = args[0] === '--update'

runInPlaywrightImage(
    'Theme regression',
    [
        '--project',
        'themes',
        '--no-deps',
        ...(update ? ['--update-snapshots=all'] : []),
        ...args.filter((arg) => arg !== '--update'),
    ],
    { E2E_VISUAL: '1' },
)
