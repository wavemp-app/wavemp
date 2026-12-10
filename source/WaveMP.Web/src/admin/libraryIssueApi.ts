// Requests of the library check (admins only): the problems it found, their numbers per type, the
// job that finds them and its manual start. The only place of the web app that calls these
// endpoints, so components and tests can replace it as a whole (vi.mock('@/admin/libraryIssueApi')).

import { apiClient, type QueryOf } from '@/api/client'
import type { Job, LibraryIssuePage, LibraryIssueSummary } from '@/api/generated/schema'

export type LibraryIssueQuery = QueryOf<'ListLibraryIssues'>

const libraryCheck = { params: { path: { id: 'library-check' } } } as const

/** One page of the problems of the library, filtered, searched and sorted. */
export async function listLibraryIssues(
    query: LibraryIssueQuery,
): Promise<LibraryIssuePage | undefined> {
    return (await apiClient.GET('/api/v1/library/issues', { params: { query } })).data
}

/** The number of problems per type and when the check ran last. */
export async function getLibraryIssueSummary(): Promise<LibraryIssueSummary | undefined> {
    return (await apiClient.GET('/api/v1/library/issues/summary')).data
}

/** The job of the library check with its state and last run. */
export async function getLibraryCheckJob(): Promise<Job | undefined> {
    return (await apiClient.GET('/api/v1/jobs/{id}', libraryCheck)).data
}

/** Starts the library check now; it runs in the background. */
export async function startLibraryCheck(): Promise<void> {
    await apiClient.POST('/api/v1/jobs/{id}/runs', libraryCheck)
}
