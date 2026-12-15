import { describe, expect, it } from 'vitest'
import { playTracks, type Queue } from '@/player/queue'
import {
    liveAfterPublication,
    liveStatus,
    maxLiveMilliseconds,
    maxLiveWaiting,
    toLiveQueue,
    toPublication,
    type PlayerLiveSnapshot,
} from '../publication'
import { track } from './fakes'
import { fixture } from '@/api/__tests__/fixtures'
import type { Track } from '@/api/generated/schema'

function snapshot(queue: Queue, extra: Partial<PlayerLiveSnapshot> = {}): PlayerLiveSnapshot {
    return {
        queue,
        repeat: 'off',
        position: 12.3456,
        duration: 200,
        playback: 'playing',
        loading: false,
        volume: 0.5,
        muted: false,
        crossfade: false,
        autoplay: true,
        source: null,
        radio: null,
        ...extra,
    }
}

const abc = [track('a'), track('b'), track('c')]

describe('liveStatus', () => {
    it('maps the player to the live status', () => {
        expect(liveStatus('playing', false)).toBe('Playing')
        expect(liveStatus('playing', true)).toBe('Loading')
        expect(liveStatus('paused', true)).toBe('Paused')
        expect(liveStatus('idle', false)).toBe('Idle')
    })
})

describe('toLiveQueue', () => {
    it('publishes the songs, autoplay, shuffle, the order before shuffling and the source', () => {
        const queue = playTracks(abc, 1, true, () => 0)
        const marked = {
            ...queue,
            items: queue.items.map((item, at) => (at === 2 ? { ...item, autoplay: true } : item)),
        }
        const [live, start] = toLiveQueue(marked, { kind: 'playlist', id: 'pl' })

        expect(start).toBe(0)
        expect(live.items.map((item) => item.trackId)).toEqual(
            marked.items.map((item) => item.track.id),
        )
        expect(live.items.map((item) => item.autoplay)).toEqual([false, false, true])
        expect(live.shuffle).toBe(true)
        expect([...live.originalOrder!].sort()).toEqual([0, 1, 2])
        expect(live.source).toEqual({ kind: 'Playlist', id: 'pl' })
    })

    it('publishes a window of 2000 entries around the current one of a longer queue', () => {
        const many = Array.from({ length: 2500 }, (_, at) => track(`t${at}`))
        const [middle, middleStart] = toLiveQueue(playTracks(many, 1000, false), null)
        const [end, endStart] = toLiveQueue(playTracks(many, 2400, false), null)

        expect(middle.items).toHaveLength(2000)
        expect(middleStart).toBe(500)
        expect(middle.items[0]?.trackId).toBe('t500')
        expect(endStart).toBe(500)
        const [early, earlyStart] = toLiveQueue(playTracks(many, 10, false), null)
        expect(earlyStart).toBe(0)
        expect(early.items[10]?.trackId).toBe('t10')
        expect(end.items.at(-1)?.trackId).toBe('t2499')
    })
})

describe('toPublication', () => {
    it('names the queue only when it changed since the last publication', () => {
        const queue = playTracks(abc, 1, false)
        const first = toPublication(snapshot(queue), null)
        const again = toPublication(snapshot(queue), first.queueSignature)
        const claimed = toPublication(snapshot(queue), first.queueSignature, true)

        expect(first.input.queue?.items).toHaveLength(3)
        expect(again.input.queue).toBeNull()
        expect(claimed.input.queue).not.toBeNull()
        expect(again.queueSignature).toBe(first.queueSignature)
    })

    it('rounds and limits the numbers the hub checks', () => {
        const queue = playTracks(abc, 1, false)
        const { input } = toPublication(
            snapshot(queue, { position: 1e9, duration: Number.NaN, volume: 1.4, repeat: 'one' }),
            null,
        )

        expect(input).toMatchObject({
            status: 'Playing',
            currentIndex: 1,
            positionMilliseconds: maxLiveMilliseconds,
            durationMilliseconds: 0,
            volume: 1,
            repeat: 'One',
            autoplay: true,
        })
        expect(
            toPublication(snapshot(queue, { position: 12.3456 }), null).input.positionMilliseconds,
        ).toBe(12_346)
    })

    it('publishes an empty player as idle', () => {
        const { input } = toPublication(
            snapshot({ items: [], index: -1, shuffle: false, original: null }),
            null,
        )

        expect(input).toMatchObject({ status: 'Idle', currentIndex: -1, positionMilliseconds: 0 })
        expect(input.queue?.items).toEqual([])
    })
})

describe('waiting songs of a radio or autoplay', () => {
    const waiting = [track('x'), track('y'), fixture<Track>({ title: 'no id' })].map(
        (value, at) => ({
            key: `a${at}`,
            track: value,
        }),
    )
    const radio = { station: { kind: 'Personal' as const } }

    it('publishes the waiting songs of a radio or of autoplay with the queue', () => {
        const queue = playTracks(abc, 0, false)
        const withRadio = toPublication(snapshot(queue, { radio, waiting }), null)
        const autoplay = toPublication(snapshot(queue, { waiting }), null)
        const none = toPublication(snapshot(queue), null)

        expect(withRadio.input.queue?.waitingTrackIds).toEqual(['x', 'y'])
        expect(autoplay.input.queue?.waitingTrackIds).toEqual(['x', 'y'])
        expect(none.input.queue?.waitingTrackIds).toEqual([])
    })

    it('publishes the queue again when only the waiting songs changed', () => {
        const queue = playTracks(abc, 0, false)
        const first = toPublication(snapshot(queue, { radio, waiting }), null)
        const same = toPublication(snapshot(queue, { radio, waiting }), first.queueSignature)
        const fewer = toPublication(
            snapshot(queue, { radio, waiting: waiting.slice(1) }),
            first.queueSignature,
        )

        expect(same.input.queue).toBeNull()
        expect(fewer.input.queue?.waitingTrackIds).toEqual(['y'])
    })

    it('publishes at most 100 waiting songs', () => {
        const many = Array.from({ length: 120 }, (_, at) => ({
            key: `a${at}`,
            track: track(`t${at}`),
        }))
        const [queue] = toLiveQueue(playTracks(abc, 0, false), null, many)

        expect(queue.waitingTrackIds).toHaveLength(maxLiveWaiting)
        expect(queue.waitingTrackIds?.[0]).toBe('t0')
    })

    it('says while a radio picks its first songs, never without a radio', () => {
        const starting = toPublication(
            snapshot(playTracks([], 0, false), { radio, radioStarting: true }),
            null,
        )
        const without = toPublication(
            snapshot(playTracks([], 0, false), { radioStarting: true }),
            null,
        )

        expect(starting.input.radioStarting).toBe(true)
        expect(without.input.radioStarting).toBe(false)
        expect(
            liveAfterPublication(starting.input, starting.input.queue!, 'me', 7, 5, radio),
        ).toMatchObject({ radioStarting: true, radio: { station: { kind: 'Personal' } } })
    })

    it('says why the last radio could not start, never while a radio plays', () => {
        const empty = toPublication(
            snapshot(playTracks([], 0, false), { radioFailure: 'empty' }),
            null,
        )
        const error = toPublication(
            snapshot(playTracks([], 0, false), { radioFailure: 'error' }),
            null,
        )
        const playing = toPublication(
            snapshot(playTracks([], 0, false), { radio, radioFailure: 'error' }),
            null,
        )
        const none = toPublication(snapshot(playTracks([], 0, false)), null)

        expect(empty.input.radioStartFailure).toBe('Empty')
        expect(error.input.radioStartFailure).toBe('Error')
        expect(playing.input.radioStartFailure).toBeNull()
        expect(none.input.radioStartFailure).toBeNull()
        expect(liveAfterPublication(empty.input, empty.input.queue!, 'me', 7, 5)).toMatchObject({
            radio: null,
            radioStartFailure: 'Empty',
        })
        expect(
            liveAfterPublication(error.input, error.input.queue!, 'me', 7, 5, radio),
        ).toMatchObject({ radioStartFailure: null })
    })
})

describe('liveAfterPublication', () => {
    it('makes this device the active one with the published state', () => {
        const queue = playTracks(abc, 2, false)
        const { input } = toPublication(snapshot(queue), null)
        const live = liveAfterPublication(input, input.queue!, 'me', 7, 5)

        expect(live).toMatchObject({
            version: 7,
            queueVersion: 5,
            activeDeviceId: 'me',
            status: 'Playing',
            currentIndex: 2,
            currentTrackId: 'c',
            queueLength: 3,
            handover: null,
            radio: null,
        })
    })

    it('publishes the station of the radio and keeps its name for this device', () => {
        const radio = { station: { kind: 'Mood' as const, seedId: 'm1' }, name: 'Calm' }
        const { input } = toPublication(snapshot(playTracks(abc, 0, false), { radio }), null)
        expect(input.radio).toEqual({ kind: 'Mood', seedId: 'm1' })

        const live = liveAfterPublication(input, input.queue!, 'me', 7, 5, radio)
        expect(live.radio).toEqual({ station: { kind: 'Mood', seedId: 'm1' }, name: 'Calm' })

        const personal = toPublication(
            snapshot(playTracks(abc, 0, false), { radio: { station: { kind: 'Personal' } } }),
            null,
        )
        expect(personal.input.radio).toEqual({ kind: 'Personal' })
        expect(toPublication(snapshot(playTracks(abc, 0, false)), null).input.radio).toBeNull()
    })
})
