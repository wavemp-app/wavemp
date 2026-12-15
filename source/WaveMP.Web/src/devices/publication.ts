// The active device publishes the state of its player to the hub (PublishPlayback). Pure functions
// for the message: the queue as a window of at most 2000 entries around the current one (the same
// window the saved playback state uses) with the songs its radio or autoplay keeps waiting below it,
// the status, position, volume, the switches and the radio with whether it still picks its first
// songs, or why the last one could not start.

import type { PlaybackState, RepeatMode } from '@/components/shell/transport'
import type { AutoplayEntry } from '@/player/autoplay'
import type { Queue } from '@/player/queue'
import { plainStation, playingRadioOf, type RadioChoice, type RadioFailure } from '@/player/radio'
import { apiSourceOf, repeatToApi, savedWindow, type PlayerSource } from '@/player/resume'
import {
    LivePlaybackStatusObject,
    RadioStartFailureObject,
    type LivePlayback,
    type LivePlaybackInput,
    type LivePlaybackStatus,
    type LiveQueueInput,
    type RadioStartFailure,
} from './protocol'

/** Longest position or duration the hub accepts: 24 hours. */
export const maxLiveMilliseconds = 86_400_000
/** Most waiting songs of a radio or of autoplay the hub accepts. */
export const maxLiveWaiting = 100

/** The state of the player of this device as it is published. */
export interface PlayerLiveSnapshot {
    readonly queue: Queue
    readonly repeat: RepeatMode
    /** Position and duration in seconds. */
    readonly position: number
    readonly duration: number
    readonly playback: PlaybackState
    readonly loading: boolean
    readonly volume: number
    readonly muted: boolean
    readonly crossfade: boolean
    readonly autoplay: boolean
    readonly source: PlayerSource | null
    /** The radio that plays; null while none plays. */
    readonly radio: RadioChoice | null
    /** Whether the radio still chooses its first songs; false if missing. */
    readonly radioStarting?: boolean
    /**
     * The songs the radio or autoplay keeps waiting below the queue, in their order; the player
     * names them only while one of them goes on after the queue.
     */
    readonly waiting?: readonly AutoplayEntry[]
    /** Why the last radio could not start; null or missing if it started or none was started. */
    readonly radioFailure?: RadioFailure | null
}

/** A publication: the message, the signature of its queue and where its window starts. */
export interface Publication {
    readonly input: LivePlaybackInput
    /** Compares queues, so an unchanged queue is not sent again. */
    readonly queueSignature: string
    /** Index in the queue of the player of the first published entry; commands name positions. */
    readonly windowStart: number
}

/** The code of the API for why a radio could not start. */
export const radioFailureToApi: Readonly<Record<RadioFailure, RadioStartFailure>> = {
    empty: RadioStartFailureObject.Empty,
    error: RadioStartFailureObject.Error,
}

/** The live status of the player. */
export function liveStatus(playback: PlaybackState, loading: boolean): LivePlaybackStatus {
    switch (playback) {
        case 'playing':
            return loading ? LivePlaybackStatusObject.Loading : LivePlaybackStatusObject.Playing
        case 'paused':
            return LivePlaybackStatusObject.Paused
        default:
            return LivePlaybackStatusObject.Idle
    }
}

function milliseconds(seconds: number): number {
    const value = Number.isFinite(seconds) ? Math.round(seconds * 1000) : 0
    return Math.min(maxLiveMilliseconds, Math.max(0, value))
}

function unit(value: number): number {
    return Number.isFinite(value) ? Math.min(1, Math.max(0, value)) : 0
}

/**
 * The queue of the player as it is published, with the songs waiting below it (the first 100),
 * and where its window starts.
 */
export function toLiveQueue(
    queue: Queue,
    source: PlayerSource | null,
    waiting: readonly AutoplayEntry[] = [],
): [LiveQueueInput, number] {
    const [start, end] = savedWindow(queue.items.length, queue.index)
    const items = queue.items.slice(start, end)
    const positions = new Map(items.map((item, at) => [item.key, at]))
    const order =
        queue.shuffle && queue.original
            ? queue.original.flatMap((key) => {
                  const at = positions.get(key)
                  return at === undefined ? [] : [at]
              })
            : []
    return [
        {
            items: items.map((item) => ({
                trackId: item.track.id ?? '',
                autoplay: item.autoplay === true,
            })),
            shuffle: queue.shuffle,
            originalOrder: order.length === items.length ? order : [],
            source: source ? apiSourceOf(source) : null,
            waitingTrackIds: waiting
                .map((entry) => entry.track.id)
                .filter((id): id is string => !!id)
                .slice(0, maxLiveWaiting),
        },
        start,
    ]
}

/**
 * The publication of the state of the player. The queue is only part of the message when it
 * differs from the one published last (`publishedSignature`) or when the message must name it.
 */
export function toPublication(
    snapshot: PlayerLiveSnapshot,
    publishedSignature: string | null,
    includeQueue = false,
): Publication {
    const [queue, windowStart] = toLiveQueue(snapshot.queue, snapshot.source, snapshot.waiting)
    const queueSignature = JSON.stringify(queue)
    const index = snapshot.queue.index - windowStart
    const currentIndex = index >= 0 && index < queue.items.length ? index : -1
    const input: LivePlaybackInput = {
        status:
            currentIndex < 0
                ? LivePlaybackStatusObject.Idle
                : liveStatus(snapshot.playback, snapshot.loading),
        queue: includeQueue || queueSignature !== publishedSignature ? queue : null,
        currentIndex,
        positionMilliseconds: currentIndex < 0 ? 0 : milliseconds(snapshot.position),
        durationMilliseconds: currentIndex < 0 ? 0 : milliseconds(snapshot.duration),
        repeat: repeatToApi[snapshot.repeat],
        volume: unit(snapshot.volume),
        muted: snapshot.muted,
        crossfade: snapshot.crossfade,
        autoplay: snapshot.autoplay,
        radio: snapshot.radio ? plainStation(snapshot.radio.station) : null,
        radioStarting: !!snapshot.radio && snapshot.radioStarting === true,
        radioStartFailure:
            !snapshot.radio && snapshot.radioFailure
                ? radioFailureToApi[snapshot.radioFailure]
                : null,
    }
    return { input, queueSignature, windowStart }
}

/**
 * The live playback after the hub accepted a publication of this device: the server sends the
 * change only to the other devices, so this device applies it itself, with the radio it plays.
 */
export function liveAfterPublication(
    input: LivePlaybackInput,
    queue: LiveQueueInput,
    deviceId: string,
    version: number,
    queueVersion: number,
    radio: RadioChoice | null = null,
): LivePlayback {
    return {
        version,
        queueVersion,
        activeDeviceId: deviceId,
        status: input.status,
        currentIndex: input.currentIndex,
        currentTrackId: queue.items[input.currentIndex]?.trackId ?? null,
        queueLength: queue.items.length,
        positionMilliseconds: input.positionMilliseconds,
        durationMilliseconds: input.durationMilliseconds,
        shuffle: queue.shuffle,
        repeat: input.repeat,
        source: queue.source ?? null,
        volume: input.volume,
        muted: input.muted,
        crossfade: input.crossfade,
        autoplay: input.autoplay,
        handover: null,
        radio: radio ? playingRadioOf(radio) : null,
        radioStarting: !!radio && input.radioStarting === true,
        radioStartFailure: radio ? null : (input.radioStartFailure ?? null),
    }
}
