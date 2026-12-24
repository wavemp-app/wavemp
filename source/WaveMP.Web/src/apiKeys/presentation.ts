// How the web app shows the permissions of personal API keys: a stable token for themes and
// tests, and the message keys of the label and the hint. The server decides which permissions a
// profile may grant and what a key allows; the web app only shows them.

import type { ApiKeyPermission } from '@/api/generated/schema'

export interface ApiKeyPermissionPresentation {
    /** Token for data-state of the badge and data-field of the checkbox. */
    readonly token: string
    readonly labelKey: string
    readonly hintKey: string
}

const presentations: Readonly<Record<ApiKeyPermission, ApiKeyPermissionPresentation>> = {
    ReadLibrary: {
        token: 'read-library',
        labelKey: 'apiKeys.permissions.readLibrary',
        hintKey: 'apiKeys.permissions.readLibraryHint',
    },
    ControlPlayback: {
        token: 'control-playback',
        labelKey: 'apiKeys.permissions.controlPlayback',
        hintKey: 'apiKeys.permissions.controlPlaybackHint',
    },
    ManageCollection: {
        token: 'manage-collection',
        labelKey: 'apiKeys.permissions.manageCollection',
        hintKey: 'apiKeys.permissions.manageCollectionHint',
    },
    Upload: {
        token: 'upload',
        labelKey: 'apiKeys.permissions.upload',
        hintKey: 'apiKeys.permissions.uploadHint',
    },
    Admin: {
        token: 'admin',
        labelKey: 'apiKeys.permissions.admin',
        hintKey: 'apiKeys.permissions.adminHint',
    },
}

export function apiKeyPermissionPresentation(
    permission: ApiKeyPermission,
): ApiKeyPermissionPresentation {
    return presentations[permission]
}
