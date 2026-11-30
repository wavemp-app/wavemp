// Requests of the settings of services. The only place of the web app that calls the endpoints of
// the keys of external services, so components and tests can replace it as a whole
// (vi.mock('@/serviceKeys/serviceKeyApi')).

import { apiClient } from '@/api/client'
import type {
    ExternalService,
    SaveServiceKey,
    ServiceKey,
    ServiceKeys,
} from '@/api/generated/models'

/** The keys of the server for every external service, with their state but never their values. */
export async function getServiceKeys(): Promise<ServiceKeys | undefined> {
    return apiClient.api.v1.serviceKeys.get()
}

/** Saves the keys of a service; a value that is not sent keeps the stored one. */
export async function saveServiceKey(
    service: ExternalService,
    values: SaveServiceKey,
): Promise<ServiceKey | undefined> {
    return apiClient.api.v1.serviceKeys.byService(service).put(values)
}

/** Removes the keys of a service. */
export async function deleteServiceKey(service: ExternalService): Promise<void> {
    await apiClient.api.v1.serviceKeys.byService(service).delete()
}

/** Tests the keys of a service with the service; the result is part of the returned state. */
export async function testServiceKey(service: ExternalService): Promise<ServiceKey | undefined> {
    return apiClient.api.v1.serviceKeys.byService(service).tests.post()
}
