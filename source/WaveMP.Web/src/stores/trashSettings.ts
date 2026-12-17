import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type { TrashSettings, UpdateTrashSettings } from '@/api/generated/schema'

export type TrashSettingsStatus = 'idle' | 'loading' | 'ready' | 'error'

/** Settings of the trash. Changes pass errors on to the page, which shows them. */
export const useTrashSettingsStore = defineStore('trashSettings', () => {
    const settings = ref<TrashSettings | null>(null)
    const status = ref<TrashSettingsStatus>('idle')

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            settings.value = (await apiClient.GET('/api/v1/settings/trash')).data ?? null
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    async function update(changes: UpdateTrashSettings): Promise<TrashSettings | null> {
        const saved =
            (await apiClient.PATCH('/api/v1/settings/trash', { body: changes })).data ?? null
        if (saved) {
            settings.value = saved
        }

        return saved
    }

    return { settings, status, load, update }
})
