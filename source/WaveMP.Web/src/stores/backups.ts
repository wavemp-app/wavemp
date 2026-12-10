import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { apiClient } from '@/api/client'
import { type Backup, type BackupSummary, type Job } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'
import { problemCodeOf } from '@/api/problems'
import { isActive } from '@/admin/presentation'

export type BackupsStatus = 'idle' | 'loading' | 'ready' | 'error'
export type BackupStartResult = 'started' | 'alreadyRunning' | 'error'
export type BackupDeleteResult = 'deleted' | 'notFound' | 'error'

/**
 * Exports of the database for the admin page: the job that creates them (last and next run), the
 * list of the exports in the backup folder and their number and total size as the server counts
 * them.
 */
export const useBackupsStore = defineStore('backups', () => {
    const job = ref<Job | null>(null)
    const backups = ref<Backup[]>([])
    const summary = ref<BackupSummary | null>(null)
    const status = ref<BackupsStatus>('idle')

    /** Whether an export is queued or running. */
    const active = computed(() => isActive(job.value?.state === 'Idle' ? null : job.value?.state))

    async function load(): Promise<void> {
        if (!job.value) {
            status.value = 'loading'
        }

        try {
            const [loadedJob, loadedBackups, loadedSummary] = await Promise.all([
                apiClient
                    .GET('/api/v1/jobs/{id}', { params: { path: { id: 'database-backup' } } })
                    .then(({ data }) => data),
                fetchAllPages(async (offset, limit) => {
                    const { data } = await apiClient.GET('/api/v1/backups', {
                        params: { query: { offset, limit } },
                    })
                    return data
                }),
                apiClient.GET('/api/v1/backups/summary').then(({ data }) => data),
            ])
            job.value = loadedJob ?? null
            backups.value = loadedBackups
            summary.value = loadedSummary ?? null
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    /** Starts an export now. */
    async function create(): Promise<BackupStartResult> {
        try {
            await apiClient.POST('/api/v1/backups')
            return 'started'
        } catch (error) {
            return problemCodeOf(error) === 'job.already_running' ? 'alreadyRunning' : 'error'
        }
    }

    /** Deletes an export; the list is loaded again afterwards. */
    async function remove(id: string): Promise<BackupDeleteResult> {
        let result: BackupDeleteResult
        try {
            await apiClient.DELETE('/api/v1/backups/{id}', { params: { path: { id } } })
            result = 'deleted'
        } catch (error) {
            result = problemCodeOf(error) === 'backup.not_found' ? 'notFound' : 'error'
        }

        await load()
        return result
    }

    return { job, backups, summary, status, active, load, create, remove }
})
