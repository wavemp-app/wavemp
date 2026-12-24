import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type { ApiKey } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'

export type AdminApiKeysLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/**
 * The personal API keys of all profiles for the administration, in the order of the server (by
 * profile, then the newest first). Revoking passes errors on to the page and loads the list again.
 * Keys go away with their profile, so the page refreshes the list when the profiles change.
 */
export const useAdminApiKeysStore = defineStore('adminApiKeys', () => {
    const keys = ref<ApiKey[]>([])
    const status = ref<AdminApiKeysLoadStatus>('idle')

    async function loadKeys(): Promise<void> {
        keys.value = await fetchAllPages(
            async (offset, limit) =>
                (await apiClient.GET('/api/v1/api-keys', { params: { query: { offset, limit } } }))
                    .data,
        )
    }

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            await loadKeys()
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    /** Loads the list again without showing it as loading, e.g. after a profile changed. */
    async function refresh(): Promise<void> {
        await loadKeys().catch(() => undefined)
    }

    async function revoke(id: string): Promise<void> {
        try {
            await apiClient.DELETE('/api/v1/api-keys/{id}', { params: { path: { id } } })
        } finally {
            await refresh()
        }
    }

    return { keys, status, load, refresh, revoke }
})
