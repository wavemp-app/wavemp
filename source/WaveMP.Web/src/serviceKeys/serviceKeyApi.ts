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
} from '@/api/generated/schema'

/** Whose keys: the server's (admin) or those of the profile of the session. */
export type ServiceKeyScope = 'server' | 'profile'

const service = (name: ExternalService) => ({ params: { path: { service: name } } })

/** The keys for every external service of the scope, with their state but never their values. */
export async function getServiceKeys(
    scope: ServiceKeyScope = 'server',
): Promise<ServiceKeys | undefined> {
    return scope === 'profile'
        ? (await apiClient.GET('/api/v1/me/service-keys')).data
        : (await apiClient.GET('/api/v1/service-keys')).data
}

/** Saves the keys of a service; a value that is not sent keeps the stored one. */
export async function saveServiceKey(
    name: ExternalService,
    values: SaveServiceKey,
    scope: ServiceKeyScope = 'server',
): Promise<ServiceKey | undefined> {
    const options = { ...service(name), body: values }
    return scope === 'profile'
        ? (await apiClient.PUT('/api/v1/me/service-keys/{service}', options)).data
        : (await apiClient.PUT('/api/v1/service-keys/{service}', options)).data
}

/** Removes the keys of a service. */
export async function deleteServiceKey(
    name: ExternalService,
    scope: ServiceKeyScope = 'server',
): Promise<void> {
    if (scope === 'profile') {
        await apiClient.DELETE('/api/v1/me/service-keys/{service}', service(name))
    } else {
        await apiClient.DELETE('/api/v1/service-keys/{service}', service(name))
    }
}

/** Tests the keys of a service with the service; the result is part of the returned state. */
export async function testServiceKey(
    name: ExternalService,
    scope: ServiceKeyScope = 'server',
): Promise<ServiceKey | undefined> {
    return scope === 'profile'
        ? (await apiClient.POST('/api/v1/me/service-keys/{service}/tests', service(name))).data
        : (await apiClient.POST('/api/v1/service-keys/{service}/tests', service(name))).data
}
