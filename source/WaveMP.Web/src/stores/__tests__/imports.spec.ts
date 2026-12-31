import { beforeEach, describe, expect, it, vi } from 'vitest'
import { nextTick } from 'vue'
import { createPinia, setActivePinia } from 'pinia'
import type { Import } from '@/api/generated/schema'
import type { ImportUploadOptions, ImportUploadResult } from '@/imports/api'

const api = vi.hoisted(() => ({
    list: vi.fn(),
    remove: vi.fn(),
    upload: vi.fn(),
}))

vi.mock('@/imports/api', () => ({
    listImports: api.list,
    deleteImport: api.remove,
    uploadImport: api.upload,
}))

const { useImportsStore } = await import('../imports')
const { useSessionStore } = await import('../session')

function item(id: string, changes: Partial<Import> = {}): Import {
    return {
        id,
        origin: 'Upload',
        userId: 'anna',
        fileName: `${id}.flac`,
        kind: 'Audio',
        sizeBytes: 10,
        receivedBytes: 10,
        status: 'Imported',
        createdAt: '2026-12-17T10:00:00Z',
        updatedAt: '2026-12-17T10:00:00Z',
        ...changes,
    }
}

function signIn(role: 'Admin' | 'User' = 'User', token = 'token'): void {
    useSessionStore().$patch({
        token,
        sessionId: 'session',
        expiresAt: new Date(Date.now() + 60_000).toISOString(),
        profile: {
            id: 'anna',
            name: 'Anna',
            initials: 'A',
            color: '#2e7d32',
            role,
            isBuiltIn: false,
            hasPin: false,
            avatarVersion: null,
            avatarPresetId: null,
        },
        language: 'en',
    })
}

describe('imports store', () => {
    beforeEach(() => {
        setActivePinia(createPinia())
        api.list.mockReset()
        api.remove.mockReset()
        api.upload.mockReset()
        signIn()
    })

    it('loads the first page and the next one', async () => {
        api.list
            .mockResolvedValueOnce({
                items: [item('a'), item('b')],
                total: 3,
                offset: 0,
                limit: 50,
            })
            .mockResolvedValueOnce({ items: [item('c')], total: 3, offset: 2, limit: 50 })
        const store = useImportsStore()

        await store.load()
        expect(store.hasMore).toBe(true)
        await store.loadMore()

        expect(api.list).toHaveBeenNthCalledWith(1, { offset: 0, limit: 50, mine: false })
        expect(api.list).toHaveBeenNthCalledWith(2, { offset: 2, limit: 50, mine: false })
        expect(store.items.map((entry) => entry.id)).toEqual(['a', 'b', 'c'])
        expect(store.hasMore).toBe(false)
    })

    it('reports errors while loading', async () => {
        api.list.mockRejectedValue(new Error('offline'))
        const store = useImportsStore()

        await store.load()

        expect(store.status).toBe('error')
    })

    it('replaces changed imports in place and puts new ones at the top', async () => {
        api.list.mockResolvedValue({
            items: [item('a'), item('b')],
            total: 2,
            offset: 0,
            limit: 50,
        })
        const store = useImportsStore()
        await store.load()

        store.applyChange(item('b', { status: 'Rejected', errorCode: 'protected' }))
        store.applyChange(item('new', { status: 'Queued' }))

        expect(store.items.map((entry) => [entry.id, entry.status])).toEqual([
            ['new', 'Queued'],
            ['a', 'Imported'],
            ['b', 'Rejected'],
        ])
        expect(store.total).toBe(3)
    })

    describe('with states that arrive out of order', () => {
        // Times as the server writes them, with seven digits of a second.
        const earlier = '2026-12-17T10:00:01.1234561+00:00'
        const later = '2026-12-17T10:00:01.1234567+00:00'

        it('keeps the change of the hub that arrived before the older answer of the upload', async () => {
            const store = useImportsStore()
            api.upload.mockImplementation(
                async (file: File, options: ImportUploadOptions): Promise<ImportUploadResult> => {
                    const started = item(file.name, { status: 'Uploading', receivedBytes: 0 })
                    options.started?.(started)
                    // The server checked the file and rejected it before its answer arrived.
                    store.applyChange(
                        item(file.name, {
                            status: 'Rejected',
                            errorCode: 'unsupported_format',
                            updatedAt: later,
                        }),
                    )
                    return {
                        kind: 'uploaded',
                        item: { ...started, status: 'Queued', updatedAt: earlier },
                    }
                },
            )

            await store.upload([new File(['a'], 'one.flac')])

            expect(store.items.map((entry) => [entry.id, entry.status])).toEqual([
                ['one.flac', 'Rejected'],
            ])
            expect(store.total).toBe(1)
        })

        it('keeps the changes that arrived while the list loaded', async () => {
            let answer: (page: object) => void = () => {}
            api.list.mockReturnValue(new Promise((resolve) => (answer = resolve)))
            const store = useImportsStore()
            const loaded = store.load()

            store.applyChange(item('a', { status: 'Rejected', updatedAt: later }))
            store.applyChange(item('new', { status: 'Queued', updatedAt: later }))
            answer({
                items: [item('a', { status: 'Processing', updatedAt: earlier }), item('b')],
                total: 2,
                offset: 0,
                limit: 50,
            })
            await loaded

            expect(store.items.map((entry) => [entry.id, entry.status])).toEqual([
                ['new', 'Queued'],
                ['a', 'Rejected'],
                ['b', 'Imported'],
            ])
            expect(store.total).toBe(3)
        })

        it('takes the newer state of the page over an older change that arrived while it loaded', async () => {
            let answer: (page: object) => void = () => {}
            api.list.mockReturnValue(new Promise((resolve) => (answer = resolve)))
            const store = useImportsStore()
            const loaded = store.load()

            store.applyChange(item('a', { status: 'Processing', updatedAt: earlier }))
            answer({
                items: [item('a', { status: 'Imported', updatedAt: later })],
                total: 1,
                offset: 0,
                limit: 50,
            })
            await loaded

            expect(store.items.map((entry) => [entry.id, entry.status])).toEqual([
                ['a', 'Imported'],
            ])
            expect(store.total).toBe(1)
        })

        it('leaves a change of an import of a later page to that page', async () => {
            let answer: (page: object) => void = () => {}
            api.list.mockReturnValue(new Promise((resolve) => (answer = resolve)))
            const store = useImportsStore()
            const loaded = store.load()

            store.applyChange(
                item('older', {
                    createdAt: '2026-12-16T10:00:00Z',
                    status: 'Failed',
                    updatedAt: later,
                }),
            )
            answer({ items: [item('a'), item('b')], total: 3, offset: 0, limit: 50 })
            await loaded

            expect(store.items.map((entry) => entry.id)).toEqual(['a', 'b'])
            expect(store.total).toBe(3)
        })

        it('does not bring back an import removed while the list loaded', async () => {
            let answer: (page: object) => void = () => {}
            api.list.mockReturnValue(new Promise((resolve) => (answer = resolve)))
            api.remove.mockResolvedValue('deleted')
            const store = useImportsStore()
            const loaded = store.load()

            store.applyChange(item('gone', { status: 'Rejected', updatedAt: later }))
            expect(await store.remove('gone')).toBe('deleted')
            answer({ items: [item('b')], total: 1, offset: 0, limit: 50 })
            await loaded

            expect(store.items.map((entry) => entry.id)).toEqual(['b'])
            expect(store.total).toBe(1)
        })

        it('keeps only the changes of the last load', async () => {
            const answers: ((page: object) => void)[] = []
            api.list.mockImplementation(() => new Promise((resolve) => answers.push(resolve)))
            const store = useImportsStore()
            const first = store.load()
            store.applyChange(item('old', { status: 'Queued' }))
            const second = store.load()
            answers[1]!({ items: [item('b')], total: 1, offset: 0, limit: 50 })
            await second
            answers[0]!({ items: [], total: 0, offset: 0, limit: 50 })
            await first

            // The change before the second load is in its page or older than it.
            expect(store.items.map((entry) => entry.id)).toEqual(['b'])
            expect(store.total).toBe(1)
        })
    })

    it('leaves the imports of other profiles out while an admin shows only the own ones', async () => {
        signIn('Admin')
        api.list.mockResolvedValue({ items: [], total: 0, offset: 0, limit: 50 })
        const store = useImportsStore()

        await store.setMine(true)
        store.applyChange(item('other', { userId: 'ben' }))
        store.applyChange(item('own'))

        expect(api.list).toHaveBeenCalledWith({ offset: 0, limit: 50, mine: true })
        expect(store.items.map((entry) => entry.id)).toEqual(['own'])
    })

    it('uploads the files one after the other and keeps the refused ones', async () => {
        const order: string[] = []
        api.upload.mockImplementation(
            async (file: File, options: ImportUploadOptions): Promise<ImportUploadResult> => {
                order.push(file.name)
                if (file.name === 'notes.txt') {
                    return { kind: 'refused', reason: 'unsupportedFormat' }
                }

                const started = item(file.name, { status: 'Uploading', receivedBytes: 0 })
                options.started?.(started)
                options.progress?.({ ...started, receivedBytes: 5 })
                return {
                    kind: 'uploaded',
                    item: { ...started, receivedBytes: 10, status: 'Queued' },
                }
            },
        )
        const store = useImportsStore()

        await store.upload([new File(['a'], 'one.flac'), new File(['b'], 'notes.txt')])

        expect(order).toEqual(['one.flac', 'notes.txt'])
        expect(store.items.map((entry) => [entry.id, entry.status])).toEqual([
            ['one.flac', 'Queued'],
        ])
        expect(store.refused).toEqual([
            { key: expect.any(Number), fileName: 'notes.txt', reason: 'unsupportedFormat' },
        ])
        expect(store.busy).toBe(false)
        store.dismissRefused(store.refused[0]!.key)
        expect(store.refused).toEqual([])
    })

    it('marks an upload that stopped in the browser', async () => {
        api.upload.mockResolvedValue({
            kind: 'failed',
            item: item('broken', { status: 'Uploading', receivedBytes: 4 }),
        })
        const store = useImportsStore()

        await store.upload([new File(['x'], 'broken.flac')])

        expect(store.stopped.has('broken')).toBe(true)
        expect(store.items.map((entry) => entry.id)).toEqual(['broken'])
    })

    it('removes an import and cancels its upload first', async () => {
        let signal: AbortSignal | undefined
        let finish: (result: ImportUploadResult) => void = () => undefined
        api.upload.mockImplementation((_file: File, options: ImportUploadOptions) => {
            signal = options.signal
            options.started?.(item('running', { status: 'Uploading', receivedBytes: 0 }))
            signal?.addEventListener('abort', () => finish({ kind: 'canceled' }))
            return new Promise<ImportUploadResult>((resolve) => {
                finish = resolve
            })
        })
        api.remove.mockResolvedValue('deleted')
        const store = useImportsStore()
        void store.upload([new File(['x'], 'running.flac')])
        await nextTick()

        const result = await store.remove('running')

        expect(signal?.aborted).toBe(true)
        expect(api.remove).toHaveBeenCalledWith('running')
        expect(result).toBe('deleted')
        expect(store.items).toEqual([])
        expect(store.sending).toBeNull()
    })

    it('keeps an import the server still processes', async () => {
        api.list.mockResolvedValue({ items: [item('busy')], total: 1, offset: 0, limit: 50 })
        api.remove.mockResolvedValue('inProgress')
        const store = useImportsStore()
        await store.load()

        expect(await store.remove('busy')).toBe('inProgress')
        expect(store.items.map((entry) => entry.id)).toEqual(['busy'])
    })

    it('forgets everything when another profile signs in', async () => {
        api.list.mockResolvedValue({ items: [item('a')], total: 1, offset: 0, limit: 50 })
        const store = useImportsStore()
        await store.load()

        signIn('User', 'other-token')
        await nextTick()

        expect(store.items).toEqual([])
        expect(store.status).toBe('idle')
    })
})
