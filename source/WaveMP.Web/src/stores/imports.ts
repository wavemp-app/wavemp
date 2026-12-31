import { defineStore } from 'pinia'
import { computed, ref, shallowRef, watch } from 'vue'
import type { Import } from '@/api/generated/schema'
import { deleteImport, listImports, uploadImport, type ImportRefusal } from '@/imports/api'
import { compareTimes, isOlderImport } from '@/imports/order'
import { useSessionStore } from './session'

export type ImportsStatus = 'idle' | 'loading' | 'ready' | 'error'

/** Imports loaded per page. */
export const importPageSize = 50

/** A file the server refused before its upload started; only this page knows it. */
export interface RefusedImport {
    readonly key: number
    readonly fileName: string
    readonly reason: ImportRefusal
}

/**
 * The imports of audio and video files: the list of the server (newest first, admins see those of
 * every profile unless only their own are chosen) and the uploads of this page. Files are sent one
 * after the other; the server processes them in the background and tells the changes through the
 * device hub (applyChange). The list belongs to the session; another profile starts anew.
 *
 * The answers of the uploads, the changes of the hub and the pages of the list arrive in any order:
 * an import never goes back to an older state of it (by its time of change), and a change that
 * arrives while the list loads stays over the page.
 */
export const useImportsStore = defineStore('imports', () => {
    const session = useSessionStore()

    const items = shallowRef<Import[]>([])
    const total = ref(0)
    const status = ref<ImportsStatus>('idle')
    const loadingMore = ref(false)
    /** Admins: only the own imports. */
    const mine = ref(false)
    /** Files the server refused before their upload, newest first. */
    const refused = ref<RefusedImport[]>([])
    /** Ids of uploads that stopped in this browser (the connection failed). */
    const stopped = ref<ReadonlySet<string>>(new Set())
    /** Files that wait for their upload. */
    const waiting = ref(0)
    /** Id of the import whose parts are being sent. */
    const sending = ref<string | null>(null)

    let generation = 0
    /** The newest changes per import that arrived while the first page loads. */
    let changesWhileLoading: Map<string, Import> | null = null
    let refusedKey = 0
    let queue: File[] = []
    let running: Promise<void> | null = null
    let abort = new AbortController()

    const hasMore = computed(() => status.value === 'ready' && items.value.length < total.value)
    const busy = computed(() => waiting.value > 0 || sending.value !== null)

    function shows(item: Import): boolean {
        return !mine.value || !session.isAdmin || item.userId === session.profile?.id
    }

    /** Puts the import at its place: replaced where it is, otherwise at the top; never an older state. */
    function applyChange(item: Import): void {
        if (changesWhileLoading) {
            const known = changesWhileLoading.get(item.id)
            if (!known || !isOlderImport(item, known)) {
                changesWhileLoading.set(item.id, item)
            }
        }

        const index = items.value.findIndex((entry) => entry.id === item.id)
        if (index >= 0) {
            if (isOlderImport(item, items.value[index]!)) {
                return
            }

            const next = [...items.value]
            next[index] = item
            items.value = next
        } else if (shows(item)) {
            items.value = [item, ...items.value]
            total.value += 1
        }
    }

    async function load(): Promise<void> {
        const current = ++generation
        const changes = new Map<string, Import>()
        changesWhileLoading = changes
        status.value = 'loading'
        loadingMore.value = false
        try {
            const page = await listImports({ offset: 0, limit: importPageSize, mine: mine.value })
            if (current !== generation) {
                return
            }

            changesWhileLoading = null
            items.value = page?.items ?? []
            total.value = page?.total ?? items.value.length
            // The page was read on the server before these changes arrived, or at the same time. The
            // list is newest first: a change of an import of a later page waits for its page.
            const complete = items.value.length >= total.value
            const oldest = items.value.at(-1)?.createdAt ?? ''
            for (const change of changes.values()) {
                if (
                    complete ||
                    compareTimes(change.createdAt, oldest) >= 0 ||
                    items.value.some((entry) => entry.id === change.id)
                ) {
                    applyChange(change)
                }
            }

            status.value = 'ready'
        } catch {
            if (current === generation) {
                status.value = 'error'
            }
        } finally {
            if (changesWhileLoading === changes) {
                changesWhileLoading = null
            }
        }
    }

    async function loadMore(): Promise<void> {
        if (!hasMore.value || loadingMore.value) {
            return
        }

        const current = generation
        loadingMore.value = true
        try {
            const page = await listImports({
                offset: items.value.length,
                limit: importPageSize,
                mine: mine.value,
            })
            if (current !== generation) {
                return
            }

            const known = new Set(items.value.map((item) => item.id))
            items.value = [
                ...items.value,
                ...(page?.items ?? []).filter((item) => !known.has(item.id)),
            ]
            total.value = page?.total ?? total.value
        } catch {
            // The button stays; the next click tries again.
        } finally {
            if (current === generation) {
                loadingMore.value = false
            }
        }
    }

    function setMine(value: boolean): Promise<void> {
        mine.value = value
        return load()
    }

    function markStopped(id: string, value: boolean): void {
        const next = new Set(stopped.value)
        if (value) {
            next.add(id)
        } else {
            next.delete(id)
        }
        stopped.value = next
    }

    async function uploadOne(file: File, signal: AbortSignal): Promise<void> {
        const result = await uploadImport(file, {
            signal,
            started: (item) => {
                sending.value = item.id
                applyChange(item)
            },
            progress: applyChange,
        })
        sending.value = null
        switch (result.kind) {
            case 'uploaded':
                applyChange(result.item)
                break
            case 'refused':
                refused.value = [
                    { key: ++refusedKey, fileName: file.name, reason: result.reason },
                    ...refused.value,
                ]
                break
            case 'failed':
                if (result.item) {
                    applyChange(result.item)
                    if (result.item.status === 'Uploading') {
                        markStopped(result.item.id, true)
                    }
                }
                break
            case 'canceled':
                break
        }
    }

    async function run(): Promise<void> {
        const signal = abort.signal
        while (queue.length > 0 && !signal.aborted) {
            const file = queue.shift()!
            waiting.value = queue.length
            await uploadOne(file, signal)
        }
        waiting.value = 0
        running = null
    }

    /** Uploads the files one after the other; the promise ends with the last one. */
    function upload(files: readonly File[]): Promise<void> {
        queue = [...queue, ...files]
        waiting.value = queue.length
        running ??= run()
        return running
    }

    /** Removes an import from the list; an upload of this page stops first. */
    async function remove(id: string): Promise<'deleted' | 'notFound' | 'inProgress' | 'error'> {
        if (sending.value === id) {
            abort.abort()
            abort = new AbortController()
            await running
            running = queue.length > 0 ? run() : null
        }

        const result = await deleteImport(id)
        if (result === 'deleted' || result === 'notFound') {
            // A change of it that arrived while the list loads does not bring it back.
            changesWhileLoading?.delete(id)
            const before = items.value.length
            items.value = items.value.filter((item) => item.id !== id)
            total.value = Math.max(0, total.value - (before - items.value.length))
            markStopped(id, false)
        }

        return result
    }

    function dismissRefused(key: number): void {
        refused.value = refused.value.filter((entry) => entry.key !== key)
    }

    function reset(): void {
        generation += 1
        changesWhileLoading = null
        abort.abort()
        abort = new AbortController()
        queue = []
        running = null
        items.value = []
        total.value = 0
        status.value = 'idle'
        loadingMore.value = false
        mine.value = false
        refused.value = []
        stopped.value = new Set()
        waiting.value = 0
        sending.value = null
    }

    watch(() => session.token, reset)

    return {
        items,
        total,
        status,
        loadingMore,
        mine,
        refused,
        stopped,
        waiting,
        sending,
        hasMore,
        busy,
        load,
        loadMore,
        setMine,
        upload,
        remove,
        applyChange,
        dismissRefused,
        reset,
    }
})
