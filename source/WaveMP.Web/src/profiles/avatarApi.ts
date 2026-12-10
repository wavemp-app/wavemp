// Requests of the avatars. The only place of the web app that calls the avatar endpoints, so
// components and tests can replace it as a whole (vi.mock('@/profiles/avatarApi')).

import { apiClient } from '@/api/client'
import { multipartFields, multipartFile } from '@/api/fileUpload'
import type { Profile, User } from '@/api/generated/schema'
import type { CoverSize } from '@/library/covers'

/**
 * Whose avatar changes: the profile of the session, or (for admins) any profile by its id.
 */
export type AvatarTarget = { readonly kind: 'me' } | { readonly kind: 'user'; readonly id: string }

/** The avatar of a profile as square WebP in the size; available without a session. */
export async function fetchAvatar(
    userId: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/users/{id}/avatar', {
            params: { path: { id: userId }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** A built-in avatar as square WebP in the size. */
export async function fetchAvatarPreset(
    id: string,
    size: CoverSize,
): Promise<ArrayBuffer | undefined> {
    return (
        await apiClient.GET('/api/v1/avatar-presets/{id}/picture', {
            params: { path: { id }, query: { size } },
            parseAs: 'arrayBuffer',
        })
    ).data
}

/** Page size for the built-in avatars; there are only a few, so one page holds them all. */
const presetPageSize = 100

/** The ids of the built-in avatars in the order the API offers them. */
export async function listAvatarPresets(): Promise<string[]> {
    const { data: page } = await apiClient.GET('/api/v1/avatar-presets', {
        params: { query: { limit: presetPageSize } },
    })
    return (page?.items ?? [])
        .map((preset) => preset.id)
        .filter((id): id is string => typeof id === 'string' && id !== '')
}

async function send(
    target: AvatarTarget,
    body: ReturnType<typeof multipartFields>,
): Promise<Profile | User | undefined> {
    return target.kind === 'me'
        ? (await apiClient.PUT('/api/v1/me/avatar', body)).data
        : (
              await apiClient.PUT('/api/v1/users/{id}/avatar', {
                  params: { path: { id: target.id } },
                  ...body,
              })
          ).data
}

/** Uploads a JPEG, PNG or WebP picture as avatar; the server crops it to a square. */
export function uploadAvatar(
    target: AvatarTarget,
    picture: Blob,
    fileName: string,
): Promise<Profile | User | undefined> {
    return send(target, multipartFile(picture, fileName))
}

/** Sets a built-in avatar. */
export function chooseAvatarPreset(
    target: AvatarTarget,
    presetId: string,
): Promise<Profile | User | undefined> {
    return send(target, multipartFields({ presetId }))
}

/** Removes the avatar; the profile shows its initials again. */
export async function removeAvatar(target: AvatarTarget): Promise<void> {
    if (target.kind === 'me') {
        await apiClient.DELETE('/api/v1/me/avatar')
    } else {
        await apiClient.DELETE('/api/v1/users/{id}/avatar', {
            params: { path: { id: target.id } },
        })
    }
}
