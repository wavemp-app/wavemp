// HLS playback for audio and video elements. The server delivers transcoded media as HLS (master
// playlist, media playlist, MPEG-TS segments); hls.js (Apache-2.0) plays it through Media Source
// Extensions, browsers without them but with native HLS (Safari on older iPhones) play the playlist
// directly. hls.js is loaded on first use, so it is not part of the start of the app.

import { pauseMediaElement } from './mediaSession'

/** Content type of HLS playlists. */
export const hlsContentType = 'application/vnd.apple.mpegurl'

/** An HLS stream attached to a media element. */
export interface HlsAttachment {
    /** Detaches the stream and frees its buffers. */
    destroy(): void
}

/** What is needed to attach a stream; tests replace it. */
export interface HlsSupport {
    /**
     * Attaches the stream; fails with an error if the browser cannot play HLS at all. Once signal is
     * aborted, the stream no longer belongs to the element: the attachment then fails with an
     * AbortError and leaves the element alone (no src, no attachMedia, no load).
     */
    attach(
        media: HTMLMediaElement,
        url: string,
        onFatalError: (error: unknown) => void,
        signal?: AbortSignal,
    ): Promise<HlsAttachment>
}

/** Fails with an AbortError once the attachment of a stream was given up. */
function throwIfAborted(signal: AbortSignal | undefined): void {
    if (signal?.aborted) {
        throw new DOMException('The attachment of the stream was aborted.', 'AbortError')
    }
}

/**
 * Retries of a segment request. The server answers 503 with Retry-After while all transcode slots
 * are in use or the segment is not ready yet; hls.js then simply asks again.
 */
const segmentLoadPolicy = {
    default: {
        maxTimeToFirstByteMs: 60_000,
        maxLoadTimeMs: 120_000,
        timeoutRetry: { maxNumRetry: 4, retryDelayMs: 1000, maxRetryDelayMs: 8000 },
        errorRetry: { maxNumRetry: 8, retryDelayMs: 1000, maxRetryDelayMs: 8000 },
    },
}

export const browserHlsSupport: HlsSupport = {
    async attach(media, url, onFatalError, signal) {
        const { default: Hls } = await import('hls.js')
        // The import takes a while on first use. A source set on the element meanwhile owns it, and
        // the stale stream must not take it over: its src would abort the play of the newer source.
        throwIfAborted(signal)
        if (Hls.isSupported()) {
            const hls = new Hls({
                fragLoadPolicy: segmentLoadPolicy,
                // The playlists are VOD: everything is known, nothing has to be refreshed.
                startFragPrefetch: true,
                // The streams have no interstitials. Their schedule would start the element again
                // from the last play it saw once a playlist loads; on a busy page the pause of the
                // player then had not reached it yet, and the song played on although it was paused.
                enableInterstitialPlayback: false,
            })
            hls.on(Hls.Events.ERROR, (_event, data) => {
                if (data.fatal) {
                    onFatalError(data.error ?? new Error(`HLS playback failed: ${data.details}`))
                }
            })
            hls.loadSource(url)
            hls.attachMedia(media)
            return { destroy: () => hls.destroy() }
        }

        if (media.canPlayType(hlsContentType) !== '') {
            media.src = url
            return {
                destroy: () => {
                    media.removeAttribute('src')
                },
            }
        }

        throw new Error('This browser cannot play HLS.')
    },
}

/**
 * The source of one media element: a file set as its src, or an HLS stream attached through the
 * HLS support. A new source detaches the previous stream and aborts its attachment if it still runs,
 * so a stale stream never touches the element; an attachment that completes after a newer source
 * was set anyway is destroyed at once, and its errors are no longer reported.
 *
 * A stream attaches asynchronously (hls.js loads on first use and sets the src of the element only
 * then): until it is attached, the element has no source, so neither a play nor the events of the
 * previous source act on it. Whoever plays the element waits for ready first, because the element
 * drops a play from before the attachment when the stream sets its src.
 */
export class MediaSourceSlot {
    private attachment: HlsAttachment | null = null
    /** Aborts the attachment of the current stream while it runs. */
    private abort: AbortController | null = null
    private loads = 0
    /** The attachment of the current stream while it runs: true once attached, false on failure. */
    private attaching: Promise<boolean> | null = null
    /** Whether the stream of the current source failed to attach. */
    private failed = false

    constructor(
        private readonly media: HTMLMediaElement,
        private readonly support: HlsSupport = browserHlsSupport,
    ) {}

    /** Whether the current source is a stream that is still being attached. */
    get pending(): boolean {
        return this.attaching !== null
    }

    /**
     * Resolves once the current source is on the element: true, or false when its stream failed to
     * attach (the error went to onError). A source set meanwhile replaces the one waited for.
     */
    async ready(): Promise<boolean> {
        for (;;) {
            const load = this.loads
            const attaching = this.attaching
            if (attaching === null) {
                return !this.failed
            }

            const attached = await attaching
            if (this.loads === load) {
                return attached
            }
        }
    }

    /** Sets a file or an HLS stream; onError gets the failures of the stream while it is set. */
    set(url: string, hls: boolean, onError: (error: unknown) => void): void {
        this.detach()
        const load = this.loads
        if (!hls) {
            this.media.src = url
            this.media.load()
            return
        }

        // The previous file must not play on (or end) while the stream attaches.
        if (this.media.getAttribute('src') !== null) {
            this.media.removeAttribute('src')
            this.media.load()
        }

        const failed = (error: unknown): void => {
            if (this.loads === load) {
                this.failed = true
                onError(error)
            }
        }
        const abort = new AbortController()
        this.abort = abort
        const attaching = this.support.attach(this.media, url, failed, abort.signal).then(
            (attachment) => {
                if (this.loads !== load) {
                    attachment.destroy()
                    return false
                }

                this.attachment = attachment
                this.attaching = null
                this.abort = null
                return true
            },
            (error: unknown) => {
                if (this.loads === load) {
                    this.attaching = null
                    this.abort = null
                }

                failed(error)
                return false
            },
        )
        this.attaching = attaching
    }

    /** Detaches the stream and removes the source, so the element stops loading. */
    clear(): void {
        this.detach()
        if (this.media.getAttribute('src') !== null) {
            pauseMediaElement(this.media)
            this.media.removeAttribute('src')
            this.media.load()
        }
    }

    private detach(): void {
        this.loads++
        this.attaching = null
        this.failed = false
        const abort = this.abort
        this.abort = null
        abort?.abort()
        const attachment = this.attachment
        this.attachment = null
        attachment?.destroy()
    }
}
