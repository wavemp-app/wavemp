import { defineStore } from 'pinia'
import { computed, ref } from 'vue'
import { apiClient } from '@/api/client'
import { type Job } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'
import { problemCodeOf } from '@/api/problems'

export type JobsStatus = 'idle' | 'loading' | 'ready' | 'error'
export type JobRunResult = 'started' | 'alreadyRunning' | 'error'

/** Background jobs for the admin page. */
export const useJobsStore = defineStore('jobs', () => {
    const jobs = ref<Job[]>([])
    const status = ref<JobsStatus>('idle')

    const anyActive = computed(() => jobs.value.some((job) => job.state && job.state !== 'Idle'))

    async function load(): Promise<void> {
        if (jobs.value.length === 0) {
            status.value = 'loading'
        }

        try {
            jobs.value = await fetchAllPages(async (offset, limit) => {
                const { data } = await apiClient.GET('/api/v1/jobs', {
                    params: { query: { offset, limit } },
                })
                return data
            })
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    /** Starts a run of the job now. */
    async function run(id: string): Promise<JobRunResult> {
        try {
            await apiClient.POST('/api/v1/jobs/{id}/runs', { params: { path: { id } } })
            return 'started'
        } catch (error) {
            return problemCodeOf(error) === 'job.already_running' ? 'alreadyRunning' : 'error'
        }
    }

    return { jobs, status, anyActive, load, run }
})
