import { useI18n } from 'vue-i18n'
import { useFormat } from './useFormat'

/**
 * The message of a request an online service limits, with the wait the server names. The server
 * sends the remaining wait of the service in Retry-After (see retryAfterSecondsOf in
 * src/api/problems.ts). If it does and the message has a variant with the wait (its key plus
 * "Wait", with the placeholder {wait}), that variant names it, e.g. "Try again in 3 minutes";
 * otherwise the message without the wait is shown.
 */
export function useRetryMessage(): (key: string, seconds: number | undefined) => string {
    const { t, te } = useI18n()
    const format = useFormat()

    return (key, seconds) => {
        const waitKey = `${key}Wait`
        return seconds !== undefined && te(waitKey)
            ? t(waitKey, { wait: format.wait(seconds) })
            : t(key)
    }
}
