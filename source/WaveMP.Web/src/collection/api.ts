// Requests of the collection of the profile: favorites, thumbs down, ratings, the random selection
// of all songs and the home page. The only place
// of the web app that calls these endpoints, so components and tests can replace it as a whole
// (vi.mock('@/collection/api')).

import { apiClient, type QueryOf } from '@/api/client'
import type { FavoritePage, FavoriteType, Home, TrackPage } from '@/api/generated/schema'

export type FavoriteQuery = QueryOf<'ListMyFavorites'>
export type RandomTrackQuery = QueryOf<'ListMyRandomTracks'>

const favoritePaths = {
    Album: '/api/v1/me/favorites/albums/{id}',
    Artist: '/api/v1/me/favorites/artists/{id}',
    Track: '/api/v1/me/favorites/tracks/{id}',
} as const

function favoritePathOf(type: FavoriteType) {
    return type === 'Album' || type === 'Artist' ? favoritePaths[type] : favoritePaths.Track
}

export async function listFavorites(query: FavoriteQuery): Promise<FavoritePage | undefined> {
    return (await apiClient.GET('/api/v1/me/favorites', { params: { query } })).data
}

/** Marks a track, album or artist as favorite; marking it again changes nothing. */
export async function addFavorite(type: FavoriteType, id: string): Promise<void> {
    await apiClient.PUT(favoritePathOf(type), { params: { path: { id } } })
}

/** Removes a favorite; removing one that is no favorite succeeds as well. */
export async function removeFavorite(type: FavoriteType, id: string): Promise<void> {
    await apiClient.DELETE(favoritePathOf(type), { params: { path: { id } } })
}

/**
 * Gives a song the thumbs down of the profile; the server takes back its heart at the same time.
 * Giving it again changes nothing.
 */
export async function addDislike(id: string): Promise<void> {
    await apiClient.PUT('/api/v1/me/dislikes/tracks/{id}', { params: { path: { id } } })
}

/** Takes back the thumbs down of a song; also succeeds for a song without one. */
export async function removeDislike(id: string): Promise<void> {
    await apiClient.DELETE('/api/v1/me/dislikes/tracks/{id}', { params: { path: { id } } })
}

/**
 * Songs drawn at random for the profile ("shuffle all"), in the order of the draw: never a song
 * with its thumbs down, songs with more stars more often.
 */
export async function listRandomTracks(query: RandomTrackQuery): Promise<TrackPage | undefined> {
    return (await apiClient.GET('/api/v1/me/random-tracks', { params: { query } })).data
}

/** Rates a track with 1 to 5 stars; 0 removes the rating. */
export async function setTrackRating(id: string, rating: number): Promise<void> {
    await apiClient.PUT('/api/v1/tracks/{id}/rating', {
        params: { path: { id } },
        body: { rating },
    })
}

/** The rows of the home page, each with up to limit items. */
export async function getHome(limit: number): Promise<Home | undefined> {
    return (await apiClient.GET('/api/v1/me/home', { params: { query: { limit } } })).data
}
