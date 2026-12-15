// Settings of the radios of a profile, as the API carries them in the group radio of the user
// settings. Pure functions, so the store and its tests share the rules.

/** The radio settings of a profile. */
export interface RadioSettings {
    /**
     * Whether a thumbs down on the song a radio plays skips to the next song of the radio at once;
     * off, the song plays on and the thumbs down only keeps it out of later choices.
     */
    readonly skipDisliked: boolean
}

/** On, like on the server, until the settings are loaded. */
export const defaultRadioSettings: RadioSettings = { skipDisliked: true }

/** The radio settings from an answer of the server, or null if they are incomplete. */
export function toRadioSettings(value: unknown): RadioSettings | null {
    const settings = value as Partial<Record<keyof RadioSettings, unknown>> | null | undefined
    if (!settings || typeof settings.skipDisliked !== 'boolean') {
        return null
    }

    return { skipDisliked: settings.skipDisliked }
}

/** A change of the radio settings, as the API takes it: missing or null values stay unchanged. */
export interface RadioSettingsChange {
    readonly skipDisliked?: boolean | null
}

/** The settings after a change, as the server applies it. */
export function applyRadioSettingsChange(
    settings: RadioSettings,
    change: RadioSettingsChange,
): RadioSettings {
    return { skipDisliked: change.skipDisliked ?? settings.skipDisliked }
}
