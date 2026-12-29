// Logic of the proposed genres of the review inbox: the names of their sources, which selected
// songs have a proposal and what applying or dismissing changed in this tab. Pure functions only.

import {
    type GenreProposalApplication,
    type GenreProposalSource,
    type TrackReview,
} from '@/api/generated/schema'

/** What the admin did with the proposal of a song in this tab. */
export type GenreProposalState = 'applied' | 'dismissed'

const sourceKeys: Readonly<Record<GenreProposalSource, string>> = {
    MusicBrainzRecording: 'reviewInbox.genres.sources.musicBrainzRecording',
    MusicBrainzReleaseGroup: 'reviewInbox.genres.sources.musicBrainzReleaseGroup',
    MusicBrainzArtist: 'reviewInbox.genres.sources.musicBrainzArtist',
    LastFmTrack: 'reviewInbox.genres.sources.lastFmTrack',
    LastFmArtist: 'reviewInbox.genres.sources.lastFmArtist',
    Discogs: 'reviewInbox.genres.sources.discogs',
}

/** Message key of the source of a proposal; a source added later is shown as a generic one. */
export function genreSourceKey(source: string | null | undefined): string {
    return sourceKeys[source as GenreProposalSource] ?? 'reviewInbox.genres.sources.other'
}

/** data-state token of a source, e.g. "musicbrainz-recording"; "other" for unknown sources. */
export function genreSourceToken(source: string | null | undefined): string {
    return source && source in sourceKeys
        ? source.replace(/([a-z])([A-Z])/g, '$1-$2').toLowerCase()
        : 'other'
}

/** Whether a song still shows its proposal: it has one and the admin did nothing with it here. */
export function hasOpenProposal(
    item: TrackReview,
    settled: ReadonlyMap<string, GenreProposalState>,
): boolean {
    return !!item.genreProposal && !settled.has(item.trackId ?? '')
}

/** The selected songs, in the order of the selection, that still show a proposal. */
export function proposalIds(
    items: readonly TrackReview[],
    order: readonly string[],
    settled: ReadonlyMap<string, GenreProposalState>,
): string[] {
    const open = new Set(
        items.filter((item) => hasOpenProposal(item, settled)).map((item) => item.trackId ?? ''),
    )
    return order.filter((id) => open.has(id))
}

/** The proposals marked as applied by the answer of ApplyGenreProposals, added to the others. */
export function settleApplied(
    settled: ReadonlyMap<string, GenreProposalState>,
    result: GenreProposalApplication | undefined,
): Map<string, GenreProposalState> {
    const next = new Map(settled)
    for (const track of result?.tracks ?? []) {
        if (track.outcome === 'Applied' && track.trackId) {
            next.set(track.trackId, 'applied')
        }
    }
    return next
}
