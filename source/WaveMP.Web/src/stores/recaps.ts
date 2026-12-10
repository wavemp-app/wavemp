import { defineStore } from 'pinia'
import { computed, ref, watch } from 'vue'
import {
    RecapPeriodObject,
    RecapShareScopeObject,
    type ListeningStatistics,
    type RecapPeriod,
    type RecapShare,
} from '@/api/generated/models'
import { fetchAllPages } from '@/api/paging'
import { getStatistics, listRecapShares, shareRecap, stopSharingRecap } from '@/recaps/api'
import {
    browserTimeZone,
    compareDays,
    customRange,
    defaultCustomRange,
    defaultRecapPeriod,
    formatDay,
    todayIn,
    type CalendarDay,
    type CustomRange,
} from '@/recaps/periods'
import { useSessionStore } from '@/stores/session'

export type RecapStatus = 'idle' | 'loading' | 'ready' | 'error' | 'invalid'

function sameDay(value: unknown, day: CalendarDay | null): boolean {
    const other = value as Partial<CalendarDay> | null | undefined
    if (!day || !other) {
        return !day && !other
    }
    return other.year === day.year && other.month === day.month && other.day === day.day
}

/**
 * What the pages ask the server for: a period that ends today (the server counts its days), or a
 * custom period with the days of the date fields.
 */
export interface PeriodSelection {
    readonly period: RecapPeriod
    /** First day of a custom period; null for the others and from the first play on. */
    readonly from: CalendarDay | null
    /** Last day of a custom period; null for the others. */
    readonly to: CalendarDay | null
}

function keyOf(selection: PeriodSelection, today: CalendarDay): string {
    const day = (value: CalendarDay | null) => (value ? formatDay(value) : '')
    return [selection.period, day(selection.from), day(selection.to), formatDay(today)].join('/')
}

/**
 * The period of the recap and the statistics, shared by both pages, the statistics of that period
 * and the recaps the profile shares with the other profiles. Days and hours are counted in the
 * time zone of the browser; the server counts the days of the periods that end today and returns
 * them with the statistics.
 */
export const useRecapsStore = defineStore('recaps', () => {
    const session = useSessionStore()
    const timeZone = browserTimeZone()
    const today = ref<CalendarDay>(todayIn(timeZone))
    const period = ref<RecapPeriod>(defaultRecapPeriod)
    const custom = ref<CustomRange>(defaultCustomRange(today.value))
    const statistics = ref<ListeningStatistics | null>(null)
    const status = ref<RecapStatus>('idle')
    let loadedKey: string | null = null
    let generation = 0

    /** The shown period; null for a custom period whose days are not valid. */
    const selection = computed<PeriodSelection | null>(() => {
        if (period.value !== RecapPeriodObject.Custom) {
            return { period: period.value, from: null, to: null }
        }

        const days = customRange(custom.value)
        return days ? { period: period.value, from: days.from, to: days.to } : null
    })

    /** Loads the statistics of the period unless they are loaded or loading already. */
    async function load(force = false): Promise<void> {
        // A new day moves the periods that end today: their statistics are loaded again.
        const now = todayIn(timeZone)
        if (compareDays(now, today.value) !== 0) {
            today.value = now
        }
        const current = selection.value
        if (!current) {
            generation++
            loadedKey = null
            statistics.value = null
            status.value = 'invalid'
            return
        }

        const key = keyOf(current, today.value)
        if (!force && key === loadedKey && status.value !== 'error') {
            return
        }

        const run = ++generation
        loadedKey = key
        status.value = 'loading'
        try {
            const result = await getStatistics({ ...current, timeZone })
            if (run === generation) {
                statistics.value = result ?? null
                status.value = 'ready'
            }
        } catch {
            if (run === generation) {
                loadedKey = null
                status.value = 'error'
            }
        }
    }

    function setPeriod(value: RecapPeriod): void {
        period.value = value
    }

    function setCustom(value: CustomRange): void {
        custom.value = { ...value }
    }

    const ownShares = ref<RecapShare[]>([])
    const sharesStatus = ref<'idle' | 'loading' | 'ready' | 'error'>('idle')

    async function loadOwnShares(): Promise<void> {
        sharesStatus.value = 'loading'
        try {
            ownShares.value = await fetchAllPages((offset, limit) =>
                listRecapShares(RecapShareScopeObject.Own, offset, limit),
            )
            sharesStatus.value = 'ready'
        } catch {
            sharesStatus.value = 'error'
        }
    }

    /**
     * The share of the shown period, if the profile shares it: the same period in the same time
     * zone that ends on the same day (the last day the server counted, or the last day of a custom
     * period, which also has to start on the same day).
     */
    const currentShare = computed(() => {
        const current = selection.value
        const lastDay = current?.to ?? statistics.value?.to ?? null
        if (!current || !lastDay) {
            return undefined
        }
        return ownShares.value.find(
            (share) =>
                share.period === current.period &&
                share.timeZone === timeZone &&
                sameDay(share.to, lastDay as CalendarDay) &&
                (current.period !== RecapPeriodObject.Custom || sameDay(share.from, current.from)),
        )
    })

    /** Shares the shown period with the other profiles, or changes the design of its share. */
    async function share(design: string): Promise<void> {
        const current = selection.value
        if (!current) {
            return
        }
        const shared = await shareRecap({ ...current, timeZone, design })
        if (shared?.id) {
            ownShares.value = [shared, ...ownShares.value.filter((item) => item.id !== shared.id)]
        }
    }

    async function stopSharing(id: string): Promise<void> {
        await stopSharingRecap(id)
        ownShares.value = ownShares.value.filter((item) => item.id !== id)
    }

    function clear(): void {
        generation++
        loadedKey = null
        statistics.value = null
        status.value = 'idle'
        ownShares.value = []
        sharesStatus.value = 'idle'
    }

    watch(
        () => session.token,
        () => clear(),
    )

    return {
        timeZone,
        period,
        custom,
        selection,
        statistics,
        status,
        load,
        setPeriod,
        setCustom,
        ownShares,
        sharesStatus,
        loadOwnShares,
        currentShare,
        share,
        stopSharing,
    }
})
