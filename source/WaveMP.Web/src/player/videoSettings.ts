// Settings of the videos of the Now Playing stage for a profile, as the API carries them in the
// group video of the user settings. Pure functions, so the store and its tests share the rules.

/** The jumps of a double click or double tap on the video a profile can choose, in seconds. */
export const videoSeekChoices = [5, 10, 15] as const

/** The jump of a new profile, like on the server. */
export const defaultVideoSeekSeconds = 10

/** The video settings of a profile. */
export interface VideoSettings {
    /** Whether videos show the ambient light in the free area around their picture. */
    readonly ambientMode: boolean
    /**
     * Whether the cover and the visualization skip intro and outro of a music video whose sound
     * plays because the track has no audio file (only where the song analysis is sure of them).
     */
    readonly skipIntroAndOutro: boolean
    /** Seconds a double click or double tap on a half of the video jumps back or forward. */
    readonly seekSeconds: number
}

/** On, like on the server, until the settings are loaded. */
export const defaultVideoSettings: VideoSettings = {
    ambientMode: true,
    skipIntroAndOutro: true,
    seekSeconds: defaultVideoSeekSeconds,
}

/** Whether the seconds are a jump the profile can choose. */
export function isVideoSeekChoice(value: unknown): value is number {
    return (videoSeekChoices as readonly unknown[]).includes(value)
}

/** The video settings from an answer of the server, or null if they are incomplete. */
export function toVideoSettings(value: unknown): VideoSettings | null {
    const settings = value as Partial<Record<keyof VideoSettings, unknown>> | null | undefined
    if (!settings || typeof settings.ambientMode !== 'boolean') {
        return null
    }

    return {
        ambientMode: settings.ambientMode,
        // An older server does not know the setting yet: on, like its default.
        skipIntroAndOutro:
            typeof settings.skipIntroAndOutro === 'boolean' ? settings.skipIntroAndOutro : true,
        // An older server does not know the jump yet: the default of the server.
        seekSeconds: isVideoSeekChoice(settings.seekSeconds)
            ? settings.seekSeconds
            : defaultVideoSeekSeconds,
    }
}

/** A change of the video settings, as the API takes it: missing or null values stay unchanged. */
export interface VideoSettingsChange {
    readonly ambientMode?: boolean | null
    readonly skipIntroAndOutro?: boolean | null
    readonly seekSeconds?: number | null
}

/** The settings after a change, as the server applies it. */
export function applyVideoSettingsChange(
    settings: VideoSettings,
    change: VideoSettingsChange,
): VideoSettings {
    return {
        ambientMode: change.ambientMode ?? settings.ambientMode,
        skipIntroAndOutro: change.skipIntroAndOutro ?? settings.skipIntroAndOutro,
        seekSeconds: change.seekSeconds ?? settings.seekSeconds,
    }
}
