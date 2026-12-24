import { describe, expect, it } from 'vitest'
import { mount } from '@vue/test-utils'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { Import } from '@/api/generated/schema'
import ImportList from '../ImportList.vue'
import { createWaveMpI18n } from '@/i18n'
import { createRoutes } from '@/router/routes'

function item(id: string, changes: Partial<Import> = {}): Import {
    return {
        id,
        origin: 'Upload',
        fileName: `${id}.flac`,
        kind: 'Audio',
        sizeBytes: 2_000_000,
        receivedBytes: 2_000_000,
        status: 'Imported',
        createdAt: '2026-12-17T10:00:00Z',
        updatedAt: '2026-12-17T10:00:00Z',
        ...changes,
    }
}

function mountList(items: Import[], props: Record<string, unknown> = {}) {
    const router = createRouter({ history: createMemoryHistory(), routes: createRoutes() })
    return mount(ImportList, {
        props: { items, ...props },
        global: { plugins: [router, createWaveMpI18n('en')] },
    })
}

describe('ImportList', () => {
    it('shows the state of every import with its parts', () => {
        const wrapper = mountList([
            item('upload', { status: 'Uploading', receivedBytes: 500_000, kind: 'Video' }),
            item('running', { status: 'Processing', stage: 'Moving' }),
            item('done', {
                targetPath: 'Band/Album/01 Song.flac',
                trackId: 'track-1',
                duplicateTrackId: 'track-0',
                lookup: { status: 'Matched', score: 91 },
            }),
            item('drm', { status: 'Rejected', errorCode: 'protected' }),
        ])

        const rows = wrapper.findAll('[data-part="media-import-item"]')
        expect(rows.map((row) => row.attributes('data-state'))).toEqual([
            'uploading',
            'processing',
            'imported',
            'rejected',
        ])
        expect(rows[0]!.attributes('data-kind')).toBe('video')
        const progress = rows[0]!.get('[data-part="progress"]')
        expect(progress.attributes('aria-valuenow')).toBe('25')
        expect(progress.attributes('aria-valuetext')).toBe('500 kB of 2 MB')
        expect(rows[1]!.get('[data-item="stage"]').text()).toBe('Moving into the library')
        expect(rows[1]!.get('[data-part="progress"]').attributes('data-state')).toBe(
            'indeterminate',
        )
        expect(rows[2]!.get('[data-part="media-import-path"]').text()).toBe(
            'Band/Album/01 Song.flac',
        )
        expect(rows[2]!.get('[data-part="badge"][data-state="duplicate"]').text()).toBe(
            'Possible duplicate',
        )
        expect(rows[2]!.get('[data-item="lookup"]').text()).toBe('Match found online (91 %)')
        expect(rows[2]!.get('[data-item="open-track"]').attributes('href')).toBe(
            '/library/tracks/track-1',
        )
        expect(rows[3]!.get('[data-item="error"]').text()).toBe('The file is copy-protected (DRM).')
        expect(rows[3]!.find('[data-item="open-track"]').exists()).toBe(false)
    })

    it('shows where a file of the import folder came from and where it went', () => {
        const wrapper = mountList([
            item('dropped', {
                origin: 'Folder',
                originPath: 'Drop/dropped.flac',
                status: 'Rejected',
                errorCode: 'duplicate',
                failedPath: '_failed/Drop/dropped.flac',
            }),
            item('uploaded'),
        ])

        const rows = wrapper.findAll('[data-part="media-import-item"]')
        expect(rows.map((row) => row.attributes('data-origin'))).toEqual(['folder', 'upload'])
        expect(rows[0]!.get('[data-item="origin"]').text()).toBe(
            'From the import folder: Drop/dropped.flac',
        )
        expect(rows[0]!.get('[data-item="error"]').text()).toBe(
            'The song is already in the library; the import folder skips duplicates.',
        )
        expect(rows[0]!.get('[data-item="failed-path"]').text()).toBe(
            'Moved to _failed/Drop/dropped.flac',
        )
        expect(rows[1]!.find('[data-item="origin"]').exists()).toBe(false)
        expect(rows[1]!.find('[data-item="failed-path"]').exists()).toBe(false)
    })

    it('names a track of a ripped audio CD by its origin', () => {
        const wrapper = mountList([item('ripped', { origin: 'Cd', fileName: '01 First.flac' })])

        const row = wrapper.get('[data-part="media-import-item"]')
        expect(row.attributes('data-origin')).toBe('cd')
        expect(row.get('[data-item="origin"]').text()).toBe('From an audio CD')
    })

    it('offers to remove finished imports and to cancel uploads, not while the server works', async () => {
        const upload = item('upload', { status: 'Uploading', receivedBytes: 0 })
        const wrapper = mountList([upload, item('queued', { status: 'Queued' }), item('done')], {
            stopped: new Set(['upload']),
        })

        const buttons = wrapper.findAll('[data-item="remove-import"]')
        expect(buttons.map((button) => button.attributes('aria-label') ?? button.text())).toEqual([
            expect.stringContaining('Cancel the upload of upload.flac'),
            expect.stringContaining('Remove queued.flac'),
            expect.stringContaining('Remove done.flac'),
        ])
        expect(buttons.map((button) => button.attributes('disabled') !== undefined)).toEqual([
            false,
            true,
            false,
        ])
        expect(wrapper.get('[data-part="media-import-item"]').attributes('data-state')).toBe(
            'uploading stopped',
        )
        await buttons[0]!.trigger('click')

        expect(wrapper.emitted('remove')).toEqual([[upload]])
    })

    it('marks the import that is being removed', () => {
        const wrapper = mountList([item('done')], { busy: 'done' })

        expect(wrapper.get('[data-part="media-import-item"]').attributes('data-state')).toBe(
            'imported busy',
        )
        expect(wrapper.get('[data-item="remove-import"]').attributes('disabled')).toBeDefined()
    })
})
