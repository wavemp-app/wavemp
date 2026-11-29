import { readFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import {
    AnonymousAuthenticationProvider,
    type Parsable,
    type ParsableFactory,
} from '@microsoft/kiota-abstractions'
import { JsonParseNodeFactory } from '@microsoft/kiota-serialization-json'
import { createRequestAdapter, NullKeepingParseNodeFactoryRegistry } from '../adapter'
import { NullKeepingJsonParseNodeFactory } from '../json'
import { createApiClient } from '../client'
import * as models from '../generated/models'

const baseUrl = 'http://127.0.0.1:5080'

// Answers of the API as its JSON serializer writes them: every member of a DTO is present, a
// missing value is null (checked by ListJobs_JobThatHasNotRun_SendsTheLastRunAsJsonNull and
// ListProfiles_ProfileWithoutAvatar_SendsTheAvatarAsJsonNull of WaveMP.Service.Tests).
const answers: Record<string, unknown> = {
    '/api/v1/jobs': {
        items: [
            {
                id: 'lyrics-download',
                state: 'Idle',
                intervalMinutes: null,
                dailyAt: null,
                timeZone: null,
                nextRunAt: null,
                lastRun: null,
            },
            {
                id: 'database-backup',
                state: 'Idle',
                intervalMinutes: null,
                dailyAt: '03:00',
                timeZone: 'Europe/Berlin',
                nextRunAt: '2026-11-30T02:00:00+00:00',
                lastRun: {
                    id: '7a1c3f2e-0000-4000-8000-000000000001',
                    jobId: 'database-backup',
                    trigger: 'Schedule',
                    status: 'Succeeded',
                    queuedAt: '2026-11-29T02:00:00+00:00',
                    startedAt: '2026-11-29T02:00:01+00:00',
                    finishedAt: '2026-11-29T02:00:03+00:00',
                    durationMilliseconds: 2000,
                    errorCode: null,
                },
            },
        ],
        offset: 0,
        limit: 50,
        total: 2,
    },
    '/api/v1/tracks/6f9c4d1e-0000-4000-8000-000000000001': {
        id: '6f9c4d1e-0000-4000-8000-000000000001',
        title: 'Loose Song',
        artist: null,
        artists: [],
        album: null,
        trackNumber: null,
        discNumber: null,
        year: null,
        genre: null,
        durationMilliseconds: 60000,
        hasAudio: true,
        hasVideo: false,
        hasCover: false,
        firstSeenAt: '2026-11-20T08:30:00+00:00',
        isFavorite: false,
        rating: 0,
    },
    '/api/v1/tracks/6f9c4d1e-0000-4000-8000-000000000001/song-segments': {
        trackId: '6f9c4d1e-0000-4000-8000-000000000001',
        audio: {
            fileId: '6f9c4d1e-0000-4000-8000-000000000003',
            durationMilliseconds: 60000,
            status: null,
            pending: false,
            analyzedAt: null,
            loudnessLufs: null,
            detected: { startMilliseconds: 0, endMilliseconds: 60000 },
            manualStartMilliseconds: null,
            manualEndMilliseconds: null,
            effective: { startMilliseconds: 0, endMilliseconds: 60000 },
        },
        video: null,
    },
    '/api/v1/profiles': {
        items: [
            {
                id: '00000000-0000-0000-0000-000000000001',
                name: 'Admin',
                initials: 'A',
                color: '#1e88e5',
                role: 'Admin',
                isBuiltIn: true,
                hasPin: false,
                avatar: null,
            },
            {
                id: '6f9c4d1e-0000-4000-8000-000000000004',
                name: 'Lena',
                initials: 'L',
                color: '#43a047',
                role: 'User',
                isBuiltIn: false,
                hasPin: false,
                avatar: { version: 'v1', presetId: null },
            },
        ],
        offset: 0,
        limit: 50,
        total: 2,
    },
    '/api/v1/me/favorites': {
        items: [
            {
                type: 'Track',
                itemId: '6f9c4d1e-0000-4000-8000-000000000005',
                addedAt: '2026-11-21T10:00:00+00:00',
                track: {
                    id: '6f9c4d1e-0000-4000-8000-000000000005',
                    title: 'Single',
                    artist: { id: '6f9c4d1e-0000-4000-8000-000000000006', name: 'Band' },
                    artists: [{ id: '6f9c4d1e-0000-4000-8000-000000000006', name: 'Band' }],
                    album: {
                        id: '6f9c4d1e-0000-4000-8000-000000000007',
                        title: 'Album',
                        artist: null,
                        artists: [],
                        isCompilation: false,
                    },
                    trackNumber: 1,
                    discNumber: null,
                    year: 2026,
                    genre: null,
                    durationMilliseconds: 1000,
                    hasAudio: true,
                    hasVideo: false,
                    hasCover: true,
                    firstSeenAt: '2026-11-20T08:30:00+00:00',
                    isFavorite: true,
                    rating: 0,
                },
                album: null,
                artist: null,
            },
        ],
        offset: 0,
        limit: 50,
        total: 1,
    },
}

/** Answers a request of the generated client with the JSON the API sends for its path. */
function answer(input: RequestInfo | URL): Response {
    const path = new URL(String(input instanceof Request ? input.url : input)).pathname
    const body = answers[path]
    return body === undefined
        ? new Response(null, { status: 404 })
        : new Response(JSON.stringify(body), {
              status: 200,
              headers: { 'Content-Type': 'application/json; charset=utf-8' },
          })
}

describe('generated client', () => {
    beforeEach(() => {
        vi.stubGlobal(
            'fetch',
            vi.fn(async (input: RequestInfo | URL) => answer(input)),
        )
    })

    afterEach(() => {
        vi.unstubAllGlobals()
    })

    it('keeps a null object of the API null', async () => {
        const client = createApiClient(baseUrl)

        const jobs = await client.api.v1.jobs.get()

        const [notRun, backup] = jobs?.items ?? []
        expect(notRun?.lastRun).toBeNull()
        expect(backup?.lastRun?.status).toBe('Succeeded')
        expect(backup?.lastRun?.queuedAt).toBeInstanceOf(Date)
    })

    it('keeps null objects null in songs, profiles, favorites and song segments', async () => {
        const client = createApiClient(baseUrl)
        const id = '6f9c4d1e-0000-4000-8000-000000000001'

        const track = await client.api.v1.tracks.byId(id).get()
        const segments = await client.api.v1.tracks.byId(id).songSegments.get()
        const profiles = await client.api.v1.profiles.get()
        const favorites = await client.api.v1.me.favorites.get()

        expect(track?.album).toBeNull()
        expect(track?.artist).toBeNull()
        expect(track?.artists).toEqual([])
        expect(segments?.video).toBeNull()
        expect(segments?.audio?.effective?.endMilliseconds).toBe(60000)
        expect(profiles?.items?.map((profile) => profile.avatar)).toEqual([
            null,
            { version: 'v1', presetId: undefined },
        ])
        const [favorite] = favorites?.items ?? []
        expect(favorite?.album).toBeNull()
        expect(favorite?.artist).toBeNull()
        expect(favorite?.track?.album?.title).toBe('Album')
        expect(favorite?.track?.album?.artist).toBeNull()
        expect(favorite?.track?.artist?.name).toBe('Band')
    })

    it('reads primitive values, enums and dates as before', async () => {
        const client = createApiClient(baseUrl)

        const track = await client.api.v1.tracks.byId('6f9c4d1e-0000-4000-8000-000000000001').get()

        expect(track?.title).toBe('Loose Song')
        expect(track?.firstSeenAt?.toISOString()).toBe('2026-11-20T08:30:00.000Z')
        expect(track?.hasAudio).toBe(true)
        expect(track?.rating).toBe(0)
        // A null of a primitive member stays missing, as with the deserializer of Kiota.
        expect(track?.year).toBeUndefined()
        expect(track?.genre).toBeUndefined()
    })
})

/** A deserializer of another content type. */
class TextFactory extends JsonParseNodeFactory {
    override getValidContentType(): string {
        return 'text/plain'
    }
}

describe('NullKeepingParseNodeFactoryRegistry', () => {
    it('puts the null-keeping JSON deserializer in place of the one of Kiota', () => {
        const registry = new NullKeepingParseNodeFactoryRegistry()

        // The generated client registers the deserializers of Kiota again when it is created.
        registry.registerDefaultDeserializer(JsonParseNodeFactory, undefined as never)
        registry.registerDefaultDeserializer(TextFactory, undefined as never)

        const factories = registry.contentTypeAssociatedFactories
        expect(factories.get('application/json')).toBeInstanceOf(NullKeepingJsonParseNodeFactory)
        expect(factories.get('text/plain')).toBeInstanceOf(TextFactory)
    })

    it('reads JSON only', () => {
        const content = new TextEncoder().encode('null').buffer as ArrayBuffer
        const factory = new NullKeepingJsonParseNodeFactory()

        expect(() => factory.getRootParseNode('text/plain', content)).toThrow()
        expect(
            factory
                .getRootParseNode('application/json; charset=utf-8', content)
                .getObjectValue(models.createJobFromDiscriminatorValue),
        ).toBeNull()
    })
})

interface OpenApiProperty {
    readonly oneOf?: readonly { readonly type?: string; readonly $ref?: string }[]
}

interface OpenApiSchema {
    readonly enum?: readonly unknown[]
    readonly properties?: Record<string, OpenApiProperty>
}

/** Every member of the OpenAPI document that is either null or an object of another schema. */
function nullableObjectMembers(): { schema: string; member: string }[] {
    // Not new URL(..., import.meta.url): Vite rewrites that pattern into an asset URL.
    const file = path.resolve(
        path.dirname(fileURLToPath(import.meta.url)),
        '../../../../WaveMP.Service/openapi.json',
    )
    const document = JSON.parse(readFileSync(file, 'utf8')) as {
        components: { schemas: Record<string, OpenApiSchema> }
    }
    const schemas = document.components.schemas

    return Object.entries(schemas).flatMap(([schema, definition]) =>
        Object.entries(definition.properties ?? {}).flatMap(([member, property]) => {
            const variants = property.oneOf ?? []
            const target = variants
                .find((variant) => variant.$ref)
                ?.$ref?.split('/')
                .pop()
            const nullable = variants.some((variant) => variant.type === 'null')
            return nullable && target && !schemas[target]?.enum ? [{ schema, member }] : []
        }),
    )
}

/** A model as the generated client reads it from the JSON of an answer. */
function decode(schema: string, json: unknown): Record<string, unknown> {
    const factory = (models as Record<string, unknown>)[`create${schema}FromDiscriminatorValue`]
    expect(factory, `factory of ${schema}`).toBeTypeOf('function')
    const content = new TextEncoder().encode(JSON.stringify(json))
    return createRequestAdapter(new AnonymousAuthenticationProvider())
        .getParseNodeFactory()
        .getRootParseNode('application/json', content.buffer as ArrayBuffer)
        .getObjectValue(factory as ParsableFactory<Parsable>) as Record<string, unknown>
}

describe('nullable objects of the OpenAPI document', () => {
    const members = nullableObjectMembers()

    it('are found in the document', () => {
        expect(members.length).toBeGreaterThanOrEqual(40)
        expect(members).toContainEqual({ schema: 'Job', member: 'lastRun' })
        expect(members).toContainEqual({ schema: 'Track', member: 'album' })
    })

    it.each(members)('keeps $member of $schema null', ({ schema, member }) => {
        expect(decode(schema, { [member]: null })[member]).toBeNull()
        expect(decode(schema, { [member]: {} })[member]).toEqual(expect.any(Object))
        expect(decode(schema, {})[member]).toBeUndefined()
    })
})
