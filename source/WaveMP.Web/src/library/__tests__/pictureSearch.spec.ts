import { describe, expect, it } from 'vitest'
import { createWaveMpI18n } from '@/i18n'
import {
    canKeepEmbedded,
    coverToken,
    pictureCandidateDetail,
    pictureSearchMessageKey,
    trackCoverStateKeys,
    type PictureSearchState,
} from '../pictureSearch'

const i18n = createWaveMpI18n('en')
const year = (value: number) => `y${value}`

describe('pictureCandidateDetail', () => {
    it('names the year, the country and the format of a release in this order', () => {
        expect(
            pictureCandidateDetail({ date: '2006-05-01', country: 'GB', format: 'CD' }, year),
        ).toEqual(['y2006', 'GB', 'CD'])
    })

    it('leaves out what the release does not name', () => {
        expect(pictureCandidateDetail({ date: null, country: 'XW', format: null }, year)).toEqual([
            'XW',
        ])
        expect(pictureCandidateDetail({ date: 'unknown' }, year)).toEqual([])
        expect(pictureCandidateDetail({}, year)).toEqual([])
    })
})

describe('pictureSearchMessageKey', () => {
    it('has a message for every result without releases and none otherwise', () => {
        const states: PictureSearchState[] = [
            'empty',
            'disabled',
            'unavailable',
            'rate-limited',
            'not-found',
            'error',
        ]
        for (const state of states) {
            const key = pictureSearchMessageKey(state)
            expect(key, state).not.toBeNull()
            expect(i18n.global.te(key!, 'en'), key!).toBe(true)
        }
        for (const state of ['idle', 'loading', 'ready'] as const) {
            expect(pictureSearchMessageKey(state)).toBeNull()
        }
    })
})

describe('trackCoverStateKeys', () => {
    it('names what a song shows and where its own cover comes from', () => {
        expect(
            trackCoverStateKeys({ shown: 'Album', own: 'Embedded', albumHasPicture: true }),
        ).toEqual({ shown: 'coverSource.shown.album', own: 'coverSource.own.embedded' })
        expect(
            trackCoverStateKeys({ shown: 'Own', own: 'DataFolder', albumHasPicture: false }),
        ).toEqual({ shown: 'coverSource.shown.own', own: 'coverSource.own.dataFolder' })
    })

    it('reads a missing state as no picture, with a message for every key', () => {
        expect(trackCoverStateKeys(null)).toEqual({
            shown: 'coverSource.shown.none',
            own: 'coverSource.own.none',
        })
        for (const shown of ['Album', 'Own', 'None'] as const) {
            for (const own of ['File', 'DataFolder', 'Embedded', 'None'] as const) {
                const keys = trackCoverStateKeys({ shown, own, albumHasPicture: false })
                expect(i18n.global.te(keys.shown, 'en')).toBe(true)
                expect(i18n.global.te(keys.own, 'en')).toBe(true)
            }
        }
    })
})

describe('coverToken and canKeepEmbedded', () => {
    it('gives stable tokens for the data attributes', () => {
        expect(coverToken('DataFolder')).toBe('data-folder')
        expect(coverToken('Album')).toBe('album')
        expect(coverToken('None')).toBe('none')
    })

    it('offers to keep only an embedded own cover', () => {
        expect(canKeepEmbedded({ shown: 'Album', own: 'Embedded', albumHasPicture: true })).toBe(
            true,
        )
        expect(canKeepEmbedded({ shown: 'Own', own: 'File', albumHasPicture: false })).toBe(false)
        expect(canKeepEmbedded(null)).toBe(false)
    })
})
