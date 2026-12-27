// Turns the JSON report of the E2E tests into Markdown for the summary of a job of the CI, used in
// test.yml.
//
// Usage (from the root of the repository):
//   node .github/scripts/e2e-summary.mjs <report.json> [--title <title>] >> "$GITHUB_STEP_SUMMARY"
//
// In the CI, playwright.config.ts adds Playwright's JSON reporter, which writes
// tests/WaveMP.E2E/test-results/results.json. The tests run in the Playwright image, which does not
// see the summary file of the job, so this script reads the report on the runner afterwards. It
// lists every flaky test (failed, then passed on a retry; failOnFlakyTests fails the run for it)
// and every failed test with its project; without either it prints a single line. A missing report
// (the tests did not run to the end) and a report that cannot be read are a line as well. Exits with
// 0 for every report: the step of the tests decides whether the job fails.

import { existsSync, readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

/** The results listed in the table, in this order, and their names there. */
const listedStatuses = { flaky: 'Flaky', unexpected: 'Failed' }

/**
 * The flaky and failed tests of a JSON report of Playwright: result, project, file and line, and
 * the titles from the outermost describe block to the test. Flaky tests come first, each group in
 * the order of the report.
 */
export function findProblems(report) {
    const problems = []
    const visit = (suite, titles) => {
        for (const spec of suite.specs ?? []) {
            for (const test of spec.tests ?? []) {
                if (Object.hasOwn(listedStatuses, test.status)) {
                    problems.push({
                        status: test.status,
                        project: test.projectName,
                        location: `${spec.file}:${spec.line}`,
                        titles: [...titles, spec.title],
                    })
                }
            }
        }
        for (const child of suite.suites ?? []) {
            visit(child, [...titles, child.title])
        }
    }
    // The suites at the top are the files; their titles are the paths already in the location.
    for (const file of report.suites ?? []) {
        visit(file, [])
    }
    const order = Object.keys(listedStatuses)
    return problems.sort((a, b) => order.indexOf(a.status) - order.indexOf(b.status))
}

/** Text for a cell of a Markdown table: no line breaks, no column separators, no HTML. */
export function escapeCell(text) {
    return String(text)
        .replace(/\s*[\r\n]+\s*/g, ' ')
        .replaceAll('&', '&amp;')
        .replaceAll('<', '&lt;')
        .replaceAll('>', '&gt;')
        .replaceAll('|', '\\|')
}

/** The Markdown summary of a report (null: there is none), headed by the title. */
export function formatSummary(report, title) {
    if (report === null) {
        return `**${title}:** no report, the tests did not run to the end.\n`
    }
    const stats = report.stats ?? {}
    const problems = findProblems(report)
    const flaky = problems.filter((problem) => problem.status === 'flaky').length
    const failed = problems.length - flaky
    const errors = (report.errors ?? []).length
    const counts = `${stats.expected ?? 0} passed, ${stats.skipped ?? 0} skipped`
    const outside = errors > 0 ? `, ${errors} error(s) outside of the tests` : ''
    if (problems.length === 0) {
        return `**${title}:** no flaky or failed tests (${counts}${outside}).\n`
    }
    const lines = [
        `**${title}:** ${flaky} flaky, ${failed} failed (${counts}${outside}). ` +
            'A flaky test passed only on a retry and fails the job as well.',
        '',
        '| Result | Project | Test | Location |',
        '| --- | --- | --- | --- |',
        ...problems.map((problem) => {
            const cells = [
                listedStatuses[problem.status],
                problem.project,
                problem.titles.join(' › '),
                problem.location,
            ]
            return `| ${cells.map(escapeCell).join(' | ')} |`
        }),
    ]
    return `${lines.join('\n')}\n`
}

/** The path of the report and the title from the arguments of the command line. */
export function parseArguments(argv) {
    let file
    let title = 'E2E tests'
    for (let index = 0; index < argv.length; index++) {
        if (argv[index] === '--title') {
            title = argv[++index]
            if (title === undefined) {
                throw new Error('--title needs a value.')
            }
        } else if (file === undefined) {
            file = argv[index]
        } else {
            throw new Error(`Unexpected argument "${argv[index]}".`)
        }
    }
    if (file === undefined) {
        throw new Error('Usage: node .github/scripts/e2e-summary.mjs <report.json> [--title <title>]')
    }
    return { file, title }
}

/** The Markdown summary of the report in a file: missing, unreadable or read. */
export function summarizeFile(file, title) {
    if (!existsSync(file)) {
        return formatSummary(null, title)
    }
    let report
    try {
        report = JSON.parse(readFileSync(file, 'utf8'))
    } catch {
        return `**${title}:** the report cannot be read, the tests may not have run to the end.\n`
    }
    return formatSummary(report, title)
}

function main() {
    const { file, title } = parseArguments(process.argv.slice(2))
    process.stdout.write(summarizeFile(file, title))
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    main()
}
