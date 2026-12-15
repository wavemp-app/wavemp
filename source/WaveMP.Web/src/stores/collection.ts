import { defineStore } from 'pinia'
import { ref, watch } from 'vue'
import type { FavoriteType } from '@/api/generated/schema'
import {
    addDislike,
    addFavorite,
    removeDislike,
    removeFavorite,
    setTrackRating,
} from '@/collection/api'
import { isValidRating } from '@/collection/presentation'
import { useSessionStore } from '@/stores/session'

/** What failed last: marking a favorite, giving a thumbs down or rating a track. */
export type CollectionError = 'favorite' | 'dislike' | 'rating'

function key(type: FavoriteType | 'Rating', id: string): string {
    return `${type}:${id}`
}

/**
 * Favorites, thumbs down and ratings of the current profile that changed since the lists were
 * loaded. Lists show the state of the API (isFavorite, isDisliked, rating) unless the store knows
 * a newer one, so a heart, a thumbs down or a star changed in one place shows everywhere at once.
 * The heart and the thumbs down of a song exclude each other, as on the server: setting one takes
 * back the other. Changes are shown at once and taken back if the API rejects them; the error
 * stays until the next change or clearError. While the heart or the thumbs down of a song is being
 * saved, further taps on either of them are ignored, so the server ends in the state shown.
 */
export const useCollectionStore = defineStore('collection', () => {
    const session = useSessionStore()
    const favorites = ref(new Map<string, boolean>())
    const ratings = ref(new Map<string, number>())
    const dislikes = ref(new Map<string, boolean>())
    const pending = ref(new Set<string>())
    const error = ref<CollectionError | null>(null)
    /** Increases with every saved change, e.g. to load the home page again. */
    const revision = ref(0)
    /** Listeners for songs the profile gave the thumbs down here (see onDisliked). */
    const dislikeListeners = new Set<(id: string) => void>()

    /** Whether the item is a favorite: the latest change or the state of the API. */
    function isFavorite(type: FavoriteType, id: string, fallback?: boolean | null): boolean {
        return favorites.value.get(key(type, id)) ?? fallback ?? false
    }

    /** Whether the song has the thumbs down: the latest change or the state of the API. */
    function isDisliked(id: string, fallback?: boolean | null): boolean {
        return dislikes.value.get(id) ?? fallback ?? false
    }

    /** Stars of a track (0 to 5): the latest change or the state of the API. */
    function ratingOf(id: string, fallback?: number | null): number {
        return ratings.value.get(id) ?? fallback ?? 0
    }

    function isPending(type: FavoriteType | 'Dislike' | 'Rating', id: string): boolean {
        // The heart and the thumbs down of a song are saved one at a time.
        return pending.value.has(key(type === 'Dislike' ? 'Track' : type, id))
    }

    async function change(
        pendingKey: string,
        apply: () => void,
        undo: () => void,
        save: () => Promise<void>,
        kind: CollectionError,
    ): Promise<boolean> {
        if (pending.value.has(pendingKey)) {
            return false
        }

        const token = session.token
        error.value = null
        pending.value.add(pendingKey)
        apply()
        try {
            await save()
            revision.value++
            return true
        } catch {
            // A change of the profile in between already forgot the state.
            if (token === session.token) {
                undo()
                error.value = kind
            }
            return false
        } finally {
            pending.value.delete(pendingKey)
        }
    }

    /**
     * Marks or unmarks a favorite; returns whether the API saved it. A favorite song loses its
     * thumbs down.
     */
    function setFavorite(type: FavoriteType, id: string, value: boolean): Promise<boolean> {
        const itemKey = key(type, id)
        const previous = favorites.value.get(itemKey)
        const takesBackDislike = value && type === 'Track'
        const previousDislike = dislikes.value.get(id)
        return change(
            itemKey,
            () => {
                favorites.value.set(itemKey, value)
                if (takesBackDislike) {
                    dislikes.value.set(id, false)
                }
            },
            () => {
                restore(favorites.value, itemKey, previous)
                if (takesBackDislike) {
                    restore(dislikes.value, id, previousDislike)
                }
            },
            () => (value ? addFavorite(type, id) : removeFavorite(type, id)),
            'favorite',
        )
    }

    /**
     * Gives or takes back the thumbs down of a song; returns whether the API saved it. A song with
     * the thumbs down loses its heart. Once a thumbs down is saved, the listeners of onDisliked learn
     * it.
     */
    async function setDisliked(id: string, value: boolean): Promise<boolean> {
        const favoriteKey = key('Track', id)
        const previous = dislikes.value.get(id)
        const previousFavorite = favorites.value.get(favoriteKey)
        const saved = await change(
            favoriteKey,
            () => {
                dislikes.value.set(id, value)
                if (value) {
                    favorites.value.set(favoriteKey, false)
                }
            },
            () => {
                restore(dislikes.value, id, previous)
                if (value) {
                    restore(favorites.value, favoriteKey, previousFavorite)
                }
            },
            () => (value ? addDislike(id) : removeDislike(id)),
            'dislike',
        )
        if (saved && value) {
            for (const listener of dislikeListeners) {
                listener(id)
            }
        }

        return saved
    }

    /**
     * Calls the listener with every song the profile gives the thumbs down on this device, once the
     * API saved it (e.g. so the radio skips it); returns the function that stops listening.
     */
    function onDisliked(listener: (id: string) => void): () => void {
        dislikeListeners.add(listener)
        return () => {
            dislikeListeners.delete(listener)
        }
    }

    function toggleDislike(id: string, fallback?: boolean | null): Promise<boolean> {
        return setDisliked(id, !isDisliked(id, fallback))
    }

    function toggleFavorite(
        type: FavoriteType,
        id: string,
        fallback?: boolean | null,
    ): Promise<boolean> {
        return setFavorite(type, id, !isFavorite(type, id, fallback))
    }

    /** Rates a track with 1 to 5 stars, 0 removes the rating; returns whether the API saved it. */
    function rate(id: string, rating: number): Promise<boolean> {
        if (!isValidRating(rating)) {
            return Promise.resolve(false)
        }

        const previous = ratings.value.get(id)
        return change(
            key('Rating', id),
            () => ratings.value.set(id, rating),
            () => restore(ratings.value, id, previous),
            () => setTrackRating(id, rating),
            'rating',
        )
    }

    function clearError(): void {
        error.value = null
    }

    /** Forgets everything, e.g. when the profile changes. */
    function clear(): void {
        favorites.value = new Map()
        ratings.value = new Map()
        dislikes.value = new Map()
        pending.value = new Set()
        error.value = null
    }

    // Favorites and ratings belong to the profile of the session.
    watch(
        () => session.token,
        () => clear(),
    )

    return {
        error,
        revision,
        isFavorite,
        isDisliked,
        ratingOf,
        isPending,
        setFavorite,
        toggleFavorite,
        setDisliked,
        toggleDislike,
        onDisliked,
        rate,
        clearError,
        clear,
    }
})

function restore<T>(map: Map<string, T>, itemKey: string, previous: T | undefined): void {
    if (previous === undefined) {
        map.delete(itemKey)
    } else {
        map.set(itemKey, previous)
    }
}
