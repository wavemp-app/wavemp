<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { Job } from '@/api/generated/models'
import {
    activityOf,
    dailyScheduleKey,
    durationSeconds,
    errorLabelKey,
    jobNameKey,
    jobScheduleKey,
    lastRunOf,
    renewableJobs,
    runDateTimeFormat,
    statusPresentation,
} from '@/admin/presentation'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * Background jobs with their last and next run and a button to run them now; jobs that can do all
 * their work again (the song analysis) have a second button for that.
 */
withDefaults(
    defineProps<{
        jobs: readonly Job[]
        /** Id of the job whose start is being requested. */
        starting?: string | null
    }>(),
    { starting: null },
)

const emit = defineEmits<{
    run: [id: string]
    /** Run the job again for the whole library. */
    renew: [id: string]
}>()

const { t } = useI18n()
const format = useFormat()

function name(job: Job): string {
    const key = jobNameKey(job.id)
    return key ? t(key) : (job.id ?? '')
}

function state(job: Job): string {
    return activityOf(job.state === 'Idle' ? null : job.state)
}

/** Badge of the last run; none for a job that has not run yet. */
function runStatus(job: Job) {
    return statusPresentation(lastRunOf(job)?.status)
}

function runDate(job: Job): Date | null {
    const run = lastRunOf(job)
    return run?.startedAt ?? run?.queuedAt ?? null
}

function dateTime(date: Date): string {
    return format.date(date, runDateTimeFormat)
}
</script>

<template>
    <ul data-part="job-list" :aria-label="t('adminJobs.list')">
        <li
            v-for="job in jobs"
            :key="job.id ?? ''"
            data-part="job-item"
            :data-item="job.id"
            :data-state="state(job)"
        >
            <div data-part="job-info">
                <span data-part="job-name">{{ name(job) }}</span>
                <span data-part="job-meta">
                    <span
                        v-if="runStatus(job)"
                        data-part="badge"
                        :data-state="runStatus(job)?.token"
                    >
                        <span data-part="label">{{ t(runStatus(job)?.labelKey ?? '') }}</span>
                    </span>
                    <span v-if="runDate(job)" data-part="label">{{
                        t('adminJobs.lastRun', { date: dateTime(runDate(job)!) })
                    }}</span>
                    <span v-else data-part="label">{{ t('adminJobs.never') }}</span>
                    <span
                        v-if="durationSeconds(lastRunOf(job)?.durationMilliseconds) !== null"
                        data-part="label"
                        >{{
                            t('adminJobs.duration', {
                                duration: format.duration(
                                    durationSeconds(lastRunOf(job)?.durationMilliseconds) ?? 0,
                                ),
                            })
                        }}</span
                    >
                    <span v-if="job.nextRunAt" data-part="label">{{
                        t('adminJobs.nextRun', { date: dateTime(job.nextRunAt) })
                    }}</span>
                    <span v-if="job.dailyAt" data-part="label">{{
                        t(dailyScheduleKey('adminJobs', job.timeZone), {
                            time: job.dailyAt,
                            timeZone: job.timeZone,
                        })
                    }}</span>
                    <span v-else-if="job.intervalMinutes" data-part="label">{{
                        t('adminJobs.schedule', { minutes: format.number(job.intervalMinutes) })
                    }}</span>
                    <span v-else data-part="label">{{ t(jobScheduleKey(job.id)) }}</span>
                </span>
                <span v-if="errorLabelKey(lastRunOf(job)?.errorCode)" data-part="label">{{
                    t(errorLabelKey(lastRunOf(job)?.errorCode) ?? '')
                }}</span>
            </div>
            <div data-part="job-actions">
                <BaseButton
                    icon="run-job"
                    :label="t('adminJobs.runNow')"
                    :disabled="state(job) !== 'idle' || starting === job.id"
                    @click="emit('run', job.id ?? '')"
                />
                <BaseButton
                    v-if="renewableJobs.has(job.id ?? '')"
                    icon="analyze-again"
                    data-item="renew"
                    :label="t('adminJobs.analyzeAll')"
                    :disabled="starting === job.id"
                    @click="emit('renew', job.id ?? '')"
                />
            </div>
        </li>
    </ul>
</template>
