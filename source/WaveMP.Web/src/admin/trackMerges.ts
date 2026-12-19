// Presentation of merges and splits of songs: the files the admin can choose to keep, the data
// that moves to the song that stays, and the tokens of the states. Everything else (which song
// stays, which files move or go into the trash, the proposed files and names) comes from the
// server.

import type {
    TrackMerge,
    TrackMergeFile,
    TrackMergeFileAction,
    TrackMergeKind,
    TrackDistinctionOrigin,
} from '@/api/generated/schema'

/** Kinds of files a merge keeps one of. */
export type MergeChoiceKind = 'Audio' | 'Video'

/** One audio file or video of the songs that the merge could keep. */
export interface MergeFileChoice {
    readonly file: TrackMergeFile
    /** The merge keeps this file. */
    readonly checked: boolean
    /** WaveMP proposes this file as the best one. */
    readonly proposed: boolean
}

/**
 * The audio files or videos of the songs the admin can choose from, in the order of the server;
 * empty if there is at most one, since then there is nothing to choose.
 */
export function mergeFileChoices(merge: TrackMerge, kind: MergeChoiceKind): MergeFileChoice[] {
    const files = merge.files.filter((file) => file.kind === kind)
    if (files.length < 2) {
        return []
    }

    const checkedId = kind === 'Audio' ? merge.audioFileId : merge.videoFileId
    const proposedId = kind === 'Audio' ? merge.proposedAudioFileId : merge.proposedVideoFileId
    return files.map((file) => ({
        file,
        checked: file.id === checkedId,
        proposed: file.id === proposedId,
    }))
}

/** One kind of data of the profiles that moves to the song that stays. */
export interface MovedData {
    /** data-item of the entry. */
    readonly item: string
    /** Message key with the count. */
    readonly key: string
    readonly count: number
}

/** The data of the profiles that moves to the song that stays, the kinds without any left out. */
export function movedData(merge: TrackMerge): MovedData[] {
    return [
        { item: 'plays', key: 'trackMerge.data.plays', count: merge.movedPlayCount },
        { item: 'ratings', key: 'trackMerge.data.ratings', count: merge.movedRatingCount },
        {
            item: 'playlist-entries',
            key: 'trackMerge.data.playlistEntries',
            count: merge.movedPlaylistEntryCount,
        },
        { item: 'favorites', key: 'trackMerge.data.favorites', count: merge.movedFavoriteCount },
    ].filter((entry) => entry.count > 0)
}

const actionTokens: Readonly<Record<TrackMergeFileAction, string>> = {
    Keep: 'keep',
    Move: 'move',
    Trash: 'trash',
}

/** data-state token of what a merge does with a file. */
export function mergeActionToken(action: TrackMergeFileAction): string {
    return actionTokens[action] ?? 'keep'
}

/** Message key of what a merge does with a file. */
export function mergeActionKey(action: TrackMergeFileAction): string {
    return `trackMerge.actions.${mergeActionToken(action)}`
}

/** data-state token of the kind of a merge: an audio file and a video, or duplicates. */
export function mergeKindToken(kind: TrackMergeKind): string {
    return kind === 'AudioAndVideo' ? 'audio-and-video' : 'same-kind'
}

/** Message key of the kind of a merge. */
export function mergeKindKey(kind: TrackMergeKind): string {
    return kind === 'AudioAndVideo' ? 'trackMerge.kinds.audioAndVideo' : 'trackMerge.kinds.sameKind'
}

/** data-state token of why two songs are marked as "not the same song". */
export function distinctionToken(origin: TrackDistinctionOrigin): string {
    return origin === 'Split' ? 'split' : 'dismissed'
}

/** Message key of why two songs are marked as "not the same song". */
export function distinctionKey(origin: TrackDistinctionOrigin): string {
    return origin === 'Split' ? 'trackMerge.origins.split' : 'trackMerge.origins.dismissed'
}
