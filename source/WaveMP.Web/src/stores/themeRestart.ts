import { defineStore } from 'pinia'
import { ref, watch } from 'vue'
import {
    createThemeRestart,
    differsFromLaunchTheme,
    keepsLaunchStatusBar,
    launchStatusBarView,
    rememberScrollForRestart,
} from '@/themes/launchStatusBar'
import { usePlayerStore } from './player'
import { useResumeStore } from './resume'
import { useSessionStore } from './session'

/** Parts of the browser the store uses; tests replace them. */
export const themeRestartDependencies = {
    /** Whether the app has to start again after a change of the theme (installed app on the iPad). */
    applies: (): boolean => keepsLaunchStatusBar(launchStatusBarView()),
    differsFromLaunch: (): boolean => differsFromLaunchTheme(),
    rememberScroll: (): void => rememberScrollForRestart(),
    reload: (): void => window.location.reload(),
    setTimeout: (handler: () => void, milliseconds: number): number =>
        window.setTimeout(handler, milliseconds),
    clearTimeout: (id: number): void => window.clearTimeout(id),
}

/**
 * Starts the installed app on the iPad once more after the theme was changed on the settings page,
 * so the status bar, which iPadOS colors only at the start, shows the new theme (see
 * src/themes/launchStatusBar.ts). It waits until the change is saved and, while music plays here,
 * until the music is paused or stopped (waitsForPlayback); where the profile stopped listening is
 * saved first, so the player waits at the same place after the restart. Nothing happens elsewhere.
 */
export const useThemeRestartStore = defineStore('themeRestart', () => {
    const session = useSessionStore()
    const player = usePlayerStore()
    const resume = useResumeStore()

    /** Whether a restart for the status bar waits for the music to stop. */
    const waitsForPlayback = ref(false)

    function busy(): boolean {
        return player.playback === 'playing' || (player.loading && player.playback !== 'paused')
    }

    const restart = createThemeRestart({
        applies: themeRestartDependencies.applies,
        differsFromLaunch: themeRestartDependencies.differsFromLaunch,
        busy,
        async beforeRestart() {
            await resume.flush()
            themeRestartDependencies.rememberScroll()
        },
        restart: themeRestartDependencies.reload,
        onWaitingChange: (waiting) => {
            waitsForPlayback.value = waiting
        },
        setTimeout: themeRestartDependencies.setTimeout,
        clearTimeout: themeRestartDependencies.clearTimeout,
    })

    watch(busy, () => restart.playbackChanged())

    // Another profile (or none): its own theme applies, nothing waits any more.
    watch(
        () => session.token,
        () => restart.reset(),
    )

    /** Follows the saving of a change of the theme or its appearance; returns the saving. */
    function afterThemeChange(saving: Promise<void>): Promise<void> {
        return restart.track(saving)
    }

    return { waitsForPlayback, afterThemeChange }
})
