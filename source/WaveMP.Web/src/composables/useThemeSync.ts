import { computed, watch } from 'vue'
import { useMediaQuery } from '@/composables/useMediaQuery'
import { useDeviceThemeStore } from '@/stores/deviceTheme'
import { useSessionStore } from '@/stores/session'
import { useThemesStore } from '@/stores/themes'
import { defaultThemeChoice, type ThemeChoice } from '@/themes/choice'
import { previewThemeId } from '@/themes/preview'
import {
    applyTheme,
    darkModeMediaQuery,
    resolveThemeId,
    resolveThemeVariant,
    syncThemeColor,
    themeById,
    themeColorMediaQueries,
    type ThemeVariant,
} from '@/themes/themes'

/** The theme and variant to show for a choice of a profile and the mode of the device. */
export function shownTheme(
    choice: ThemeChoice,
    systemDark: boolean,
    preview: string = previewThemeId,
): { id: string; variant: ThemeVariant } {
    const theme = themeById(resolveThemeId(preview || choice.id))
    const appearance = preview ? 'system' : choice.appearance
    return { id: theme.id, variant: resolveThemeVariant(theme, appearance, systemDark) }
}

/**
 * Keeps the theme of the app in line with the selected profile: the theme of this device (its own
 * one or the theme of the profile, see stores/deviceTheme.ts) and its appearance apply as soon as
 * they are known or changed, without a reload; before a profile is selected the default theme.
 * The appearance "system" follows the light or dark mode of the device while the app is open.
 * Once a profile is selected, the list of the uploaded themes is loaded, so an uploaded
 * theme of the profile applies and a deleted one falls back to the default theme. A theme can set
 * another theme color for phones, for the installed app and for accessibility settings
 * (themeColorMediaQueries), so the theme color is handed to the browser again when one of them
 * changes. Call it once, in App.vue.
 */
export function useThemeSync(): void {
    const session = useSessionStore()
    const deviceTheme = useDeviceThemeStore()
    const uploaded = useThemesStore()
    const systemDark = useMediaQuery(darkModeMediaQuery)
    const themeColorConditions = themeColorMediaQueries.map((query) => useMediaQuery(query))

    const shown = computed(() =>
        shownTheme(
            session.isAuthenticated ? deviceTheme.shown : defaultThemeChoice,
            systemDark.value,
        ),
    )

    watch(shown, ({ id, variant }) => applyTheme(id, variant), { immediate: true })
    watch(
        () => themeColorConditions.map((condition) => condition.value),
        () => syncThemeColor(),
    )
    watch(
        () => session.isAuthenticated,
        (authenticated) => {
            if (authenticated) {
                void uploaded.load()
            }
        },
        { immediate: true },
    )
}
