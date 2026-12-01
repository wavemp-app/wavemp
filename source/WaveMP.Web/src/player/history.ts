// Counts how long the current track is listened to and reports the play to the history once it
// counts. Reports that fail (offline, server unavailable) are kept while the page is open and sent
// again with the time the play started, until the server accepts or rejects them. When a play starts
// to advance, the tracker announces the track once (Now Playing of the scrobbling services); that
// announcement is best effort and never sent again. A track the user moves on from after it started
// but before its play counted is a skip (see skip).

import { statusOf } from '@/api/problems'
import { historyThreshold, listenedBetween } from './scheduling'

export interface PendingPlay {
    readonly trackId: string
    readonly playedAt: Date
}

export type ReportPlay = (trackId: string, playedAt: Date) => Promise<unknown>

export type AnnouncePlay = (trackId: string) => Promise<unknown>

/** Highest number of failed reports kept; the oldest go first. */
export const maxPendingPlays = 200

export class PlayHistoryTracker {
    private trackId: string | null = null
    private startedAt: Date | null = null
    private listened = 0
    private lastPosition = 0
    private reported = false
    private announced = false
    private readonly pending: PendingPlay[] = []
    private flushing: Promise<void> | null = null

    constructor(
        private readonly report: ReportPlay,
        private readonly now: () => Date = () => new Date(),
        private readonly announce?: AnnouncePlay,
    ) {}

    /** A new play of a track starts at the position (usually 0). */
    start(trackId: string, position = 0): void {
        this.trackId = trackId
        this.startedAt = this.now()
        this.listened = 0
        this.lastPosition = position
        this.reported = false
        this.announced = false
    }

    /** No track plays any more. */
    stop(): void {
        this.trackId = null
        this.startedAt = null
    }

    /**
     * The user moves on to another song: returns the current track if it started to play but its
     * play did not count yet (a skip), once; null otherwise.
     */
    skip(): string | null {
        if (!this.trackId || this.reported || !this.announced) {
            return null
        }

        this.reported = true
        return this.trackId
    }

    /** The position after a jump; the jump does not count. */
    seek(position: number): void {
        this.lastPosition = position
    }

    /** Progress of the playback; reports the play once enough was listened to. */
    progress(position: number, duration: number): void {
        this.listened += listenedBetween(this.lastPosition, position)
        this.lastPosition = position
        if (this.trackId && !this.announced && this.listened > 0) {
            this.announced = true
            this.announceSafely(this.trackId)
        }

        if (
            this.trackId &&
            this.startedAt &&
            !this.reported &&
            this.listened >= historyThreshold(duration)
        ) {
            this.reported = true
            this.enqueue({ trackId: this.trackId, playedAt: this.startedAt })
        }
    }

    /** Number of reports that are still to be sent. */
    get pendingCount(): number {
        return this.pending.length
    }

    /** Sends the kept reports again, e.g. when the browser is back online. */
    flush(): Promise<void> {
        this.flushing ??= this.send().finally(() => {
            this.flushing = null
        })
        return this.flushing
    }

    private announceSafely(trackId: string): void {
        if (!this.announce) {
            return
        }

        try {
            this.announce(trackId).catch(() => undefined)
        } catch {
            // Now Playing is only a hint for the scrobbling services; a failure changes nothing.
        }
    }

    private enqueue(play: PendingPlay): void {
        this.pending.push(play)
        if (this.pending.length > maxPendingPlays) {
            this.pending.splice(0, this.pending.length - maxPendingPlays)
        }

        void this.flush()
    }

    private async send(): Promise<void> {
        while (this.pending.length > 0) {
            const play = this.pending[0]!
            try {
                await this.report(play.trackId, play.playedAt)
            } catch (error) {
                const status = statusOf(error)
                // Network errors, server errors and an ended session are tried again later; the
                // server rejected the others for good (e.g. the track is gone, the play too old).
                if (status === undefined || status >= 500 || status === 401) {
                    return
                }
            }

            this.pending.shift()
        }
    }
}
