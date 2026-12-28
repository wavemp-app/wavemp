// Presentation of "Search on ...": what a menu searches (a song, an album or a wanted song), the
// names of the services and the ids of their menu entries. The server builds the addresses and
// decides which services are shown in which order; the app only shows them.

import type { SearchLink, SearchService, SearchServiceEntry } from '@/api/generated/schema'
import type { FieldError } from '@/api/problems'

/** What the search pages are loaded for. */
export interface SearchSubject {
    readonly kind: 'track' | 'album' | 'wanted-track'
    readonly id: string
}

/** The search pages of the subject of an open menu. */
export type SearchLinksState =
    | { readonly status: 'loading' }
    | { readonly status: 'error' }
    | { readonly status: 'ready'; readonly links: readonly SearchLink[] }

export function searchSubjectKey(subject: SearchSubject): string {
    return `${subject.kind}:${subject.id}`
}

/** Stable tokens of the default services, for data-item; own services count up (custom-1, ...). */
const serviceTokens: Readonly<Record<Exclude<SearchService, 'Custom'>, string>> = {
    YouTube: 'youtube',
    YouTubeMusic: 'youtube-music',
    AppleMusic: 'apple-music',
    AmazonMusic: 'amazon-music',
    Spotify: 'spotify',
    Deezer: 'deezer',
    Tidal: 'tidal',
    Qobuz: 'qobuz',
    Bandcamp: 'bandcamp',
    MusicBrainz: 'musicbrainz',
    Discogs: 'discogs',
}

/**
 * The token of each entry of a list of services or links, in its order: the token of a default
 * service, custom-1, custom-2 and so on for the own services.
 */
export function serviceTokensOf(
    entries: readonly Pick<SearchServiceEntry | SearchLink, 'service'>[],
): string[] {
    let custom = 0
    return entries.map((entry) =>
        entry.service === 'Custom' ? `custom-${++custom}` : serviceTokens[entry.service],
    )
}

/** The keys of the names of the default services in the messages (camelCase). */
const serviceKeys: Readonly<Record<Exclude<SearchService, 'Custom'>, string>> = {
    YouTube: 'youTube',
    YouTubeMusic: 'youTubeMusic',
    AppleMusic: 'appleMusic',
    AmazonMusic: 'amazonMusic',
    Spotify: 'spotify',
    Deezer: 'deezer',
    Tidal: 'tidal',
    Qobuz: 'qobuz',
    Bandcamp: 'bandcamp',
    MusicBrainz: 'musicBrainz',
    Discogs: 'discogs',
}

/**
 * The label of a service as i18n key with its parameters: the name of a default service (a brand
 * name, the same in every language) or the name the admin gave an own service.
 */
export function serviceLabelOf(entry: Pick<SearchServiceEntry | SearchLink, 'service' | 'name'>): {
    key: string
    params?: Readonly<Record<string, string>>
} {
    return entry.service === 'Custom'
        ? { key: 'searchServices.customName', params: { name: entry.name ?? '' } }
        : { key: `searchServices.names.${serviceKeys[entry.service]}` }
}

/** A service in the form of the settings, before it is saved. */
export interface SearchServiceRow {
    /** Local key of the row, so moved rows keep their fields. */
    readonly key: number
    service: SearchService
    name: string
    urlTemplate: string
    shown: boolean
}

/** The fields of an entry of the settings that the server names in its validation errors. */
export type SearchServiceField = 'service' | 'name' | 'urlTemplate'

/** The validation errors of the settings by entry (services[i].field) and of the list itself. */
export interface SearchServiceErrors {
    readonly list: readonly FieldError[]
    readonly entries: ReadonlyMap<number, Partial<Record<SearchServiceField, FieldError>>>
}

const entryField = /^services\[(\d+)\](?:\.(service|name|urlTemplate))?$/

/**
 * Sorts the validation errors of UpdateSearchServiceSettings to the entries they name (the first
 * error of each field); an error of an entry as a whole counts for its service.
 */
export function searchServiceErrorsOf(errors: readonly FieldError[]): SearchServiceErrors {
    const list: FieldError[] = []
    const entries = new Map<number, Partial<Record<SearchServiceField, FieldError>>>()
    for (const error of errors) {
        const match = entryField.exec(error.field)
        if (!match) {
            if (error.field === 'services') {
                list.push(error)
            }
            continue
        }

        const index = Number(match[1])
        const field = (match[2] ?? 'service') as SearchServiceField
        const fields = entries.get(index) ?? {}
        fields[field] ??= error
        entries.set(index, fields)
    }

    return { list, entries }
}
