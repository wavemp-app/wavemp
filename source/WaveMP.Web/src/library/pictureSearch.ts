// The picture search of albums and songs and the cover a song shows, as the web app presents
// them: the details of a release found online, the messages of the search and the text of the
// cover a song shows. Albums and artists have one picture each; a song shows the picture of its
// album, otherwise its own cover. The server decides all of it; pure functions only.

import type {
    PictureCandidate,
    TrackCoverState,
    TrackOwnCoverKind,
    TrackShownCover,
} from '@/api/generated/schema'

/** State of the picture search: before it, while it runs, its result or why it failed. */
export type PictureSearchState =
    | 'idle'
    | 'loading'
    | 'ready'
    | 'empty'
    | 'disabled'
    | 'unavailable'
    | 'rate-limited'
    | 'not-found'
    | 'error'

/**
 * The details of a release found online as text parts in this order: year, country and format;
 * missing values are left out. The year of a date (YYYY, YYYY-MM or YYYY-MM-DD) is formatted for
 * the language of the user.
 */
export function pictureCandidateDetail(
    candidate: Pick<PictureCandidate, 'date' | 'country' | 'format'>,
    formatYear: (year: number) => string,
): string[] {
    const year = Number.parseInt(candidate.date?.slice(0, 4) ?? '', 10)
    return [
        ...(Number.isFinite(year) ? [formatYear(year)] : []),
        ...(candidate.country ? [candidate.country] : []),
        ...(candidate.format ? [candidate.format] : []),
    ]
}

const searchMessageKeys: Partial<Record<PictureSearchState, string>> = {
    empty: 'pictureSearch.empty',
    disabled: 'pictureSearch.disabled',
    unavailable: 'pictureSearch.unavailable',
    'rate-limited': 'pictureSearch.rateLimited',
    'not-found': 'pictureSearch.notFound',
    error: 'pictureSearch.failed',
}

/** Message key of a state of the picture search; none while it is idle, loading or has results. */
export function pictureSearchMessageKey(state: PictureSearchState): string | null {
    return searchMessageKeys[state] ?? null
}

const shownKeys: Record<TrackShownCover, string> = {
    Album: 'coverSource.shown.album',
    Own: 'coverSource.shown.own',
    None: 'coverSource.shown.none',
}

const ownKeys: Record<TrackOwnCoverKind, string> = {
    File: 'coverSource.own.file',
    DataFolder: 'coverSource.own.dataFolder',
    Embedded: 'coverSource.own.embedded',
    None: 'coverSource.own.none',
}

/** Message keys of what a song shows and where its own cover comes from; unknown values: none. */
export function trackCoverStateKeys(state: TrackCoverState | null | undefined): {
    shown: string
    own: string
} {
    return {
        shown: shownKeys[state?.shown ?? 'None'] ?? shownKeys.None,
        own: ownKeys[state?.own ?? 'None'] ?? ownKeys.None,
    }
}

/** Stable token of a value for data attributes, e.g. data-folder for DataFolder. */
export function coverToken(value: TrackShownCover | TrackOwnCoverKind): string {
    return value.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()
}

/** Whether the song has an embedded cover the admin can keep as its picture file. */
export function canKeepEmbedded(state: TrackCoverState | null | undefined): boolean {
    return state?.own === 'Embedded'
}
