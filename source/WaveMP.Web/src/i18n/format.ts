// Locale-aware formatting of numbers, durations and dates. Everything goes through Intl, so the
// formats follow the language of the user and no format strings are needed in the messages.

/**
 * The formats of digits by language and least number of digits. Lists format the number and the
 * length of every row, and creating a format takes far longer than using one.
 */
const digitFormats = new Map<string, Intl.NumberFormat>()

function digits(value: number, locale: string, minimumIntegerDigits = 1): string {
    const key = `${locale}|${minimumIntegerDigits}`
    let format = digitFormats.get(key)
    if (!format) {
        format = new Intl.NumberFormat(locale, { useGrouping: false, minimumIntegerDigits })
        digitFormats.set(key, format)
    }

    return format.format(value)
}

/**
 * Formats a duration in seconds as m:ss, or h:mm:ss from one hour on.
 * Negative or invalid values are shown as 0:00.
 */
export function formatDuration(seconds: number, locale: string): string {
    const total = Number.isFinite(seconds) && seconds > 0 ? Math.floor(seconds) : 0
    const hours = Math.floor(total / 3600)
    const minutes = Math.floor((total % 3600) / 60)
    const rest = total % 60

    if (hours > 0) {
        return `${digits(hours, locale)}:${digits(minutes, locale, 2)}:${digits(rest, locale, 2)}`
    }

    return `${digits(minutes, locale)}:${digits(rest, locale, 2)}`
}

/**
 * Formats a wait in seconds as the long unit of the language, rounded up to the largest unit that
 * fits: seconds below one minute, minutes below one hour, otherwise hours (45 seconds, 3 minutes,
 * 2 hours). Waits of zero or less are shown as one second.
 */
export function formatWait(seconds: number, locale: string): string {
    const total = Number.isFinite(seconds) ? Math.max(1, Math.ceil(seconds)) : 1
    const minutes = Math.ceil(total / 60)
    const [value, unit] =
        total < 60
            ? [total, 'second']
            : minutes < 60
              ? [minutes, 'minute']
              : [Math.ceil(total / 3600), 'hour']
    return new Intl.NumberFormat(locale, { style: 'unit', unit, unitDisplay: 'long' }).format(value)
}

/** Formats a year without digit grouping (2007, not 2,007). */
export function formatYear(year: number, locale: string): string {
    return digits(year, locale)
}

/** Formats a number with the grouping and decimal separators of the language. */
export function formatNumber(
    value: number,
    locale: string,
    options?: Intl.NumberFormatOptions,
): string {
    return new Intl.NumberFormat(locale, options).format(value)
}

/** Formats a ratio between 0 and 1 as a percentage (0.8 is 80 %). */
export function formatPercent(ratio: number, locale: string): string {
    return new Intl.NumberFormat(locale, { style: 'percent', maximumFractionDigits: 0 }).format(
        ratio,
    )
}

/**
 * Formats a date, by default in the medium style of the language. Dates of the API come as ISO
 * strings (date-time).
 */
export function formatDate(
    date: Date | number | string,
    locale: string,
    options: Intl.DateTimeFormatOptions = { dateStyle: 'medium' },
): string {
    return new Intl.DateTimeFormat(locale, options).format(
        typeof date === 'string' ? new Date(date) : date,
    )
}

const sizeUnits = ['byte', 'kilobyte', 'megabyte', 'gigabyte', 'terabyte'] as const

/**
 * Formats a file size in bytes with the largest fitting unit (1 kB = 1000 bytes), e.g. 4.2 MB.
 * Negative or invalid values are shown as 0 bytes.
 */
export function formatFileSize(bytes: number, locale: string): string {
    let value = Number.isFinite(bytes) && bytes > 0 ? bytes : 0
    let index = 0
    while (value >= 1000 && index < sizeUnits.length - 1) {
        value /= 1000
        index++
    }

    return new Intl.NumberFormat(locale, {
        style: 'unit',
        unit: sizeUnits[index],
        unitDisplay: 'short',
        maximumFractionDigits: index === 0 ? 0 : 1,
    }).format(value)
}

/**
 * Formats a level in dB with one decimal and a sign except for zero (+1.5, 0.0, -3.0), without the
 * unit; the messages add it.
 */
export function formatDecibels(value: number, locale: string): string {
    const db = Number.isFinite(value) ? value : 0
    return new Intl.NumberFormat(locale, {
        signDisplay: 'exceptZero',
        minimumFractionDigits: 1,
        maximumFractionDigits: 1,
    }).format(db === 0 ? 0 : db)
}

export interface FormattedFrequency {
    /** The number in Hz below 1000 Hz, otherwise in kHz. */
    readonly value: string
    readonly unit: 'hertz' | 'kilohertz'
}

/** Formats a frequency in Hz as Hz below 1000 Hz, otherwise as kHz (31 Hz, 1 kHz, 16 kHz). */
export function formatFrequency(hertz: number, locale: string): FormattedFrequency {
    const value = Number.isFinite(hertz) && hertz > 0 ? hertz : 0
    if (value < 1000) {
        return { value: formatNumber(value, locale, { maximumFractionDigits: 0 }), unit: 'hertz' }
    }

    return {
        value: formatNumber(value / 1000, locale, { maximumFractionDigits: 1 }),
        unit: 'kilohertz',
    }
}
