import { describe, expect, it } from 'vitest'
import {
    searchServiceErrorsOf,
    searchSubjectKey,
    serviceLabelOf,
    serviceTokensOf,
} from '../presentation'

describe('search on services', () => {
    it('gives the default services stable tokens and counts the own ones', () => {
        expect(
            serviceTokensOf([
                { service: 'YouTubeMusic' },
                { service: 'Custom' },
                { service: 'MusicBrainz' },
                { service: 'Custom' },
            ]),
        ).toEqual(['youtube-music', 'custom-1', 'musicbrainz', 'custom-2'])
    })

    it('labels a default service by its key and an own service by its name', () => {
        expect(serviceLabelOf({ service: 'Tidal', name: null })).toEqual({
            key: 'searchServices.names.tidal',
        })
        expect(serviceLabelOf({ service: 'Custom', name: 'Shop' })).toEqual({
            key: 'searchServices.customName',
            params: { name: 'Shop' },
        })
    })

    it('keys a subject by its kind and id', () => {
        expect(searchSubjectKey({ kind: 'wanted-track', id: 'a' })).toBe('wanted-track:a')
    })

    it('sorts the validation errors to their entries', () => {
        const errors = searchServiceErrorsOf([
            { field: 'services[1].urlTemplate', code: 'invalid_format' },
            { field: 'services[1].urlTemplate', code: 'max_length', max: 2048 },
            { field: 'services[3]', code: 'required' },
            { field: 'services[4].service', code: 'duplicate' },
            { field: 'services', code: 'max_items', max: 20 },
            { field: 'other', code: 'required' },
        ])

        expect(errors.list).toEqual([{ field: 'services', code: 'max_items', max: 20 }])
        expect([...errors.entries]).toEqual([
            [1, { urlTemplate: { field: 'services[1].urlTemplate', code: 'invalid_format' } }],
            [3, { service: { field: 'services[3]', code: 'required' } }],
            [4, { service: { field: 'services[4].service', code: 'duplicate' } }],
        ])
    })
})
