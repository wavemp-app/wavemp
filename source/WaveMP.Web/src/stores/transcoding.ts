import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type {
    TranscodeJob,
    TranscodingSettings,
    TranscodingStatus,
    UpdateTranscodingSettings,
} from '@/api/generated/schema'

export type TranscodingLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/** Running transcodes the admin page shows at most. */
export const transcodeJobLimit = 50

/**
 * Transcoding for the admin page: its status with the hardware acceleration, the running
 * transcodes and the settings. Cancelling and saving pass errors on to the page, which shows them.
 */
export const useTranscodingStore = defineStore('transcoding', () => {
    const status = ref<TranscodingStatus | null>(null)
    const jobs = ref<TranscodeJob[]>([])
    const loadStatus = ref<TranscodingLoadStatus>('idle')
    const settings = ref<TranscodingSettings | null>(null)
    const settingsStatus = ref<TranscodingLoadStatus>('idle')

    /** Loads status and running transcodes. */
    async function load(): Promise<void> {
        if (!status.value) {
            loadStatus.value = 'loading'
        }

        try {
            const [current, page] = await Promise.all([
                apiClient.GET('/api/v1/transcoding/status').then(({ data }) => data),
                apiClient
                    .GET('/api/v1/transcoding/jobs', {
                        params: { query: { limit: transcodeJobLimit } },
                    })
                    .then(({ data }) => data),
            ])
            status.value = current ?? null
            jobs.value = page?.items ?? []
            loadStatus.value = 'ready'
        } catch {
            loadStatus.value = 'error'
        }
    }

    /** Stops a running transcode, then loads the list again. */
    async function cancel(jobId: string): Promise<void> {
        await apiClient.DELETE('/api/v1/transcoding/jobs/{jobId}', { params: { path: { jobId } } })
        await load()
    }

    async function loadSettings(): Promise<void> {
        settingsStatus.value = 'loading'
        try {
            settings.value = (await apiClient.GET('/api/v1/settings/transcoding')).data ?? null
            settingsStatus.value = 'ready'
        } catch {
            settingsStatus.value = 'error'
        }
    }

    async function updateSettings(
        changes: UpdateTranscodingSettings,
    ): Promise<TranscodingSettings | null> {
        const saved =
            (await apiClient.PATCH('/api/v1/settings/transcoding', { body: changes })).data ?? null
        if (saved) {
            settings.value = saved
        }

        return saved
    }

    return {
        status,
        jobs,
        loadStatus,
        settings,
        settingsStatus,
        load,
        cancel,
        loadSettings,
        updateSettings,
    }
})
