// The selected profile is remembered in localStorage, so the next start goes straight on. Stored
// are the token of the session, a snapshot of the profile and its language; the server stays the
// source of truth and refreshes the snapshot on start. Storage can be unavailable (private mode,
// blocked site data), so every access is guarded and invalid or expired data counts as no session.

import { permissionValues, roleValues, type Permission, type Role } from '@/api/generated/schema'
import { canonicalLocale } from '@/i18n/locales'
import { parseThemeChoice, type ThemeChoice } from '@/themes/choice'

export interface StoredProfile {
    readonly id: string
    readonly name: string
    readonly initials: string
    readonly color: string
    readonly role: Role
    readonly isBuiltIn: boolean
    /** Whether selecting the profile needs its PIN; false for snapshots stored before PINs existed. */
    readonly hasPin: boolean
    /** Version of the avatar of the profile; null without one (and for older snapshots). */
    readonly avatarVersion: string | null
    /** Id of the built-in avatar of the profile; null for an uploaded picture or none. */
    readonly avatarPresetId: string | null
}

export interface StoredSession {
    readonly token: string
    readonly sessionId: string
    /** ISO 8601. */
    readonly expiresAt: string
    readonly profile: StoredProfile
    /** Language of the profile; null while it is unknown. */
    readonly language: string | null
    /**
     * Theme of the profile, so the next start shows it from the first paint; null while it is
     * unknown (and for snapshots stored before themes could be chosen).
     */
    readonly theme?: ThemeChoice | null
    /**
     * What the profile may do beyond listening, as the server names it; missing in snapshots stored
     * before the server named them, until the next refresh.
     */
    readonly permissions?: readonly Permission[]
}

/** Key in localStorage; the version changes if the stored format changes. */
export const sessionStorageKey = 'wavemp.session.v1'

const roles = new Set<string>(roleValues)
const permissions = new Set<string>(permissionValues)

function defaultStorage(): Storage | null {
    try {
        return window.localStorage
    } catch {
        return null
    }
}

function isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null
}

function isNonEmptyString(value: unknown): value is string {
    return typeof value === 'string' && value !== ''
}

/**
 * The version of the avatar: from a profile of the API (avatar.version) or from a stored snapshot
 * (avatarVersion); null without an avatar.
 */
function avatarVersionOf(value: Record<string, unknown>): string | null {
    if (isNonEmptyString(value.avatarVersion)) {
        return value.avatarVersion
    }

    return isRecord(value.avatar) && isNonEmptyString(value.avatar.version)
        ? value.avatar.version
        : null
}

/** The id of the built-in avatar, like avatarVersionOf; null without one. */
function avatarPresetIdOf(value: Record<string, unknown>): string | null {
    if (avatarVersionOf(value) === null) {
        return null
    }

    if (isNonEmptyString(value.avatarPresetId)) {
        return value.avatarPresetId
    }

    return isRecord(value.avatar) && isNonEmptyString(value.avatar.presetId)
        ? value.avatar.presetId
        : null
}

/** The known permissions of a list of the server or a snapshot; unknown values are left out. */
export function toPermissions(value: unknown): Permission[] {
    return Array.isArray(value)
        ? value.filter(
              (item): item is Permission => typeof item === 'string' && permissions.has(item),
          )
        : []
}

/** A profile snapshot with all fields, or null. */
export function toStoredProfile(value: unknown): StoredProfile | null {
    if (
        !isRecord(value) ||
        !isNonEmptyString(value.id) ||
        !isNonEmptyString(value.name) ||
        !isNonEmptyString(value.initials) ||
        !isNonEmptyString(value.color) ||
        typeof value.role !== 'string' ||
        !roles.has(value.role) ||
        typeof value.isBuiltIn !== 'boolean'
    ) {
        return null
    }

    return {
        id: value.id,
        name: value.name,
        initials: value.initials,
        color: value.color,
        role: value.role as Role,
        isBuiltIn: value.isBuiltIn,
        hasPin: value.hasPin === true,
        avatarVersion: avatarVersionOf(value),
        avatarPresetId: avatarPresetIdOf(value),
    }
}

function toStoredSession(value: unknown, now: Date): StoredSession | null {
    if (
        !isRecord(value) ||
        !isNonEmptyString(value.token) ||
        !isNonEmptyString(value.sessionId) ||
        typeof value.expiresAt !== 'string'
    ) {
        return null
    }

    const expiresAt = Date.parse(value.expiresAt)
    const profile = toStoredProfile(value.profile)
    if (Number.isNaN(expiresAt) || expiresAt <= now.getTime() || !profile) {
        return null
    }

    // Any language tag; the app shows English for a language it has no translation for.
    const language = typeof value.language === 'string' ? canonicalLocale(value.language) : null

    return {
        token: value.token,
        sessionId: value.sessionId,
        expiresAt: value.expiresAt,
        profile,
        language,
        theme: parseThemeChoice(value.theme),
        permissions: toPermissions(value.permissions),
    }
}

/** The remembered session, or null if there is none or it is invalid or expired. */
export function loadStoredSession(
    now: Date = new Date(),
    storage: Storage | null = defaultStorage(),
): StoredSession | null {
    try {
        const raw = storage?.getItem(sessionStorageKey)
        if (!raw) {
            return null
        }

        const session = toStoredSession(JSON.parse(raw), now)
        if (!session) {
            storage?.removeItem(sessionStorageKey)
        }

        return session
    } catch {
        return null
    }
}

export function saveStoredSession(
    session: StoredSession,
    storage: Storage | null = defaultStorage(),
): void {
    try {
        storage?.setItem(sessionStorageKey, JSON.stringify(session))
    } catch {
        // The session then lasts until the page is closed.
    }
}

export function clearStoredSession(storage: Storage | null = defaultStorage()): void {
    try {
        storage?.removeItem(sessionStorageKey)
    } catch {
        // Nothing to forget.
    }
}
