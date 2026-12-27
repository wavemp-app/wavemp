import { expect, test } from './helpers/test'

// A deliberately flaky test for the one-time check that a flaky result fails the CI (WMP-284):
// it fails on the first attempt and passes on the first retry. Never commit it.
test('flaky sample fails on the first attempt and passes on a retry', ({}, testInfo) => {
    expect(testInfo.retry).toBeGreaterThan(0)
})
