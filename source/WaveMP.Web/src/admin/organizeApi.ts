// Requests of the organization of the media files (admins only): the layout template and its
// preview, whether the media folders can be written, the previews of own albums, of the library
// and of undos, applying them, the log and the items of an operation, and the queue of automatic
// organizing. The only place of the web
// app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/admin/organizeApi')).

import { apiClient, type QueryOf } from '@/api/client'
import type {
    AutoOrganizeQueueEntryPage,
    CreateOrganizePreview,
    LayoutTemplatePreview,
    OrganizeAvailability,
    OrganizeItemPage,
    OrganizeOperation,
    OrganizeOperationPage,
    OrganizingSettings,
    PreviewLayoutTemplate,
    UpdateOrganizingSettings,
} from '@/api/generated/schema'

export type OrganizeOperationQuery = QueryOf<'ListOrganizeOperations'>
export type OrganizeItemQuery = QueryOf<'ListOrganizeItems'>
export type AutoOrganizeQueueQuery = QueryOf<'ListAutoOrganizeQueue'>

/** The layout template of the files and whether it lays them out in folders. */
export async function getOrganizingSettings(): Promise<OrganizingSettings | undefined> {
    return (await apiClient.GET('/api/v1/settings/organizing')).data
}

/**
 * Saves the layout template or switches automatic organizing; saving a template moves nothing
 * until an organization is applied.
 */
export async function updateOrganizingSettings(
    changes: UpdateOrganizingSettings,
): Promise<OrganizingSettings | undefined> {
    return (await apiClient.PATCH('/api/v1/settings/organizing', { body: changes })).data
}

/** Where a template would put songs of the library or example songs; nothing is saved. */
export async function previewLayoutTemplate(
    request: PreviewLayoutTemplate,
): Promise<LayoutTemplatePreview | undefined> {
    return (await apiClient.POST('/api/v1/organize/template-preview', { body: request })).data
}

/** Whether each media folder can be organized, and the operation that is queued or running. */
export async function getOrganizeAvailability(): Promise<OrganizeAvailability | undefined> {
    return (await apiClient.GET('/api/v1/organize/availability')).data
}

/** Computes the preview of an own album (at once) or of the library (in the background). */
export async function createOrganizePreview(
    request: CreateOrganizePreview,
): Promise<OrganizeOperation | undefined> {
    return (await apiClient.POST('/api/v1/organize/preview', { body: request })).data
}

/** Computes the preview that undoes an operation of the log. */
export async function createOrganizeUndoPreview(
    id: string,
): Promise<OrganizeOperation | undefined> {
    return (await apiClient.POST('/api/v1/organize/undo/{id}', { params: { path: { id } } })).data
}

/** Moves the files of a preview; the run continues in the background. */
export async function applyOrganizeOperation(
    operationId: string,
    skipConflicts: boolean,
): Promise<OrganizeOperation | undefined> {
    return (
        await apiClient.POST('/api/v1/organize/apply', { body: { operationId, skipConflicts } })
    ).data
}

/** The log: previews, runs and undos, newest first. */
export async function listOrganizeOperations(
    query: OrganizeOperationQuery,
): Promise<OrganizeOperationPage | undefined> {
    return (await apiClient.GET('/api/v1/organize/operations', { params: { query } })).data
}

export async function getOrganizeOperation(id: string): Promise<OrganizeOperation | undefined> {
    return (await apiClient.GET('/api/v1/organize/operations/{id}', { params: { path: { id } } }))
        .data
}

/** The items of an operation in their order: all, or only those with a conflict or warning. */
export async function listOrganizeItems(
    id: string,
    query: OrganizeItemQuery,
): Promise<OrganizeItemPage | undefined> {
    return (
        await apiClient.GET('/api/v1/organize/operations/{id}/items', {
            params: { path: { id }, query },
        })
    ).data
}

/** Stops a queued or running operation after the song it is moving. */
export async function cancelOrganizeOperation(id: string): Promise<OrganizeOperation | undefined> {
    return (
        await apiClient.POST('/api/v1/organize/operations/{id}/cancel', {
            params: { path: { id } },
        })
    ).data
}

/** Throws a preview away that will not be applied. */
export async function discardOrganizeOperation(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/organize/operations/{id}', { params: { path: { id } } })
}

/** The songs waiting for automatic organizing, the next due first, each with why it waits. */
export async function listAutoOrganizeQueue(
    query: AutoOrganizeQueueQuery,
): Promise<AutoOrganizeQueueEntryPage | undefined> {
    return (await apiClient.GET('/api/v1/organize/queued-songs', { params: { query } })).data
}

/** Clears the queue of automatic organizing; the waiting songs stay where they are. */
export async function clearAutoOrganizeQueue(): Promise<void> {
    await apiClient.DELETE('/api/v1/organize/queued-songs')
}
