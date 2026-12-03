// Runs the WebKit tests (tests/webkit, projects "webkit-iphone" and "webkit-ipad") in the Playwright
// image of the CI, against a running WaveMP instance with the synthetic test media:
//   npm run test:webkit
// Further arguments go to `playwright test`, e.g. `-- --project webkit-ipad`. Playwright's WebKit
// of Windows has neither Web Audio nor the Media Session API, which these tests need; the WebKit of
// Linux in the image has both. How the container reaches the instance is described in
// playwright-image.ts. Needs Docker and `npm install` in tests/WaveMP.E2E.

import { runInPlaywrightImage } from './playwright-image.ts'

const args = process.argv.slice(2)
const projects = args.some((arg) => arg === '--project' || arg.startsWith('--project='))
    ? []
    : ['--project', 'webkit-iphone', '--project', 'webkit-ipad']

runInPlaywrightImage('WebKit tests', [...projects, ...args])
