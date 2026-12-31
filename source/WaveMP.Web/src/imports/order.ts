// Order of the states of an import: the time of its last change (updatedAt) tells which of two
// states is newer. Pure functions only.

import type { Import } from '@/api/generated/schema'

/** An ISO 8601 time with an offset: the part up to the seconds, the fraction and the offset. */
const timePattern = /^(.+?)(?:\.(\d+))?(Z|[+-]\d{2}:\d{2})$/i

/**
 * The milliseconds of an ISO 8601 time and the digits of its fraction below them, or null. The
 * server writes up to seven digits of a second, more than a millisecond: two changes within the
 * same millisecond still differ.
 */
function timeOf(value: string): readonly [number, string] | null {
    const match = timePattern.exec(value)
    if (!match) {
        return null
    }

    const seconds = Date.parse(`${match[1]}${match[3]}`)
    if (Number.isNaN(seconds)) {
        return null
    }

    const fraction = (match[2] ?? '').slice(0, 9).padEnd(9, '0')
    return [seconds + Number(fraction.slice(0, 3)), fraction.slice(3)]
}

/** Negative when time a is before time b, positive when after, 0 when equal or not readable. */
export function compareTimes(a: string, b: string): number {
    const first = timeOf(a)
    const second = timeOf(b)
    if (!first || !second) {
        return 0
    }

    if (first[0] !== second[0]) {
        return first[0] - second[0]
    }

    return first[1] < second[1] ? -1 : first[1] > second[1] ? 1 : 0
}

/** Whether the state of an import changed before the other state of it, so it is the older one. */
export function isOlderImport(item: Import, than: Import): boolean {
    return compareTimes(item.updatedAt, than.updatedAt) < 0
}
