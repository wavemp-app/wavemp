// Runs the measurement of scripts/long-frames.ts in the Playwright image of the CI (Chromium of
// Linux), against a running WaveMP instance, as the CI runs its browsers:
//   npm run measure:long-frames:image -- [the options of long-frames.ts]
// The base URL comes from E2E_BASE_URL (default http://localhost:8080); how the container reaches
// the instance is described in playwright-image.ts. Needs Docker and `npm install` in
// tests/WaveMP.E2E.

import { runNodeInPlaywrightImage } from './playwright-image.ts'

runNodeInPlaywrightImage('Long frames', ['scripts/long-frames.ts', ...process.argv.slice(2)])
