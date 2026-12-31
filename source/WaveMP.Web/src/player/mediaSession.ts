// Media Session API: shows the current track on the lock screen, in notifications and on media
// keys, and passes their buttons to the player. Browsers without the API are left alone. The store
// owns the session, so it works the same on both playback paths (see pathEngine.ts).

export interface MediaSessionHandlers {
    play(): void
    pause(): void
    stop(): void
    previous(): void
    next(): void
    seekTo(position: number): void
}

/** A picture of the cover in one size, e.g. { src: 'blob:...', sizes: '300x300' }. */
export interface MediaSessionArtwork {
    readonly src: string
    readonly sizes?: string
    readonly type?: string
}

export interface MediaSessionState {
    readonly playback: 'idle' | 'playing' | 'paused'
    readonly title?: string
    readonly artist?: string
    readonly album?: string
    /** The cover in several sizes (object URLs), once loaded; the system picks the one that fits. */
    readonly artwork?: readonly MediaSessionArtwork[]
    /** Position and duration in seconds. */
    readonly position: number
    readonly duration: number
}

/** The metadata last shown per session, to set it only when it changes. */
const shown = new WeakMap<MediaSession, string>()

/** What keepPlaybackState writes after a command or a play or pause of a media element. */
const elementListeners = new Set<() => void>()

/** The events after which WebKit may have written the playback state of the media session. */
const elementEvents = ['play', 'playing', 'pause', 'ended'] as const

function defaultSession(): MediaSession | null {
    return typeof navigator !== 'undefined' && 'mediaSession' in navigator
        ? navigator.mediaSession
        : null
}

function sessionPlayback(playback: MediaSessionState['playback']): MediaSessionPlaybackState {
    return playback === 'idle' ? 'none' : playback
}

function elementChanged(): void {
    for (const listener of elementListeners) {
        listener()
    }
}

/**
 * Keeps the playback state of the media session at the state of the player. WebKit (Safari, and
 * every browser on iPhone and iPad) writes it itself whenever a media element of the page starts
 * or pauses, a pause even on an element that is paused already (without a pause event), so the lock
 * screen could show playing while the player is paused, or the other way round. The state of the
 * player is written again after each command of playMediaElement and pauseMediaElement and after
 * each play and pause of an element watchMediaElement watches. Returns the function that stops it.
 */
export function keepPlaybackState(
    playback: () => MediaSessionState['playback'],
    session: MediaSession | null = defaultSession(),
): () => void {
    if (!session) {
        return () => undefined
    }

    const write = (): void => {
        session.playbackState = sessionPlayback(playback())
    }
    elementListeners.add(write)
    return () => {
        elementListeners.delete(write)
    }
}

/**
 * Plays a media element of the player; see keepPlaybackState. WebKit writes the state once the
 * element starts, so it is written again then, or once the play failed.
 */
export function playMediaElement(element: HTMLMediaElement): Promise<void> {
    const played = element.play()
    elementChanged()
    void Promise.resolve(played).then(elementChanged, elementChanged)
    return played
}

/** Pauses a media element of the player; see keepPlaybackState. */
export function pauseMediaElement(element: HTMLMediaElement): void {
    element.pause()
    elementChanged()
}

/**
 * Lets keepPlaybackState write the state again after each play and pause of the element, also one
 * of the browser or the system; the listeners go with the signal.
 */
export function watchMediaElement(element: EventTarget, signal?: AbortSignal): void {
    for (const name of elementEvents) {
        element.addEventListener(name, elementChanged, signal ? { signal } : undefined)
    }
}

/**
 * Registers the buttons; returns the function that removes them again. No buttons to skip back or
 * forward by a few seconds: on iPhone and iPad they would replace previous and next on the lock
 * screen.
 */
export function connectMediaSession(
    handlers: MediaSessionHandlers,
    session: MediaSession | null = defaultSession(),
): () => void {
    if (!session) {
        return () => undefined
    }

    const actions: [MediaSessionAction, MediaSessionActionHandler][] = [
        ['play', () => handlers.play()],
        ['pause', () => handlers.pause()],
        ['stop', () => handlers.stop()],
        ['previoustrack', () => handlers.previous()],
        ['nexttrack', () => handlers.next()],
        [
            'seekto',
            (details) => {
                if (typeof details.seekTime === 'number') {
                    handlers.seekTo(details.seekTime)
                }
            },
        ],
    ]
    const registered: MediaSessionAction[] = []
    for (const [action, handler] of actions) {
        try {
            session.setActionHandler(action, handler)
            registered.push(action)
        } catch {
            // The browser does not know this action.
        }
    }

    return () => {
        for (const action of registered) {
            try {
                session.setActionHandler(action, null)
            } catch {
                // Nothing to remove.
            }
        }
    }
}

/**
 * Shows the state of the player in the media session again, also the metadata it already showed:
 * the native full screen of a video may have shown its own in the meantime (iPhone and iPad).
 */
export function refreshMediaSession(
    state: MediaSessionState,
    session: MediaSession | null = defaultSession(),
): void {
    if (session) {
        shown.delete(session)
    }

    updateMediaSession(state, session)
}

/** Shows the state of the player in the media session. */
export function updateMediaSession(
    state: MediaSessionState,
    session: MediaSession | null = defaultSession(),
): void {
    if (!session) {
        return
    }

    session.playbackState = sessionPlayback(state.playback)
    if (state.playback === 'idle' || !state.title) {
        session.metadata = null
        shown.delete(session)
        return
    }

    const artwork = (state.artwork ?? []).map(({ src, sizes, type }) => ({
        src,
        ...(sizes ? { sizes } : {}),
        ...(type ? { type } : {}),
    }))
    const key = JSON.stringify([state.title, state.artist, state.album, artwork])
    if (typeof MediaMetadata !== 'undefined' && shown.get(session) !== key) {
        session.metadata = new MediaMetadata({
            title: state.title,
            artist: state.artist ?? '',
            album: state.album ?? '',
            artwork,
        })
        shown.set(session, key)
    }

    if (state.duration > 0 && typeof session.setPositionState === 'function') {
        try {
            session.setPositionState({
                duration: state.duration,
                position: Math.min(Math.max(state.position, 0), state.duration),
                playbackRate: 1,
            })
        } catch {
            // Invalid values in between two tracks; the next update corrects them.
        }
    }
}
