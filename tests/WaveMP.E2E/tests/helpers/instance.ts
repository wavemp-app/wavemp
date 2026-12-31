import { request, type FullConfig } from '@playwright/test'
import { removeLeftovers } from './leftovers'

/**
 * How long the instance may take to answer that it is ready. A container that was just started
 * runs its migrations first, and on a busy machine that takes a while.
 */
const readyTimeout = 180_000

/** Pause between two questions to the instance that is not ready yet. */
const interval = 500

/** The address of the instance the projects run against. */
function baseUrlOf(config: FullConfig): string {
    const project = config.projects.find((item) => typeof item.use.baseURL === 'string')
    return project?.use.baseURL ?? 'http://localhost:8080'
}

/** Names of the Docker host inside a container of Docker Desktop. */
const dockerHostNames = ['host.docker.internal', 'gateway.docker.internal']

/**
 * Refuses an instance that the tests would reach through the Docker host: on Docker Desktop that
 * way lets single connections stall for 20 seconds and more under load, so a navigation never
 * commits and its test runs out of time in page.goto (scripts/playwright-image.ts). npm run
 * test:image runs the tests in the network of the instance instead.
 */
function rejectDockerHost(address: URL): void {
    if (dockerHostNames.includes(address.hostname)) {
        throw new Error(
            `E2E_BASE_URL ${address.origin} reaches the instance through the Docker host, where ` +
                'connections stall under load. Run the tests with npm run test:image (or ' +
                'test:webkit, test:themes), which joins the network of the instance.',
        )
    }
}

/**
 * Waits before any test until the WaveMP instance answers its health check
 * (GET /api/v1/health with 200, healthy or degraded), so no test meets an instance that is still
 * starting. Docker publishes the port of a container before the app in it listens: until then a
 * connection is accepted and closed without an answer, which failed the first request of the
 * setup within milliseconds. The same holds for the port forwarding of the Playwright container on
 * Windows and macOS (scripts/forward-port.mjs), which starts together with the tests.
 */
async function waitForInstance(baseUrl: string): Promise<void> {
    const health = new URL('/api/v1/health', baseUrl)
    rejectDockerHost(health)
    const deadline = Date.now() + readyTimeout
    let last = 'no answer'
    while (true) {
        try {
            const response = await fetch(health, { signal: AbortSignal.timeout(10_000) })
            if (response.ok) {
                return
            }

            last = `HTTP ${response.status}`
        } catch (error) {
            last =
                error instanceof Error
                    ? `${error.message} ${String(error.cause ?? '')}`
                    : String(error)
        }

        if (Date.now() >= deadline) {
            throw new Error(
                `WaveMP at ${health.origin} is not ready after ${readyTimeout / 1000} s: ${last}`,
            )
        }

        await new Promise((resolve) => setTimeout(resolve, interval))
    }
}

/**
 * Before any test: waits until the instance is ready (waitForInstance) and removes what an earlier
 * run left on it when it was killed before its cleanup ran (helpers/leftovers.ts).
 */
export default async function prepareInstance(config: FullConfig): Promise<void> {
    const baseUrl = baseUrlOf(config)
    await waitForInstance(baseUrl)

    const context = await request.newContext({ baseURL: baseUrl })
    try {
        await removeLeftovers(context)
    } finally {
        await context.dispose()
    }
}
