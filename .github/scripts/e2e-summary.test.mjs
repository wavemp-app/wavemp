// Tests of the summary of the E2E tests: node --test .github/scripts/e2e-summary.test.mjs

import assert from 'node:assert/strict'
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs'
import { tmpdir } from 'node:os'
import path from 'node:path'
import { describe, test } from 'node:test'
import { escapeCell, findProblems, formatSummary, parseArguments, summarizeFile } from './e2e-summary.mjs'

/** A test of a spec in the JSON report, run in the project with the status given. */
function run(projectName, status) {
    return { projectName, status, results: [] }
}

function spec(title, line, ...tests) {
    return { title, file: 'player.spec.ts', line, tests }
}

/** A JSON report of Playwright with the file suites and the counts given. */
function reportWith(suites, stats = {}, errors = []) {
    return {
        suites,
        errors,
        stats: { expected: 0, unexpected: 0, flaky: 0, skipped: 0, ...stats },
    }
}

const fileWithProblems = {
    title: 'player.spec.ts',
    file: 'player.spec.ts',
    specs: [spec('plays a song', 10, run('chromium', 'unexpected'), run('mobile', 'expected'))],
    suites: [
        {
            title: 'queue',
            file: 'player.spec.ts',
            specs: [],
            suites: [
                {
                    title: 'after a double click',
                    file: 'player.spec.ts',
                    specs: [
                        spec(
                            'keeps the song',
                            42,
                            run('chromium', 'flaky'),
                            run('mobile', 'skipped'),
                        ),
                    ],
                },
            ],
        },
    ],
}

describe('findProblems', () => {
    test('lists the flaky tests before the failed ones, with project, titles and location', () => {
        assert.deepEqual(findProblems(reportWith([fileWithProblems])), [
            {
                status: 'flaky',
                project: 'chromium',
                location: 'player.spec.ts:42',
                titles: ['queue', 'after a double click', 'keeps the song'],
            },
            {
                status: 'unexpected',
                project: 'chromium',
                location: 'player.spec.ts:10',
                titles: ['plays a song'],
            },
        ])
    })

    test('leaves out tests that passed or were skipped', () => {
        const file = {
            title: 'home.spec.ts',
            file: 'home.spec.ts',
            specs: [spec('shows the home page', 3, run('chromium', 'expected'), run('mobile', 'skipped'))],
        }

        assert.deepEqual(findProblems(reportWith([file])), [])
    })

    test('lists a test once per project in which it was flaky', () => {
        const file = {
            title: 'home.spec.ts',
            file: 'home.spec.ts',
            specs: [spec('shows the home page', 3, run('chromium', 'flaky'), run('mobile', 'flaky'))],
        }

        assert.deepEqual(
            findProblems(reportWith([file])).map((problem) => problem.project),
            ['chromium', 'mobile'],
        )
    })
})

describe('formatSummary', () => {
    test('says in one line that no test was flaky or failed', () => {
        const summary = formatSummary(reportWith([], { expected: 12, skipped: 2 }), 'E2E tests (desktop)')

        assert.equal(summary, '**E2E tests (desktop):** no flaky or failed tests (12 passed, 2 skipped).\n')
    })

    test('lists every flaky and failed test in a table', () => {
        const report = reportWith([fileWithProblems], { expected: 1, unexpected: 1, flaky: 1, skipped: 1 })

        assert.equal(
            formatSummary(report, 'E2E tests (mobile)'),
            [
                '**E2E tests (mobile):** 1 flaky, 1 failed (1 passed, 1 skipped). ' +
                    'A flaky test passed only on a retry and fails the job as well.',
                '',
                '| Result | Project | Test | Location |',
                '| --- | --- | --- | --- |',
                '| Flaky | chromium | queue › after a double click › keeps the song | player.spec.ts:42 |',
                '| Failed | chromium | plays a song | player.spec.ts:10 |',
                '',
            ].join('\n'),
        )
    })

    test('counts the errors outside of the tests', () => {
        const report = reportWith([], { expected: 0 }, [{ message: 'globalSetup failed' }])

        assert.equal(
            formatSummary(report, 'E2E tests'),
            '**E2E tests:** no flaky or failed tests ' +
                '(0 passed, 0 skipped, 1 error(s) outside of the tests).\n',
        )
    })

    test('says in one line that there is no report', () => {
        assert.equal(
            formatSummary(null, 'E2E tests (themes)'),
            '**E2E tests (themes):** no report, the tests did not run to the end.\n',
        )
    })
})

describe('summarizeFile', () => {
    test('says in one line that a report cannot be read', () => {
        const folder = mkdtempSync(path.join(tmpdir(), 'e2e-summary-'))
        try {
            const file = path.join(folder, 'results.json')
            writeFileSync(file, '{"suites": [')

            assert.equal(
                summarizeFile(file, 'E2E tests'),
                '**E2E tests:** the report cannot be read, the tests may not have run to the end.\n',
            )
        } finally {
            rmSync(folder, { recursive: true, force: true })
        }
    })

    test('reads a missing report as none', () => {
        assert.equal(
            summarizeFile(path.join(tmpdir(), 'e2e-summary-missing', 'results.json'), 'E2E tests'),
            '**E2E tests:** no report, the tests did not run to the end.\n',
        )
    })
})

describe('escapeCell', () => {
    test('keeps a cell on one line without column separators or HTML', () => {
        assert.equal(escapeCell('a | b\n  <c> & d'), 'a \\| b &lt;c&gt; &amp; d')
    })
})

describe('parseArguments', () => {
    test('reads the report and the title', () => {
        assert.deepEqual(parseArguments(['results.json', '--title', 'E2E tests (desktop)']), {
            file: 'results.json',
            title: 'E2E tests (desktop)',
        })
    })

    test('uses a default title', () => {
        assert.deepEqual(parseArguments(['results.json']), { file: 'results.json', title: 'E2E tests' })
    })

    test('needs a report', () => {
        assert.throws(() => parseArguments(['--title', 'E2E tests']), /Usage/)
    })

    test('refuses a second report and a title without a value', () => {
        assert.throws(() => parseArguments(['a.json', 'b.json']), /Unexpected argument/)
        assert.throws(() => parseArguments(['a.json', '--title']), /needs a value/)
    })
})
