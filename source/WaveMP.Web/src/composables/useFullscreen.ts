import { computed, onBeforeUnmount, onMounted, ref, watch, type Ref } from 'vue'
import {
    enterFullscreen,
    enterSystemFullscreen,
    exitFullscreen,
    fullscreenMode,
    shownFullscreen,
    systemFullscreenAvailable,
    systemFullscreenShown,
    type FullscreenShown,
} from '@/player/fullscreen'

/** Milliseconds the controls of the full screen stay after a tap, a movement of the mouse or a key. */
export const fullscreenControlsDuration = 3000

/** The events of the native full screen of a video in Safari on the iPhone and iPad. */
const systemEvents = ['webkitbeginfullscreen', 'webkitendfullscreen'] as const

export interface FullscreenOptions {
    /** Whether the view of the container is shown: only then it enters full screen; else it leaves. */
    active: () => boolean
    /** The video element of the container, for the full screen of the system. */
    video?: () => HTMLVideoElement | null | undefined
    /** The full screen started (true) or ended (false). */
    onChange?: (fullscreen: boolean) => void
}

/**
 * The full screen of a container (the video or the visualization): through the Fullscreen API of
 * the browser where it offers it for the element, otherwise in the own full screen of the app
 * (src/player/fullscreen.ts). In full screen the controls (fullscreen-controls) show for a few
 * seconds after entering, a tap, a movement of the mouse or a key, then they hide again. Escape
 * leaves the full screen; so does hiding the view of the container (e.g. another view or a song
 * without a video) and closing the container.
 */
export function useFullscreen(
    container: Readonly<Ref<HTMLElement | null>>,
    options: FullscreenOptions,
) {
    const shown = ref<FullscreenShown | null>(null)
    const fullscreen = computed(() => shown.value !== null)
    /** Every browser can show the container in full screen, at least in the own one of the app. */
    const available = ref(true)
    const controlsShown = ref(false)
    /** Whether the own full screen can hand the video to the full screen of the system. */
    const systemAvailable = computed(
        () => shown.value === 'own' && systemFullscreenAvailable(options.video?.()),
    )
    let timer: ReturnType<typeof setTimeout> | undefined

    function hideControlsLater(): void {
        clearTimeout(timer)
        timer = setTimeout(() => {
            controlsShown.value = false
        }, fullscreenControlsDuration)
    }

    /** Shows the controls of the full screen for a few seconds. */
    function revealControls(): void {
        if (!fullscreen.value) {
            return
        }

        controlsShown.value = true
        hideControlsLater()
    }

    /** Reads the full screen of the container, e.g. after the browser left it by itself. */
    function update(): void {
        const next = container.value ? shownFullscreen(container.value, options.video?.()) : null
        const was = fullscreen.value
        shown.value = next
        if (fullscreen.value === was) {
            return
        }

        if (fullscreen.value) {
            revealControls()
        } else {
            clearTimeout(timer)
            controlsShown.value = false
        }
        options.onChange?.(fullscreen.value)
    }

    /** Shows the container in full screen; whether it is shown so afterwards. */
    async function enter(): Promise<boolean> {
        const element = container.value
        if (!element || !options.active()) {
            return false
        }

        if (!fullscreen.value) {
            await enterFullscreen(element, fullscreenMode(element))
            update()
        }

        return fullscreen.value
    }

    async function exit(): Promise<void> {
        if (container.value && fullscreen.value) {
            await exitFullscreen(container.value, options.video?.())
            update()
        }
    }

    /** Enters the full screen or leaves it; a hidden view never enters, one in full screen may leave. */
    async function toggle(): Promise<void> {
        if (fullscreen.value) {
            await exit()
        } else {
            await enter()
        }
    }

    /** Hands the video to the full screen of the system (iPhone); the own one stays behind it. */
    function enterSystem(): void {
        enterSystemFullscreen(options.video?.())
    }

    /**
     * Escape leaves the full screen before anything else takes the key (it is listened to on the
     * window in the capture phase), so it does not also close the full-screen player behind it.
     */
    function onKeydown(event: KeyboardEvent): void {
        // The full screen of the system takes its keys itself.
        if (!fullscreen.value || systemFullscreenShown(options.video?.())) {
            return
        }

        if (event.key === 'Escape') {
            event.preventDefault()
            event.stopPropagation()
            void exit()
            return
        }

        revealControls()
    }

    watch(options.active, (active) => {
        if (!active) {
            void exit()
        }
    })

    let video: HTMLVideoElement | null = null

    onMounted(() => {
        video = options.video?.() ?? null
        document.addEventListener('fullscreenchange', update)
        window.addEventListener('keydown', onKeydown, true)
        for (const name of systemEvents) {
            video?.addEventListener(name, update)
        }
    })

    onBeforeUnmount(() => {
        document.removeEventListener('fullscreenchange', update)
        window.removeEventListener('keydown', onKeydown, true)
        for (const name of systemEvents) {
            video?.removeEventListener(name, update)
        }
        clearTimeout(timer)
        if (container.value && fullscreen.value) {
            void exitFullscreen(container.value, video)
        }
    })

    return {
        /** How the container is shown in full screen (api, own or system); null while it is not. */
        shown,
        fullscreen,
        available,
        controlsShown,
        systemAvailable,
        enter,
        exit,
        toggle,
        enterSystem,
        revealControls,
    }
}
