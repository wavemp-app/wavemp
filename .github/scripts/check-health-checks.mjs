// Check that no health check of a container can leave a process behind for PID 1 of the container,
// used locally and in CI.
//
// Usage (from any directory, needs docker compose):
//   node .github/scripts/check-health-checks.mjs
//
// Docker kills a health check that runs longer than its timeout. A check in the shell form
// (CMD-SHELL, a plain string, or --health-cmd of docker run and of the service containers of a
// workflow) runs its command as a child of a shell, and when Docker kills the shell, the command is
// left to PID 1 of the container. In the image of PostgreSQL that is the postmaster: it takes the
// exit of a process it does not know for a crash of a server process and restarts all connections,
// so the server answers errors until the database has recovered. Therefore:
// - every health check of a compose file that git tracks uses the exec form ["CMD", ...]; the
//   template of TrueNAS is left out, it is no compose file but a template of the app catalog,
//   whose library writes the health check of the database;
// - every service container of a workflow with --health-cmd starts with --init, whose init process
//   takes such processes instead of the program of the image;
// - the documentation (README.md and docs/) shows no health check in the shell form.
// Exits with 0 if there is none, otherwise with 1.

import { execFileSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

export const scriptsDirectory = path.dirname(fileURLToPath(import.meta.url))
export const repositoryRoot = path.resolve(scriptsDirectory, '..', '..')

/** A compose file by its name: compose.yaml, docker-compose.dev.yml, compose.e2e.yml and so on. */
const composeFile = /(^|\/)(docker-)?compose(\.[^/]+)?\.ya?ml$/

/** The template of TrueNAS, which only looks like a compose file. */
const truenasTemplate = /^deploy\/truenas\//

/** Whether the file at the path (relative, forward slashes) is a compose file that is checked. */
export function isComposeFile(relativePath) {
    return composeFile.test(relativePath) && !truenasTemplate.test(relativePath)
}

/** Whether the file at the path is a workflow of GitHub Actions. */
export function isWorkflowFile(relativePath) {
    return /^\.github\/workflows\/[^/]+\.ya?ml$/.test(relativePath)
}

/** Whether the file at the path is documentation that may show compose files. */
export function isDocumentationFile(relativePath) {
    return relativePath === 'README.md' || /^docs\/.*\.md$/.test(relativePath)
}

/**
 * The services of a resolved compose file (the JSON of `docker compose config --format json`) whose
 * health check runs in a shell, as { service, test }.
 */
export function findShellHealthChecks(config) {
    const found = []
    for (const [service, definition] of Object.entries(config?.services ?? {})) {
        const test = definition?.healthcheck?.test
        if (test === undefined || definition.healthcheck.disable === true) {
            continue
        }
        if (typeof test === 'string' || test[0] === 'CMD-SHELL') {
            found.push({ service, test })
        }
    }
    return found
}

/**
 * The options of the service containers of a workflow (the text of the file) that set --health-cmd
 * without --init, as { line, options }: line is the number of the line with "options:".
 */
export function findServiceOptionsWithoutInit(workflow) {
    const lines = workflow.split(/\r?\n/)
    const found = []
    for (let index = 0; index < lines.length; index++) {
        const match = /^(\s*)options:\s*(.*)$/.exec(lines[index])
        if (!match) {
            continue
        }
        const indent = match[1].length
        const parts = [match[2]]
        for (let next = index + 1; next < lines.length; next++) {
            const line = lines[next]
            if (line.trim() !== '' && line.length - line.trimStart().length <= indent) {
                break
            }
            parts.push(line.trim())
        }
        const options = parts.join(' ').replace(/^[>|]-?\s*/, '').trim()
        if (/(^|\s)--health-cmd(\s|=)/.test(options) && !/(^|\s)--init(\s|$)/.test(options)) {
            found.push({ line: index + 1, options })
        }
    }
    return found
}

/** The numbers of the lines of a document that show a health check in the shell form. */
export function findShellHealthChecksInDocumentation(text) {
    return text
        .split(/\r?\n/)
        .flatMap((line, index) => (/["']CMD-SHELL["']/.test(line) ? [index + 1] : []))
}

/** The message for a service of a compose file whose health check runs in a shell. */
export function formatShellHealthCheck(file, found) {
    return (
        `${file}: the health check of service ${found.service} runs in a shell ` +
        `(${JSON.stringify(found.test)}); use the exec form, for example ` +
        `["CMD", "pg_isready", "-U", "wavemp", "-d", "wavemp"].`
    )
}

/** The message for options of a service container with --health-cmd but without --init. */
export function formatOptionsWithoutInit(file, found) {
    return (
        `${file}:${found.line}: a service container runs its health check in a shell ` +
        '(--health-cmd) without --init; add --init to its options.'
    )
}

/** The message for a line of the documentation with a health check in the shell form. */
export function formatDocumentationLine(file, line) {
    return `${file}:${line}: shows a health check in the shell form (CMD-SHELL); show the exec form ["CMD", ...].`
}

/** The files that git tracks, relative to the repository root. */
export function listTrackedFiles() {
    return execFileSync('git', ['ls-files', '-z'], { cwd: repositoryRoot, encoding: 'utf8' })
        .split('\0')
        .filter(Boolean)
}

/**
 * The resolved compose file, as `docker compose config` prints it. The variables the files require
 * (DB_PASSWORD) or that the app catalogs set (AppID, TZ, PUID, PGID) get placeholders, since the
 * check does not start anything.
 */
export function resolveComposeFile(file) {
    const output = execFileSync('docker', ['compose', '-f', file, 'config', '--format', 'json'], {
        cwd: repositoryRoot,
        encoding: 'utf8',
        stdio: ['ignore', 'pipe', 'pipe'],
        env: {
            ...process.env,
            DB_PASSWORD: process.env.DB_PASSWORD || 'check-health-checks',
            AppID: process.env.AppID || 'wavemp',
            TZ: process.env.TZ || 'Etc/UTC',
            PUID: process.env.PUID || '1000',
            PGID: process.env.PGID || '1000',
        },
    })
    return JSON.parse(output)
}

function main() {
    const files = listTrackedFiles()
    const composeFiles = files.filter(isComposeFile)
    const workflows = files.filter(isWorkflowFile)
    const documents = files.filter(isDocumentationFile)
    const read = (file) => readFileSync(path.join(repositoryRoot, file), 'utf8')
    const problems = [
        ...composeFiles.flatMap((file) =>
            findShellHealthChecks(resolveComposeFile(file)).map((found) =>
                formatShellHealthCheck(file, found),
            ),
        ),
        ...workflows.flatMap((file) =>
            findServiceOptionsWithoutInit(read(file)).map((found) =>
                formatOptionsWithoutInit(file, found),
            ),
        ),
        ...documents.flatMap((file) =>
            findShellHealthChecksInDocumentation(read(file)).map((line) =>
                formatDocumentationLine(file, line),
            ),
        ),
    ]
    for (const problem of problems) {
        console.error(problem)
    }
    if (problems.length > 0) {
        process.exit(1)
    }
    console.log(
        `No health check of ${composeFiles.length} compose file(s), ${workflows.length} workflow(s) ` +
            `and ${documents.length} document(s) runs in a shell that could leave a process to PID 1.`,
    )
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    main()
}
