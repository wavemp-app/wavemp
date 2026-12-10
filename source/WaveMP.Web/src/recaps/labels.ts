// Message keys and data-item values of the periods.

import { type RecapPeriod } from '@/api/generated/schema'

const labelKeys: Record<RecapPeriod, string> = {
    LastMonth: 'recap.periods.lastMonth',
    LastThreeMonths: 'recap.periods.lastThreeMonths',
    LastYear: 'recap.periods.lastYear',
    CurrentYear: 'recap.periods.currentYear',
    AllTime: 'recap.periods.allTime',
    Custom: 'recap.periods.custom',
}

/** Message key of the name of a period, e.g. "Last month". */
export function periodLabelKey(period: RecapPeriod | null | undefined): string {
    return (period && labelKeys[period]) || labelKeys['Custom']
}

/** data-item of a period, e.g. last-three-months. */
export function periodItem(period: RecapPeriod): string {
    return period.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()
}
