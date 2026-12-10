import { describe, expect, it } from 'vitest'
import {
    smartPlaylistFieldValues,
    smartPlaylistMatchValues,
    smartPlaylistTemplateIdValues,
    smartPlaylistTrackSortValues,
    sortDirectionValues,
    type SaveSmartPlaylist,
    type SmartPlaylist,
    type SmartPlaylistField,
    type SmartPlaylistRule,
} from '@/api/generated/schema'
import de from '@/locales/de.json'
import en from '@/locales/en.json'
import { convertFailureKey } from '../presentation'
import {
    canReference,
    draftOf,
    emptyDraft,
    formatDurationValue,
    kindOf,
    maxLimit,
    messageKey,
    newRule,
    operatorsOf,
    parseDuration,
    parseLimit,
    parseValue,
    referenceOf,
    ruleErrorOf,
    ruleProblems,
    ruleTextMaxLength,
    smartFields,
    smartSorts,
    summaryOf,
    toRuleDraft,
    toSave,
    toSaveRule,
    valuesOf,
    withField,
    type RuleDraft,
} from '../smartRules'
import { fixture } from '@/api/__tests__/fixtures'

function rule(field: SmartPlaylistField, change: Partial<RuleDraft> = {}): RuleDraft {
    return { ...newRule(field), ...change }
}

/** Whether a dotted message key leads to a text in a message file. */
function hasMessage(messages: unknown, key: string): boolean {
    let current: unknown = messages
    for (const segment of key.split('.')) {
        if (typeof current !== 'object' || current === null || !(segment in current)) {
            return false
        }
        current = (current as Record<string, unknown>)[segment]
    }
    // The build compiles the messages, so a text is no string here.
    return current !== undefined
}

describe('fields and operators', () => {
    it('offers every field of the API', () => {
        expect([...smartFields].sort()).toEqual([...smartPlaylistFieldValues].sort())
        expect([...smartSorts].sort()).toEqual([...smartPlaylistTrackSortValues].sort())
    })

    it('groups the fields by kind', () => {
        expect(kindOf('Genre')).toBe('text')
        expect(kindOf('Year')).toBe('number')
        expect(kindOf('Rating')).toBe('number')
        expect(kindOf('PlayCount')).toBe('number')
        expect(kindOf('Duration')).toBe('duration')
        expect(kindOf('LastPlayed')).toBe('days')
        expect(kindOf('DateAdded')).toBe('days')
        expect(kindOf('Favorite')).toBe('flag')
        expect(kindOf('HasVideo')).toBe('flag')
    })

    it('offers only the operators that fit a field', () => {
        expect(operatorsOf('Artist')).toContain('Contains')
        expect(operatorsOf('Year')).toContain('Between')
        expect(operatorsOf('DateAdded')).toEqual(['InLast', 'NotInLast'])
        expect(operatorsOf('Favorite')).toEqual(['IsTrue', 'IsFalse'])
    })

    it('knows which values an operator needs', () => {
        expect(valuesOf(rule('Album'))).toBe('text')
        expect(valuesOf(rule('Year'))).toBe('number')
        expect(
            valuesOf(
                rule('Year', {
                    operator: 'Between',
                }),
            ),
        ).toBe('range')
        expect(valuesOf(rule('HasAudio'))).toBe('none')
    })
})

describe('newRule and withField', () => {
    it('starts with the first operator and a sensible value', () => {
        expect(newRule('Rating')).toMatchObject({
            operator: 'Is',
            number: '4',
        })
        expect(newRule('LastPlayed')).toMatchObject({
            operator: 'InLast',
            number: '30',
        })
        expect(newRule().field).toBe('Artist')
        expect(newRule().key).not.toBe(newRule().key)
    })

    it('keeps operator and values while the kind stays the same', () => {
        const artist = rule('Artist', {
            operator: 'IsNot',
            text: 'Alpha',
        })

        expect(withField(artist, 'Album')).toEqual({
            ...artist,
            field: 'Album',
        })
    })

    it('resets operator and values for another kind', () => {
        const artist = rule('Artist', {
            operator: 'Contains',
            text: 'Alpha',
        })

        const changed = withField(artist, 'DateAdded')
        expect(changed).toMatchObject({
            key: artist.key,
            operator: 'InLast',
            text: '',
            number: '30',
        })
    })

    it('starts the rating with its own default', () => {
        const year = rule('Year', { number: '1999' })

        expect(withField(year, 'Rating').number).toBe('4')
    })
})

describe('values', () => {
    it('reads durations as minutes and seconds or as seconds', () => {
        expect(parseDuration('3:30')).toBe(210)
        expect(parseDuration(' 210 ')).toBe(210)
        expect(parseDuration('0:05')).toBe(5)
        expect(parseDuration('3:75')).toBeUndefined()
        expect(parseDuration('three')).toBeUndefined()
        expect(parseDuration('')).toBeUndefined()
        expect(formatDurationValue(210)).toBe('3:30')
        expect(formatDurationValue(5)).toBe('0:05')
    })

    it('reads whole numbers only', () => {
        expect(parseValue('Year', '1999')).toBe(1999)
        expect(parseValue('Year', '19.5')).toBeUndefined()
        expect(parseValue('Year', '-1')).toBeUndefined()
        expect(parseValue('Duration', '1:00')).toBe(60)
    })

    it('reads the limit between 1 and the maximum', () => {
        expect(parseLimit('25')).toBe(25)
        expect(parseLimit('0')).toBeUndefined()
        expect(parseLimit(String(maxLimit + 1))).toBeUndefined()
        expect(parseLimit('ten')).toBeUndefined()
    })
})

describe('ruleProblems', () => {
    it('needs a text for text fields, and not too long a one', () => {
        expect(ruleProblems(rule('Genre', { text: '  ' }))).toEqual([
            { part: 'text', code: 'required' },
        ])
        expect(
            ruleProblems(
                rule('Genre', {
                    text: 'x'.repeat(ruleTextMaxLength + 1),
                }),
            ),
        ).toEqual([{ part: 'text', code: 'max_length', max: ruleTextMaxLength }])
        expect(ruleProblems(rule('Genre', { text: 'Rock' }))).toEqual([])
    })

    it('checks numbers against the range of the field', () => {
        expect(ruleProblems(rule('Rating', { number: '6' }))).toEqual([
            { part: 'number', code: 'out_of_range', min: 0, max: 5 },
        ])
        expect(ruleProblems(rule('DateAdded', { number: '0' }))).toEqual([
            { part: 'number', code: 'out_of_range', min: 1, max: 36_500 },
        ])
        expect(ruleProblems(rule('Year', { number: 'abc' }))).toEqual([
            { part: 'number', code: 'invalid_format' },
        ])
        expect(ruleProblems(rule('Year', { number: '' }))).toEqual([
            { part: 'number', code: 'required' },
        ])
    })

    it('needs the end of a range at or after its start', () => {
        const between = { operator: 'Between' as const }

        expect(ruleProblems(rule('Year', { ...between, number: '1990', numberTo: '' }))).toEqual([
            { part: 'numberTo', code: 'required' },
        ])
        expect(
            ruleProblems(
                rule('Year', {
                    ...between,
                    number: '1990',
                    numberTo: '1980',
                }),
            ),
        ).toEqual([{ part: 'numberTo', code: 'out_of_range', min: 1990, max: 9999 }])
        expect(
            ruleProblems(
                rule('Duration', {
                    ...between,
                    number: '3:00',
                    numberTo: '5:00',
                }),
            ),
        ).toEqual([])
    })

    it('needs no value for yes/no fields', () => {
        expect(ruleProblems(rule('Favorite'))).toEqual([])
    })
})

describe('conversion from and to the API', () => {
    it('sends only the values the operator needs', () => {
        expect(toSaveRule(rule('Genre', { text: ' Rock ', number: '3' }))).toEqual({
            field: 'Genre',
            operator: 'Contains',
            text: 'Rock',
        })
        expect(
            toSaveRule(
                rule('Duration', {
                    operator: 'Between',
                    number: '3:00',
                    numberTo: '330',
                }),
            ),
        ).toEqual({
            field: 'Duration',
            operator: 'Between',
            number: 180,
            numberTo: 330,
        })
        expect(toSaveRule(rule('HasVideo', { text: 'x', number: '1' }))).toEqual({
            field: 'HasVideo',
            operator: 'IsTrue',
        })
    })

    it('shows stored values the way they are typed', () => {
        expect(
            toRuleDraft({
                field: 'Duration',
                operator: 'AtLeast',
                number: 210,
            }),
        ).toMatchObject({ number: '3:30', numberTo: '', text: '' })
        expect(toRuleDraft(fixture({ field: 'Year' }))).toBeUndefined()
    })

    it('starts a new smart playlist with one rule, all songs by artist', () => {
        const draft = emptyDraft()

        expect(draft.rules).toHaveLength(1)
        expect(toSave({ ...draft, name: ' Mix ', rules: [] })).toEqual({
            name: 'Mix',
            match: 'All',
            rules: [],
            sort: 'Artist',
            direction: 'Asc',
            limit: null,
        })
    })

    it('edits a stored smart playlist or a template and saves it unchanged', () => {
        const stored = {
            name: 'Top',
            match: 'Any',
            rules: [
                {
                    field: 'PlayCount',
                    operator: 'AtLeast',
                    number: 1,
                },
            ],
            sort: 'PlayCount',
            direction: 'Desc',
            limit: 50,
        } satisfies SaveSmartPlaylist

        const draft = draftOf(fixture<SmartPlaylist>(stored))
        expect(draft).toMatchObject({ name: 'Top', limited: true, limit: '50' })
        expect(toSave(draft)).toEqual(stored)
        expect(draftOf(fixture<SmartPlaylist>({ ...stored, limit: null }), 'Named').limited).toBe(
            false,
        )
        expect(draftOf(fixture<SmartPlaylist>({ ...stored, limit: null }), 'Named').name).toBe(
            'Named',
        )
    })

    it('sends no limit while the limit is off', () => {
        expect(toSave({ ...emptyDraft(), limited: false, limit: '10' }).limit).toBeNull()
        expect(toSave({ ...emptyDraft(), limited: true, limit: '10' }).limit).toBe(10)
    })

    it('finds the rule of an error field of the server', () => {
        expect(ruleErrorOf('rules[2].numberTo')).toEqual({ index: 2, part: 'numberTo' })
        expect(ruleErrorOf('rules[0].text')).toEqual({ index: 0, part: 'text' })
        expect(ruleErrorOf('name')).toBeUndefined()
    })
})

describe('links to the library', () => {
    const linkedId = '01990000-0000-7000-8000-000000000001'

    it('links only "is" and "is not" of artists, albums and genres', () => {
        const is = 'Is'
        expect(canReference({ field: 'Artist', operator: is })).toBe(true)
        expect(
            canReference({
                field: 'Genre',
                operator: 'IsNot',
            }),
        ).toBe(true)
        expect(
            canReference({
                field: 'Album',
                operator: 'Contains',
            }),
        ).toBe(false)
        expect(canReference({ field: 'Year', operator: is })).toBe(false)
    })

    it('marks stored rules the server could not link', () => {
        const stored: SmartPlaylistRule = {
            field: 'Artist',
            operator: 'Is',
            text: 'K.Flay',
        }

        expect(referenceOf(toRuleDraft(stored)!)).toBe('unlinked')
        expect(referenceOf(toRuleDraft({ ...stored, referenceId: linkedId })!)).toBe('linked')
        expect(referenceOf(toRuleDraft({ ...stored, operator: 'Contains' })!)).toBeUndefined()
        expect(referenceOf(newRule('Artist'))).toBeUndefined()
        expect(summaryOf(stored)?.reference).toBe('unlinked')
        expect(summaryOf({ ...stored, referenceId: linkedId })?.reference).toBe('linked')
        expect(summaryOf({ field: 'Rating', operator: stored.operator })?.reference).toBeUndefined()
    })

    it('sends the id of a linked rule back and drops it with another field', () => {
        const linked = rule('Artist', {
            operator: 'Is',
            text: 'K.Flay',
            referenceId: linkedId,
        })

        expect(toSaveRule(linked)).toEqual({
            field: 'Artist',
            operator: 'Is',
            text: 'K.Flay',
            referenceId: linkedId,
        })
        expect(toSaveRule({ ...linked, referenceId: null }).referenceId).toBeUndefined()
        expect(withField(linked, 'Album').referenceId).toBeUndefined()
        expect(toSaveRule({ ...linked, operator: 'Contains' }).referenceId).toBeUndefined()
    })
})

describe('messages', () => {
    it('turns values of the API into message keys', () => {
        expect(messageKey('FourStarsAndMore')).toBe('fourStarsAndMore')
        expect(messageKey('Asc')).toBe('asc')
    })

    it('summarizes a rule in words', () => {
        expect(
            summaryOf({
                field: 'Duration',
                operator: 'Between',
                number: 180,
                numberTo: 300,
            }),
        ).toEqual({
            fieldKey: 'smartPlaylists.fields.duration',
            operatorKey: 'smartPlaylists.summary.between',
            value: '3:00',
            to: '5:00',
        })
        expect(
            summaryOf({
                field: 'Favorite',
                operator: 'IsFalse',
            }),
        ).toMatchObject({ operatorKey: 'smartPlaylists.summary.favorite.isFalse' })
        expect(summaryOf(fixture({ field: 'Genre' }))).toBeUndefined()
    })

    for (const [language, messages] of [
        ['en', en],
        ['de', de],
    ] as const) {
        it(`has every text of the editor and the summary in ${language}`, () => {
            const keys = [
                ...smartPlaylistMatchValues.flatMap((match) => [
                    `smartPlaylists.match.${messageKey(match)}`,
                    `smartPlaylists.summary.match.${messageKey(match)}`,
                ]),
                ...smartPlaylistTemplateIdValues.map(
                    (id) => `smartPlaylists.templates.${messageKey(id)}`,
                ),
                ...smartSorts.map((sort) => `smartPlaylists.sorts.${messageKey(sort)}`),
                ...sortDirectionValues.map(
                    (direction) => `smartPlaylists.direction.${messageKey(direction)}`,
                ),
                ...smartFields.flatMap((field) => [
                    `smartPlaylists.fields.${messageKey(field)}`,
                    ...operatorsOf(field).flatMap((operator) => {
                        const summary = summaryOf({ field, operator })!
                        return [
                            summary.operatorKey,
                            kindOf(field) === 'flag'
                                ? `smartPlaylists.flags.${messageKey(field)}.${messageKey(operator)}`
                                : `smartPlaylists.operators.${messageKey(operator)}`,
                        ]
                    }),
                ]),
                convertFailureKey('playlist.full'),
                convertFailureKey('service.unavailable'),
                convertFailureKey('playlist.smart_not_found'),
                convertFailureKey(undefined),
            ]

            expect(keys.filter((key) => !hasMessage(messages, key))).toEqual([])
        })
    }
})
