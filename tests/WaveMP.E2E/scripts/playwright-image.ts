// Runs `playwright test` in the Playwright image of the CI (the one pinned in
// .github/workflows/test.yml) against a running WaveMP instance, for the scripts test:image,
// test:webkit and test:themes, and other scripts of this folder with the browsers of the image
// (measure:long-frames:image). The pages keep the origin of E2E_BASE_URL that the app and the tests
// expect.
//
// How the container reaches the instance:
// - On Linux it uses the network of the host, as the CI does.
// - Elsewhere, when the port of E2E_BASE_URL is published by a container (the instance of
//   docker compose), the Playwright container joins the network of that container, so
//   localhost is the instance itself; when the published port differs from the port the app
//   listens on in its container, scripts/forward-port.mjs forwards it inside that network.
// - The way back through the Docker host (host.docker.internal) is never taken: on Docker Desktop
//   for Windows it lets single connections stall for 20 seconds and more under load (measured: 136
//   of 14,252 requests next to two busy loops, against none of 83,369 inside the network of the
//   container). A navigation on such a connection never commits, and the test runs out of time
//   in page.goto (the profile selection at the start of a test, enhancements.spec.ts and
//   devices/corrections.spec.ts in a run through the Docker host). So an instance outside Docker
//   (dotnet run) is refused with a hint; tests/helpers/instance.ts refuses host.docker.internal
//   as E2E_BASE_URL for the same reason.

import { spawnSync } from 'node:child_process'
import { readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'

const e2eDirectory = fileURLToPath(new URL('..', import.meta.url))
const repositoryDirectory = path.resolve(e2eDirectory, '..', '..')

/** The Playwright image pinned in .github/workflows/test.yml. */
function playwrightImage(): string {
    const workflow = readFileSync(
        path.join(repositoryDirectory, '.github', 'workflows', 'test.yml'),
        'utf8',
    )
    const image = /PLAYWRIGHT_IMAGE:\s*(\S+)/.exec(workflow)?.[1]
    if (!image) {
        console.error('PLAYWRIGHT_IMAGE not found in .github/workflows/test.yml.')
        process.exit(1)
    }

    return image
}

/** How the Playwright container reaches the instance. */
interface InstanceNetwork {
    /** Arguments of `docker run` that connect the container. */
    readonly dockerArgs: readonly string[]
    /** Shell command that runs in the background before the tests (a port forwarding), or none. */
    readonly forwarding?: string
    /** The way, for the log. */
    readonly description: string
}

/** Output of a docker command, or an empty text when it fails. */
function docker(...args: string[]): string {
    const result = spawnSync('docker', args, { encoding: 'utf8' })
    return result.status === 0 ? result.stdout.trim() : ''
}

/**
 * The container that publishes the port on the host, and the port the app listens on in it, or
 * undefined when no single container publishes it.
 */
function publishingContainer(port: string): { name: string; port: string } | undefined {
    const names = docker('ps', '--filter', `publish=${port}`, '--format', '{{.Names}}')
        .split('\n')
        .filter(Boolean)
    if (names.length !== 1) {
        return undefined
    }

    // Lines like "8080/tcp -> 127.0.0.1:18080".
    for (const line of docker('port', names[0]!).split('\n')) {
        const match = /^(\d+)\/tcp -> .*:(\d+)$/.exec(line.trim())
        if (match && match[2] === port) {
            return { name: names[0]!, port: match[1]! }
        }
    }

    return undefined
}

function instanceNetwork(port: string): InstanceNetwork {
    if (process.platform === 'linux') {
        return { dockerArgs: ['--network', 'host'], description: 'the network of the host' }
    }

    const container = publishingContainer(port)
    if (container) {
        return {
            dockerArgs: ['--network', `container:${container.name}`],
            forwarding:
                container.port === port
                    ? undefined
                    : `node scripts/forward-port.mjs ${port} 127.0.0.1 ${container.port}`,
            description: `the network of the container ${container.name}`,
        }
    }

    console.error(
        `No single container publishes port ${port}. The Playwright container would reach the ` +
            'instance through the Docker host, where single connections stall under load and ' +
            'navigations of the tests never commit (see scripts/playwright-image.ts). Start the ' +
            'instance with docker compose (docker compose -f docker-compose.dev.yml up --build -d) ' +
            'and set E2E_BASE_URL to the port it publishes, or run npm test on this machine.',
    )
    process.exit(1)
}

/**
 * Runs `playwright test` with the arguments in the Playwright image against the instance of
 * E2E_BASE_URL (default http://localhost:8080), with the environment variables given, and exits
 * with its status.
 */
export function runInPlaywrightImage(
    name: string,
    playwrightArgs: readonly string[],
    environment: Readonly<Record<string, string>> = {},
): never {
    return runNodeInPlaywrightImage(
        name,
        ['node_modules/@playwright/test/cli.js', 'test', ...playwrightArgs],
        environment,
    )
}

/**
 * Runs node with the arguments (a script of this folder and its arguments) in the Playwright image
 * against the instance of E2E_BASE_URL (default http://localhost:8080), with the environment
 * variables given, and exits with its status.
 */
export function runNodeInPlaywrightImage(
    name: string,
    nodeArgs: readonly string[],
    environment: Readonly<Record<string, string>> = {},
): never {
    const image = playwrightImage()
    const baseUrl = new URL(process.env.E2E_BASE_URL ?? 'http://localhost:8080')
    const port = baseUrl.port || '80'
    const network = instanceNetwork(port)
    const quote = (arg: string) => `'${arg.replaceAll("'", "'\\''")}'`
    const test = ['node', ...nodeArgs].map(quote).join(' ')
    // The tests wait until the instance answers (tests/helpers/instance.ts), also through a port
    // forwarding that starts together with them.
    const command = network.forwarding ? `${network.forwarding} & ${test}` : test
    const linux = process.platform === 'linux'
    const passed = [
        'CI',
        'E2E_EXPECTED_VERSION',
        'E2E_EXPECTED_TRACKS',
        'E2E_GROUP',
        'E2E_VISUAL',
    ].filter((key) => process.env[key] !== undefined && !(key in environment))
    const variables = [
        ...passed.map((key) => `${key}=${process.env[key]}`),
        ...Object.entries(environment).map(([key, value]) => `${key}=${value}`),
        'HOME=/tmp',
        `E2E_BASE_URL=${baseUrl.origin}`,
    ]

    const dockerArgs = [
        'run',
        '--rm',
        '--init',
        '--ipc',
        'host',
        ...network.dockerArgs,
        ...(linux && process.getuid && process.getgid
            ? ['--user', `${process.getuid()}:${process.getgid()}`]
            : []),
        ...variables.flatMap((variable) => ['--env', variable]),
        '--volume',
        `${repositoryDirectory}:/repo`,
        '--workdir',
        '/repo/tests/WaveMP.E2E',
        image,
        'sh',
        '-c',
        command,
    ]

    console.log(
        `${name} in ${image.split('@')[0]} against ${baseUrl.origin} ` +
            `through ${network.description}`,
    )
    const result = spawnSync('docker', dockerArgs, { stdio: 'inherit' })
    process.exit(result.status ?? 1)
}
