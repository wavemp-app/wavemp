import type { FullConfig } from '@playwright/test'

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

/**
 * Waits before any test until the WaveMP instance answers its health check
 * (GET /api/v1/health with 200, healthy or degraded), so no test meets an instance that is still
 * starting. Docker publishes the port of a container before the app in it listens: until then a
 * connection is accepted and closed without an answer, which failed the first request of the
 * setup within milliseconds. The same holds for the port forwarding of the Playwright container on
 * Windows and macOS (scripts/forward-port.mjs), which starts together with the tests.
 */
export default async function waitForInstance(config: FullConfig): Promise<void> {
    const health = new URL('/api/v1/health', baseUrlOf(config))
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
