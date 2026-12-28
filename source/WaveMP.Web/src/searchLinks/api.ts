// Requests of "Search on ...": the search pages of a song, an album or a wanted song (admins) on
// music and video services, as the server builds them, and the settings of the services (admins).
// The only place of the web app that calls these endpoints, so components and tests can replace it
// as a whole (vi.mock('@/searchLinks/api')).

import { apiClient } from '@/api/client'
import type {
    SearchLinks,
    SearchServiceSettings,
    UpdateSearchServiceSettings,
} from '@/api/generated/schema'
import type { SearchSubject } from './presentation'

const byId = (id: string) => ({ params: { path: { id } } })

/** The search pages of a song, an album or a wanted song, in the order of the settings. */
export async function getSearchLinks(subject: SearchSubject): Promise<SearchLinks | undefined> {
    switch (subject.kind) {
        case 'track':
            return (await apiClient.GET('/api/v1/tracks/{id}/search-links', byId(subject.id))).data
        case 'album':
            return (await apiClient.GET('/api/v1/albums/{id}/search-links', byId(subject.id))).data
        case 'wanted-track':
            return (
                await apiClient.GET('/api/v1/wanted-tracks/{id}/search-links', byId(subject.id))
            ).data
    }
}

export async function getSearchServiceSettings(): Promise<SearchServiceSettings | undefined> {
    return (await apiClient.GET('/api/v1/settings/search-services')).data
}

export async function updateSearchServiceSettings(
    changes: UpdateSearchServiceSettings,
): Promise<SearchServiceSettings | undefined> {
    return (await apiClient.PATCH('/api/v1/settings/search-services', { body: changes })).data
}
