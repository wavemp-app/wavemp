import { describe, expect, it } from 'vitest'
import type { TrackMerge, TrackMergeFile } from '@/api/generated/schema'
import { fixture } from '@/api/__tests__/fixtures'
import {
    distinctionKey,
    distinctionToken,
    mergeActionKey,
    mergeActionToken,
    mergeFileChoices,
    mergeKindKey,
    mergeKindToken,
    movedData,
} from '../trackMerges'

function file(id: string, kind: TrackMergeFile['kind']): TrackMergeFile {
    return fixture({ id, kind, relativePath: `Band/${id}`, action: 'Keep' })
}

const merge = fixture<TrackMerge>({
    trackId: 'video',
    kind: 'AudioAndVideo',
    files: [file('a.mp3', 'Audio'), file('b.flac', 'Audio'), file('c.mkv', 'Video')],
    audioFileId: 'a.mp3',
    videoFileId: 'c.mkv',
    proposedAudioFileId: 'b.flac',
    proposedVideoFileId: 'c.mkv',
    movedPlayCount: 3,
    movedRatingCount: 0,
    movedPlaylistEntryCount: 2,
    movedFavoriteCount: 0,
})

describe('presentation of merges', () => {
    it('offers a choice only where the songs have several files of a kind', () => {
        expect(mergeFileChoices(merge, 'Audio')).toEqual([
            { file: merge.files[0], checked: true, proposed: false },
            { file: merge.files[1], checked: false, proposed: true },
        ])
        expect(mergeFileChoices(merge, 'Video')).toEqual([])
    })

    it('lists the data that moves, the kinds without any left out', () => {
        expect(movedData(merge)).toEqual([
            { item: 'plays', key: 'trackMerge.data.plays', count: 3 },
            { item: 'playlist-entries', key: 'trackMerge.data.playlistEntries', count: 2 },
        ])
    })

    it('names the states of files, merges and marked songs', () => {
        expect(
            ['Keep', 'Move', 'Trash'].map((action) => mergeActionToken(action as never)),
        ).toEqual(['keep', 'move', 'trash'])
        expect(mergeActionKey('Trash')).toBe('trackMerge.actions.trash')
        expect(mergeKindToken('AudioAndVideo')).toBe('audio-and-video')
        expect(mergeKindToken('SameKind')).toBe('same-kind')
        expect(mergeKindKey('SameKind')).toBe('trackMerge.kinds.sameKind')
        expect(distinctionToken('Split')).toBe('split')
        expect(distinctionKey('Dismissed')).toBe('trackMerge.origins.dismissed')
    })
})
