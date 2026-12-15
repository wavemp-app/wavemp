import { defineStore } from 'pinia'
import { computed, ref, watch } from 'vue'
import { getDeviceTheme, setDeviceTheme } from '@/devices/api'
import { createSettingSaver } from '@/session/settingSaver'
import { applyThemeChange, type ThemeChange, type ThemeChoice } from '@/themes/choice'
import {
    deviceThemeStateOf,
    loadDeviceThemeState,
    saveDeviceThemeState,
    scopeOf,
    shownThemeChoice,
    toDeviceThemeState,
    toSetDeviceTheme,
    type DeviceThemeScope,
    type DeviceThemeState,
} from '@/themes/deviceTheme'
import { useDevicesStore } from './devices'
import { useSessionStore } from './session'

const profileTheme: DeviceThemeState = { own: null }

/**
 * The theme of this device: the theme of the profile (the same on all its devices) or a theme
 * only this device shows. The server stores the choice per device (themes/deviceTheme.ts); it is
 * read once a profile is selected and remembered per profile, so the next start shows it from the
 * first paint. A change shows at once and is saved like the settings of the profile (see
 * createSettingSaver). When another device resets the theme of this one, the list of devices of
 * the real-time connection names it and it applies here at once.
 */
export const useDeviceThemeStore = defineStore('deviceTheme', () => {
    const session = useSessionStore()
    const devices = useDevicesStore()

    /** The profile the state belongs to; null without a selected profile. */
    let profileId: string | null = null
    const state = ref<DeviceThemeState>(profileTheme)

    function show(value: DeviceThemeState): void {
        state.value = value
        if (profileId) {
            saveDeviceThemeState(profileId, value)
        }
    }

    const saver = createSettingSaver({
        get: () => state.value,
        set: show,
        apply: (_: DeviceThemeState, value: DeviceThemeState) => value,
        request: async (value: DeviceThemeState) =>
            toDeviceThemeState(await setDeviceTheme(devices.self.id, toSetDeviceTheme(value))),
        read: (result: DeviceThemeState | null) => result,
    })

    /** Whose theme this device shows. */
    const scope = computed<DeviceThemeScope>(() => scopeOf(state.value))
    /** The theme this device shows: its own one, otherwise the theme of the profile. */
    const shown = computed<ThemeChoice>(() => shownThemeChoice(session.theme, state.value))

    /** Reads the theme of this device from the server; the remembered one stays on errors. */
    async function load(): Promise<void> {
        const requestProfile = profileId
        if (!requestProfile) {
            return
        }

        const take = saver.load()
        try {
            const answer = await getDeviceTheme(devices.self.id)
            if (profileId === requestProfile) {
                take(toDeviceThemeState(answer))
            }
        } catch {
            // Offline: the remembered theme applies until the next start.
        }
    }

    /**
     * Lets this device show the theme of the profile, or a theme of its own that starts as a copy
     * of the theme of the profile. Errors are passed on.
     */
    function setScope(next: DeviceThemeScope): Promise<void> {
        if (next === scope.value) {
            return Promise.resolve()
        }

        return saver.save(next === 'device' ? { own: session.theme } : profileTheme)
    }

    /** Changes the own theme of this device; only while it has one. Errors are passed on. */
    function update(change: ThemeChange): Promise<void> {
        return saver.save({ own: applyThemeChange(shown.value, change) })
    }

    // Another profile (or none): its remembered device theme applies, then the one of the server.
    watch(
        () => (session.isAuthenticated ? (session.profile?.id ?? null) : null),
        (id) => {
            saver.reset()
            profileId = id
            state.value = id ? loadDeviceThemeState(id) : profileTheme
            void load()
        },
        { immediate: true },
    )

    // The theme of this device changed elsewhere (e.g. reset on another device).
    watch(
        () => devices.devices,
        (list) => {
            const self = list.find((device) => device.id === devices.self.id)
            if (self && profileId) {
                saver.load()(deviceThemeStateOf(self))
            }
        },
    )

    return { state, scope, shown, load, setScope, update }
})
