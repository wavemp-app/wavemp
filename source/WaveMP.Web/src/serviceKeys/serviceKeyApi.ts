// Requests of the settings of services. The only place of the web app that calls the endpoints of
// the keys of external services, so components and tests can replace it as a whole
// (vi.mock('@/serviceKeys/serviceKeyApi')). The keys of the server are an admin matter; the keys of
// a profile (e.g. its own Spotify app) belong to the profile of the session.

import { apiClient } from '@/api/client'
import type {
    ExternalService,
    SaveServiceKey,
    ServiceKey,
    ServiceKeys,
} from '@/api/generated/models'

/** Whose keys: the server's (admin) or those of the profile of the session. */
export type ServiceKeyScope = 'server' | 'profile'

function keys(scope: ServiceKeyScope) {
    return scope === 'profile' ? apiClient.api.v1.me.serviceKeys : apiClient.api.v1.serviceKeys
}

/** The keys for every external service of the scope, with their state but never their values. */
export async function getServiceKeys(
    scope: ServiceKeyScope = 'server',
): Promise<ServiceKeys | undefined> {
    return keys(scope).get()
}

/** Saves the keys of a service; a value that is not sent keeps the stored one. */
export async function saveServiceKey(
    service: ExternalService,
    values: SaveServiceKey,
    scope: ServiceKeyScope = 'server',
): Promise<ServiceKey | undefined> {
    return keys(scope).byService(service).put(values)
}

/** Removes the keys of a service. */
export async function deleteServiceKey(
    service: ExternalService,
    scope: ServiceKeyScope = 'server',
): Promise<void> {
    await keys(scope).byService(service).delete()
}

/** Tests the keys of a service with the service; the result is part of the returned state. */
export async function testServiceKey(
    service: ExternalService,
    scope: ServiceKeyScope = 'server',
): Promise<ServiceKey | undefined> {
    return keys(scope).byService(service).tests.post()
}
