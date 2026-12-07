// Check that the compose files of development and tests publish their ports on localhost only, used
// locally and in CI.
//
// Usage (from any directory, needs docker compose):
//   node .github/scripts/check-local-ports.mjs
//
// A development build (with the development database, test media and unfinished features) and the
// instances of the tests are not meant for the network, so every port they publish is bound to a
// loopback address, for example "127.0.0.1:${WAVEMP_PORT:-8080}:8080". The check reads every compose
// file that git tracks, except the ones for users: docker-compose.yml in the root and the templates
// of the app catalogs below deploy/, which have to be reachable in the network. It resolves each
// file with `docker compose config`, so variables and the long form of ports count as well, and
// reports every port that is published on all interfaces or on another address.
// Exits with 0 if every port is bound to a loopback address, otherwise with 1.

import { execFileSync } from 'node:child_process'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

export const scriptsDirectory = path.dirname(fileURLToPath(import.meta.url))
export const repositoryRoot = path.resolve(scriptsDirectory, '..', '..')

/** The host addresses that only the machine itself reaches. */
export const loopbackAddresses = new Set(['127.0.0.1', '::1', 'localhost'])

/** The compose files for users, which are reachable in the network on purpose. */
const userComposeFile = /^(docker-compose\.ya?ml|deploy\/.*)$/

/** A compose file by its name: compose.yaml, docker-compose.dev.yml, compose.e2e.yml and so on. */
const composeFile = /(^|\/)(docker-)?compose(\.[^/]+)?\.ya?ml$/

/** Whether the file at the path (relative, forward slashes) is a compose file of development or tests. */
export function isCheckedPath(relativePath) {
    return composeFile.test(relativePath) && !userComposeFile.test(relativePath)
}

/**
 * The ports of a resolved compose file (the JSON of `docker compose config --format json`) that are
 * not bound to a loopback address, as { service, published, target, hostIp }. A port without a host
 * port gets a random one on the host; published is null then.
 */
export function findOpenPorts(config) {
    const open = []
    for (const [service, definition] of Object.entries(config?.services ?? {})) {
        for (const port of definition?.ports ?? []) {
            const hostIp = port.host_ip ?? null
            if (hostIp !== null && loopbackAddresses.has(hostIp.replace(/^\[|\]$/g, ''))) {
                continue
            }
            open.push({ service, published: port.published ?? null, target: port.target, hostIp })
        }
    }
    return open
}

/** The message for a port of a file that is not bound to a loopback address. */
export function formatOpenPort(file, port) {
    const published = port.published ?? '<random port>'
    const where = port.hostIp === null ? 'all interfaces' : port.hostIp
    return (
        `${file}: service ${port.service} publishes port ${port.target} as ${published} on ${where}; ` +
        `bind it to localhost, for example "127.0.0.1:${port.published ?? port.target}:${port.target}".`
    )
}

/** The compose files of development and tests that git tracks, relative to the repository root. */
export function listComposeFiles() {
    return execFileSync('git', ['ls-files', '-z'], { cwd: repositoryRoot, encoding: 'utf8' })
        .split('\0')
        .filter(Boolean)
        .filter(isCheckedPath)
}

/**
 * The resolved compose file, as `docker compose config` prints it. A missing DB_PASSWORD gets a
 * placeholder, since the files require it but the check does not start anything.
 */
export function resolveComposeFile(file) {
    const output = execFileSync('docker', ['compose', '-f', file, 'config', '--format', 'json'], {
        cwd: repositoryRoot,
        encoding: 'utf8',
        env: { ...process.env, DB_PASSWORD: process.env.DB_PASSWORD || 'check-local-ports' },
    })
    return JSON.parse(output)
}

function main() {
    const files = listComposeFiles()
    const problems = files.flatMap((file) =>
        findOpenPorts(resolveComposeFile(file)).map((port) => formatOpenPort(file, port)),
    )
    for (const problem of problems) {
        console.error(problem)
    }
    if (problems.length > 0) {
        process.exit(1)
    }
    console.log(`The ports of ${files.length} compose file(s) of development and tests are bound to localhost.`)
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    main()
}
