import { defineStore } from 'pinia'
import { ref, shallowRef, watch } from 'vue'
import type { MediaServer, MediaServerKind } from '@/api/generated/schema'
import {
    connectMediaServer,
    disconnectMediaServer,
    listMediaServers,
    testMediaServer,
    type MediaServerLogin,
} from '@/mediaServers/api'
import { useSessionStore } from '@/stores/session'

export type MediaServersLoadStatus = 'idle' | 'loading' | 'ready' | 'error'

/**
 * The media servers of the current profile (Plex, Jellyfin, Emby, Subsonic), whose playlists it
 * imports. Changes pass errors on to the page, which shows them.
 */
export const useMediaServersStore = defineStore('mediaServers', () => {
    const servers = shallowRef<MediaServer[]>([])
    const status = ref<MediaServersLoadStatus>('idle')

    function replace(server: MediaServer | undefined): void {
        if (server) {
            servers.value = servers.value.some((item) => item.kind === server.kind)
                ? servers.value.map((item) => (item.kind === server.kind ? server : item))
                : [...servers.value, server]
        }
    }

    async function load(): Promise<void> {
        status.value = servers.value.length > 0 ? 'ready' : 'loading'
        try {
            servers.value = (await listMediaServers())?.servers ?? []
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    async function connect(kind: MediaServerKind, login: MediaServerLogin): Promise<void> {
        replace(await connectMediaServer(kind, login))
    }

    async function test(kind: MediaServerKind): Promise<MediaServer | undefined> {
        const tested = await testMediaServer(kind)
        replace(tested)
        return tested
    }

    async function disconnect(kind: MediaServerKind): Promise<void> {
        await disconnectMediaServer(kind)
        await load()
    }

    function serverOf(kind: MediaServerKind): MediaServer | undefined {
        return servers.value.find((item) => item.kind === kind)
    }

    /** Forgets the servers, e.g. when the profile changes. */
    function clear(): void {
        servers.value = []
        status.value = 'idle'
    }

    watch(
        () => useSessionStore().token,
        () => clear(),
    )

    return { servers, status, load, connect, test, disconnect, serverOf, clear }
})
