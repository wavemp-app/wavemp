// Runs the E2E tests in the Playwright image of the CI (Chromium and WebKit of Linux), against a
// running WaveMP instance with the synthetic test media, e.g. the whole suite without retries to
// check it for flakiness:
//   npm run test:image -- --retries=0
// Further arguments go to `playwright test`. How the container reaches the instance is described
// in playwright-image.ts. Needs Docker and `npm install` in tests/WaveMP.E2E.

import { runInPlaywrightImage } from './playwright-image.ts'

runInPlaywrightImage('E2E tests', process.argv.slice(2))
