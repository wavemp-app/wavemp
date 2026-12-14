import { onScopeDispose, watch } from 'vue'
import { useFullPlayerStore } from '@/stores/fullPlayer'
import { applyFullPlayer } from '@/themes/themes'

/**
 * Lets the status bar continue the area below it while the app shell is shown: the header, or the
 * top of the full-screen player while it is open on a phone (THEMING.md, "Status bar and header").
 * Marks the open player on <html> (data-full-player), so the base CSS gives the status bar the
 * color at the top of the player (--wmp-player-theme-color), and hands that color to the browser
 * when the player opens and closes. When the shell goes away (the profile selection), the status
 * bar takes the theme color again. Call it once, in the app shell.
 */
export function useStatusBarColor(): void {
    const fullPlayer = useFullPlayerStore()

    watch(
        () => fullPlayer.expanded,
        (open) => applyFullPlayer(open),
        { immediate: true },
    )

    onScopeDispose(() => applyFullPlayer(false))
}
