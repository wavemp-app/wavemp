import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type { ImportFolderSettings, UpdateImportFolderSettings } from '@/api/generated/schema'

export type ImportFolderSettingsStatus = 'idle' | 'loading' | 'ready' | 'error'

/** Settings of the import folder. Changes pass errors on to the page, which shows them. */
export const useImportFolderSettingsStore = defineStore('importFolderSettings', () => {
    const settings = ref<ImportFolderSettings | null>(null)
    const status = ref<ImportFolderSettingsStatus>('idle')

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            settings.value = (await apiClient.GET('/api/v1/settings/import-folder')).data ?? null
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    async function update(
        changes: UpdateImportFolderSettings,
    ): Promise<ImportFolderSettings | null> {
        const saved =
            (await apiClient.PATCH('/api/v1/settings/import-folder', { body: changes })).data ??
            null
        if (saved) {
            settings.value = saved
        }

        return saved
    }

    return { settings, status, load, update }
})
