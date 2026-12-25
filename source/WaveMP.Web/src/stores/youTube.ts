import { defineStore } from 'pinia'
import { computed, ref, shallowRef, watch } from 'vue'
import type { YouTubeConnection } from '@/api/generated/schema'
import { useSessionStore } from '@/stores/session'
import { connectYouTube, disconnectYouTube, getYouTubeConnection, testYouTube } from '@/youtube/api'
import { youTubeConnectionState } from '@/youtube/presentation'

export type YouTubeLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/**
 * The YouTube connection of the current profile: its Google account, which WaveMP only reads to
 * import the playlists of YouTube Music. Changes pass errors on to the page, which shows them.
 */
export const useYouTubeStore = defineStore('youTube', () => {
    const connection = shallowRef<YouTubeConnection | null>(null)
    const status = ref<YouTubeLoadStatus>('idle')
    const state = computed(() => youTubeConnectionState(connection.value))

    async function load(): Promise<void> {
        status.value = connection.value ? 'ready' : 'loading'
        try {
            connection.value = (await getYouTubeConnection()) ?? null
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    async function connect(code: string, requestState: string): Promise<void> {
        connection.value = (await connectYouTube(code, requestState)) ?? connection.value
    }

    async function disconnect(): Promise<void> {
        await disconnectYouTube()
        await load()
    }

    async function test(): Promise<YouTubeConnection | undefined> {
        const tested = await testYouTube()
        connection.value = tested ?? connection.value
        return tested
    }

    /** Forgets the connection, e.g. when the profile changes. */
    function clear(): void {
        connection.value = null
        status.value = 'idle'
    }

    watch(
        () => useSessionStore().token,
        () => clear(),
    )

    return { connection, status, state, load, connect, disconnect, test, clear }
})
