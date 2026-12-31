import { describe, expect, it } from 'vitest'
import type { Import } from '@/api/generated/schema'
import { compareTimes, isOlderImport } from '../order'

function changedAt(updatedAt: string): Import {
    return {
        id: 'a',
        origin: 'Upload',
        userId: 'anna',
        fileName: 'a.flac',
        kind: 'Audio',
        sizeBytes: 10,
        receivedBytes: 10,
        status: 'Queued',
        createdAt: '2026-12-17T10:00:00Z',
        updatedAt,
    }
}

describe('order of the states of an import', () => {
    it('tells times apart within the same millisecond', () => {
        expect(
            compareTimes('2026-12-17T10:00:00.1234561+00:00', '2026-12-17T10:00:00.1234567+00:00'),
        ).toBeLessThan(0)
        expect(
            compareTimes('2026-12-17T10:00:00.1234567+00:00', '2026-12-17T10:00:00.1234561+00:00'),
        ).toBeGreaterThan(0)
    })

    it('compares fractions of different length and times without one', () => {
        expect(
            compareTimes('2026-12-17T10:00:00.5+00:00', '2026-12-17T10:00:00.45+00:00'),
        ).toBeGreaterThan(0)
        expect(
            compareTimes('2026-12-17T10:00:00+00:00', '2026-12-17T10:00:00.0000001+00:00'),
        ).toBeLessThan(0)
        expect(compareTimes('2026-12-17T10:00:00.120+00:00', '2026-12-17T10:00:00.12Z')).toBe(0)
    })

    it('compares times with different offsets by their instant', () => {
        expect(compareTimes('2026-12-17T11:00:00.1+01:00', '2026-12-17T10:00:00.2Z')).toBeLessThan(
            0,
        )
        expect(compareTimes('2026-12-17T09:59:59.9-00:00', '2026-12-17T10:00:00Z')).toBeLessThan(0)
    })

    it('takes times it cannot read as equal', () => {
        expect(compareTimes('', '2026-12-17T10:00:00Z')).toBe(0)
        expect(compareTimes('2026-12-17T10:00:00Z', 'yesterday')).toBe(0)
    })

    it('finds the older of two states of an import', () => {
        const older = changedAt('2026-12-17T10:00:01.1234561+00:00')
        const newer = changedAt('2026-12-17T10:00:01.1234567+00:00')

        expect(isOlderImport(older, newer)).toBe(true)
        expect(isOlderImport(newer, older)).toBe(false)
        expect(isOlderImport(newer, newer)).toBe(false)
    })
})
