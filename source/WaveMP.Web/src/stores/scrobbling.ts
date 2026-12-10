import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type {
    ScrobbleService,
    ScrobblingService,
    ScrobblingTestResult,
} from '@/api/generated/schema'

export type ScrobblingLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/**
 * The scrobbling services of the current profile with their connection. Connecting and
 * disconnecting pass errors on to the page, which shows them.
 */
export const useScrobblingStore = defineStore('scrobbling', () => {
    const services = ref<ScrobblingService[]>([])
    const status = ref<ScrobblingLoadStatus>('idle')

    function replace(service: ScrobblingService | undefined): void {
        if (!service?.service) {
            return
        }

        const index = services.value.findIndex((item) => item.service === service.service)
        if (index < 0) {
            services.value = [...services.value, service]
        } else {
            services.value = services.value.map((item, position) =>
                position === index ? service : item,
            )
        }
    }

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            const { data: scrobbling } = await apiClient.GET('/api/v1/me/scrobbling')
            services.value = scrobbling?.services ?? []
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    /**
     * Connects a service: the token of the Last.fm authorization or the personal token of
     * ListenBrainz. The server keeps only what it needs, encrypted.
     */
    async function connect(service: ScrobbleService, token: string): Promise<void> {
        const { data } = await apiClient.PUT('/api/v1/me/scrobbling/{service}', {
            params: { path: { service } },
            body: { token },
        })
        replace(data)
    }

    /** Disconnects a service; plays that were not sent yet are dropped. */
    async function disconnect(service: ScrobbleService): Promise<void> {
        await apiClient.DELETE('/api/v1/me/scrobbling/{service}', { params: { path: { service } } })
        await load()
    }

    /**
     * Asks the service whether it still accepts the connection; the state of the service follows
     * the answer (a revoked access is marked, an accepted one is active again).
     */
    async function test(service: ScrobbleService): Promise<ScrobblingTestResult | undefined> {
        const { data: result } = await apiClient.POST('/api/v1/me/scrobbling/{service}/tests', {
            params: { path: { service } },
        })
        replace(result?.service ?? undefined)
        return result?.result ?? undefined
    }

    return { services, status, load, connect, disconnect, test }
})
