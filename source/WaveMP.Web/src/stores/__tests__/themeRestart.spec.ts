import { createPinia, setActivePinia } from 'pinia'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { flushPromises } from '@vue/test-utils'
import { themeRestartDependencies, useThemeRestartStore } from '../themeRestart'
import { usePlayerStore } from '../player'
import { useSessionStore } from '../session'
import { restartSettleMilliseconds } from '@/themes/launchStatusBar'

const flush = vi.hoisted(() => vi.fn(() => Promise.resolve()))

// The player, the saved playback state and the session as far as the restart reads them.
vi.mock('../player', async () => {
    const { defineStore: define } = await import('pinia')
    const { ref: state } = await import('vue')
    return {
        usePlayerStore: define('player', () => ({
            playback: state<'idle' | 'playing' | 'paused'>('idle'),
            loading: state(false),
        })),
    }
})
vi.mock('../resume', async () => {
    const { defineStore: define } = await import('pinia')
    return { useResumeStore: define('resume', () => ({ flush })) }
})
vi.mock('../session', async () => {
    const { defineStore: define } = await import('pinia')
    const { ref: state } = await import('vue')
    return { useSessionStore: define('session', () => ({ token: state<string | null>('a') })) }
})

const original = { ...themeRestartDependencies }

describe('theme restart store', () => {
    let reload: ReturnType<typeof vi.fn>
    let rememberScroll: ReturnType<typeof vi.fn>
    let applies: boolean

    beforeEach(() => {
        vi.useFakeTimers()
        flush.mockClear()
        setActivePinia(createPinia())
        applies = true
        reload = vi.fn()
        rememberScroll = vi.fn()
        Object.assign(themeRestartDependencies, {
            applies: () => applies,
            differsFromLaunch: () => true,
            rememberScroll,
            reload,
            setTimeout: (handler: () => void, milliseconds: number) =>
                window.setTimeout(handler, milliseconds),
            clearTimeout: (id: number) => window.clearTimeout(id),
        })
    })

    afterEach(() => {
        Object.assign(themeRestartDependencies, original)
        vi.useRealTimers()
    })

    async function changeTheme(): Promise<void> {
        const store = useThemeRestartStore()
        await store.afterThemeChange(Promise.resolve())
        await flushPromises()
    }

    it('saves the playback state and the place on the page, then reloads the app', async () => {
        await changeTheme()
        expect(reload).not.toHaveBeenCalled()

        await vi.advanceTimersByTimeAsync(restartSettleMilliseconds)
        await flushPromises()

        expect(flush).toHaveBeenCalledOnce()
        expect(rememberScroll).toHaveBeenCalledOnce()
        expect(reload).toHaveBeenCalledOnce()
    })

    it('does not reload where the status bar follows by itself', async () => {
        applies = false
        await changeTheme()
        await vi.advanceTimersByTimeAsync(restartSettleMilliseconds * 2)

        expect(reload).not.toHaveBeenCalled()
    })

    it('waits while music plays and reloads once it is paused', async () => {
        const player = usePlayerStore()
        const store = useThemeRestartStore()
        player.playback = 'playing'

        await changeTheme()
        await vi.advanceTimersByTimeAsync(restartSettleMilliseconds)
        await flushPromises()
        expect(store.waitsForPlayback).toBe(true)
        expect(reload).not.toHaveBeenCalled()

        player.playback = 'paused'
        await flushPromises()
        expect(store.waitsForPlayback).toBe(false)
        expect(reload).toHaveBeenCalledOnce()
    })

    it('waits while a song loads to play', async () => {
        const player = usePlayerStore()
        player.playback = 'idle'
        player.loading = true

        await changeTheme()
        await vi.advanceTimersByTimeAsync(restartSettleMilliseconds)
        await flushPromises()
        expect(reload).not.toHaveBeenCalled()

        player.loading = false
        await flushPromises()
        expect(reload).toHaveBeenCalledOnce()
    })

    it('forgets a waiting restart when another profile is selected', async () => {
        const player = usePlayerStore()
        const session = useSessionStore()
        const store = useThemeRestartStore()
        player.playback = 'playing'

        await changeTheme()
        await vi.advanceTimersByTimeAsync(restartSettleMilliseconds)
        await flushPromises()
        expect(store.waitsForPlayback).toBe(true)

        session.token = 'b'
        await flushPromises()
        expect(store.waitsForPlayback).toBe(false)
        player.playback = 'paused'
        await flushPromises()
        expect(reload).not.toHaveBeenCalled()
    })
})
