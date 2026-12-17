// Requests of the watched import folder (admins only): its state and a look into it on request.
// The only place of the web app that calls these endpoints, so components and tests can replace
// it as a whole (vi.mock('@/admin/importFolderApi')). Its settings go through the store
// importFolderSettings.

import { apiClient } from '@/api/client'
import type { ImportFolderStatus } from '@/api/generated/schema'

/** Whether the import folder takes files, and how many of its files wait or lie in _failed. */
export async function getImportFolder(): Promise<ImportFolderStatus | undefined> {
    return (await apiClient.GET('/api/v1/imports/folder')).data
}

/** Has the server look into the import folder now instead of after the polling interval. */
export async function checkImportFolder(): Promise<void> {
    await apiClient.POST('/api/v1/imports/folder/checks')
}
