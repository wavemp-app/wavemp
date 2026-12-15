import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
    createVideoSeekGesture,
    doubleTapWindow,
    seekSeriesWindow,
    videoSeekDelta,
    videoSeekDirection,
    videoSeekRoom,
    type VideoSeekOverlay,
} from '../videoSeek'

/** A gesture on a song of `duration` seconds at `position`, with the browser timers faked. */
function gesture(options: { position?: number; duration?: number; step?: number } = {}) {
    const player = {
        position: options.position ?? 60,
        duration: options.duration ?? 200,
        step: options.step ?? 10,
    }
    const seek = vi.fn((to: number) => {
        player.position = to
    })
    const overlays: (VideoSeekOverlay | null)[] = []
    const subject = createVideoSeekGesture({
        step: () => player.step,
        position: () => player.position,
        duration: () => player.duration,
        seek,
        overlay: (value) => overlays.push(value),
    })
    return { subject, player, seek, overlays, last: () => overlays.at(-1) }
}

describe('video seek', () => {
    beforeEach(() => {
        vi.useFakeTimers()
    })

    afterEach(() => {
        vi.useRealTimers()
    })

    describe('halves of the video', () => {
        it('go back on the left half and forward on the right half', () => {
            expect(videoSeekDirection(10, 0, 400)).toBe('backward')
            expect(videoSeekDirection(199, 0, 400)).toBe('backward')
            expect(videoSeekDirection(200, 0, 400)).toBe('forward')
            expect(videoSeekDirection(390, 0, 400)).toBe('forward')
            expect(videoSeekDirection(150, 100, 200)).toBe('backward')
            expect(videoSeekDirection(250, 100, 200)).toBe('forward')
        })

        it('sign the seconds and know the room to the start and the end', () => {
            expect(videoSeekDelta('backward', 20)).toBe(-20)
            expect(videoSeekDelta('forward', 20)).toBe(20)
            expect(videoSeekRoom('backward', 25, 200)).toBe(25)
            expect(videoSeekRoom('forward', 25, 200)).toBe(175)
            expect(videoSeekRoom('forward', 210, 200)).toBe(0)
        })
    })

    describe('a double click or double tap', () => {
        it('on the left half jumps back by the step, once the series is over', () => {
            const { subject, seek, last } = gesture({ position: 60 })

            subject.tap('backward')
            subject.tap('backward')

            expect(seek).not.toHaveBeenCalled()
            expect(last()).toMatchObject({
                direction: 'backward',
                seconds: 10,
                count: 1,
                limit: false,
            })

            vi.advanceTimersByTime(seekSeriesWindow)
            expect(seek).toHaveBeenCalledExactlyOnceWith(50)
            expect(last()).toBeNull()
        })

        it('on the right half jumps forward by the step of the profile', () => {
            const { subject, seek } = gesture({ position: 60, step: 15 })

            subject.tap('forward')
            subject.tap('forward')
            vi.advanceTimersByTime(seekSeriesWindow)

            expect(seek).toHaveBeenCalledExactlyOnceWith(75)
        })

        it('adds up further clicks right after it, with one seek at the end', () => {
            const { subject, seek, last } = gesture({ position: 100 })

            subject.tap('backward')
            subject.tap('backward')
            vi.advanceTimersByTime(seekSeriesWindow - 1)
            subject.tap('backward')
            vi.advanceTimersByTime(seekSeriesWindow - 1)
            subject.tap('backward')

            expect(last()).toMatchObject({ direction: 'backward', seconds: 30, count: 3 })
            expect(seek).not.toHaveBeenCalled()

            vi.advanceTimersByTime(seekSeriesWindow)
            expect(seek).toHaveBeenCalledExactlyOnceWith(70)
        })

        it('seeks from where the music is at the end of the series', () => {
            const { subject, seek, player } = gesture({ position: 100 })

            subject.tap('forward')
            subject.tap('forward')
            player.position = 100.6
            vi.advanceTimersByTime(seekSeriesWindow)

            expect(seek).toHaveBeenCalledExactlyOnceWith(110.6)
        })

        it('stops at the start of the song and grows no further there', () => {
            const { subject, seek, last } = gesture({ position: 25 })

            subject.tap('backward')
            subject.tap('backward')
            subject.tap('backward')
            expect(last()).toMatchObject({ seconds: 20, limit: false })
            subject.tap('backward')
            expect(last()).toMatchObject({ seconds: 30, limit: true })
            subject.tap('backward')
            expect(last()).toMatchObject({ seconds: 30, limit: true, count: 4 })

            vi.advanceTimersByTime(seekSeriesWindow)
            expect(seek).toHaveBeenCalledExactlyOnceWith(0)
        })

        it('stops at the end of the song', () => {
            const { subject, seek, last } = gesture({ position: 195, duration: 200 })

            subject.tap('forward')
            subject.tap('forward')
            expect(last()).toMatchObject({ seconds: 10, limit: true })

            vi.advanceTimersByTime(seekSeriesWindow)
            expect(seek).toHaveBeenCalledExactlyOnceWith(200)
        })

        it('needs both clicks within the window and on the same half', () => {
            const { subject, seek, overlays } = gesture()

            subject.tap('backward')
            vi.advanceTimersByTime(doubleTapWindow + 1)
            subject.tap('backward')
            vi.advanceTimersByTime(doubleTapWindow + 1)
            subject.tap('backward')
            subject.tap('forward')
            vi.advanceTimersByTime(seekSeriesWindow)

            expect(seek).not.toHaveBeenCalled()
            expect(overlays).toEqual([])
        })

        it('ends with a click on the other half, which starts anew', () => {
            const { subject, seek } = gesture({ position: 60 })

            subject.tap('backward')
            subject.tap('backward')
            subject.tap('forward')
            expect(seek).toHaveBeenCalledExactlyOnceWith(50)

            subject.tap('forward')
            vi.advanceTimersByTime(seekSeriesWindow)
            expect(seek).toHaveBeenLastCalledWith(60)
            expect(seek).toHaveBeenCalledTimes(2)
        })

        it('does nothing while the length of the song is unknown', () => {
            const { subject, seek, overlays } = gesture({ duration: 0 })

            subject.tap('forward')
            subject.tap('forward')
            vi.advanceTimersByTime(seekSeriesWindow)

            expect(seek).not.toHaveBeenCalled()
            expect(overlays).toEqual([])
        })

        it('still seeks when the video closes during the series', () => {
            const { subject, seek, last } = gesture({ position: 60 })

            subject.tap('forward')
            subject.tap('forward')
            subject.dispose()

            expect(seek).toHaveBeenCalledExactlyOnceWith(70)
            expect(last()).toBeNull()
            vi.advanceTimersByTime(seekSeriesWindow)
            expect(seek).toHaveBeenCalledTimes(1)
        })

        it('counts every click of every series, so an effect can start anew', () => {
            const { subject, overlays } = gesture()

            subject.tap('forward')
            subject.tap('forward')
            subject.tap('forward')
            vi.advanceTimersByTime(seekSeriesWindow)
            subject.tap('forward')
            subject.tap('forward')

            expect(overlays.filter((value) => value !== null).map((value) => value.serial)).toEqual(
                [1, 2, 3],
            )
        })
    })

    describe('a single click or tap', () => {
        it('keeps its function once the window for a second one has passed', () => {
            const { subject, seek } = gesture()
            const single = vi.fn()

            subject.tap('forward', single)
            expect(single).not.toHaveBeenCalled()

            vi.advanceTimersByTime(doubleTapWindow)
            expect(single).toHaveBeenCalledOnce()
            expect(seek).not.toHaveBeenCalled()
        })

        it('does not run when it becomes a double click', () => {
            const { subject } = gesture()
            const single = vi.fn()

            subject.tap('backward', single)
            subject.tap('backward', single)
            vi.advanceTimersByTime(seekSeriesWindow + doubleTapWindow)

            expect(single).not.toHaveBeenCalled()
        })

        it('runs at once when the next click is on the other half', () => {
            const { subject } = gesture()
            const first = vi.fn()
            const second = vi.fn()

            subject.tap('backward', first)
            subject.tap('forward', second)
            expect(first).toHaveBeenCalledOnce()
            expect(second).not.toHaveBeenCalled()

            vi.advanceTimersByTime(doubleTapWindow)
            expect(second).toHaveBeenCalledOnce()
        })

        it('is dropped when the video closes before the window has passed', () => {
            const { subject } = gesture()
            const single = vi.fn()

            subject.tap('forward', single)
            subject.dispose()
            vi.advanceTimersByTime(doubleTapWindow)

            expect(single).not.toHaveBeenCalled()
        })
    })

    describe('the keys of the video', () => {
        it('seek at once and show the sum of the presses in a row', () => {
            const { subject, seek, last } = gesture({ position: 60 })

            subject.key('backward', 5)
            expect(seek).toHaveBeenLastCalledWith(55)
            subject.key('backward', 5)
            expect(seek).toHaveBeenLastCalledWith(50)
            expect(last()).toMatchObject({ direction: 'backward', seconds: 10, count: 2 })

            subject.key('forward', 10)
            expect(seek).toHaveBeenLastCalledWith(60)
            expect(last()).toMatchObject({ direction: 'forward', seconds: 10, count: 1 })

            vi.advanceTimersByTime(seekSeriesWindow)
            expect(last()).toBeNull()
            expect(seek).toHaveBeenCalledTimes(3)
        })

        it('stop at the start and the end of the song', () => {
            const { subject, seek, last } = gesture({ position: 3, duration: 200 })

            subject.key('backward', 10)
            expect(seek).toHaveBeenLastCalledWith(0)
            expect(last()).toMatchObject({ limit: true })

            subject.key('forward', 10)
            subject.key('forward', 300)
            expect(seek).toHaveBeenLastCalledWith(200)
            expect(last()).toMatchObject({ limit: true })
        })

        it('end a series of clicks first, which seeks', () => {
            const { subject, seek } = gesture({ position: 60 })

            subject.tap('forward')
            subject.tap('forward')
            subject.key('forward', 5)

            expect(seek.mock.calls).toEqual([[70], [75]])
        })
    })
})
