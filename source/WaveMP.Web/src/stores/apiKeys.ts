import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type { ApiKey, ApiKeyPermission } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'

export type ApiKeysLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/**
 * The personal API keys of the current profile and the permissions it may grant them, both as
 * the server lists them. A new key is returned once by `create` and never kept here. Changes pass
 * errors on to the page, which shows them, and load the list again from the server.
 */
export const useApiKeysStore = defineStore('apiKeys', () => {
    const keys = ref<ApiKey[]>([])
    const grantable = ref<ApiKeyPermission[]>([])
    const status = ref<ApiKeysLoadStatus>('idle')

    async function loadKeys(): Promise<void> {
        keys.value = await fetchAllPages(
            async (offset, limit) =>
                (
                    await apiClient.GET('/api/v1/me/api-keys', {
                        params: { query: { offset, limit } },
                    })
                ).data,
        )
    }

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            const [, permissions] = await Promise.all([
                loadKeys(),
                apiClient.GET('/api/v1/me/api-keys/permissions'),
            ])
            grantable.value = permissions.data?.permissions ?? []
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    /** Creates a key; returns the key itself for showing once. */
    async function create(name: string, permissions: ApiKeyPermission[]): Promise<string> {
        const { data: created } = await apiClient.POST('/api/v1/me/api-keys', {
            body: { name, permissions },
        })
        await loadKeys().catch(() => undefined)
        return created?.key ?? ''
    }

    async function revoke(id: string): Promise<void> {
        try {
            await apiClient.DELETE('/api/v1/me/api-keys/{id}', { params: { path: { id } } })
        } finally {
            await loadKeys().catch(() => undefined)
        }
    }

    return { keys, grantable, status, load, create, revoke }
})
