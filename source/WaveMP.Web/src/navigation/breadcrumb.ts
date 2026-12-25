// Location of the current page: breadcrumb, page title and the active entry of the sidebar tree.

import type { RouteLocationRaw } from 'vue-router'
import {
    findLibrarySection,
    playlistNodeId,
    smartPlaylistNodeId,
    streamingNodeId,
    type LibrarySection,
} from './libraryTree'
import { streamingServices } from '@/streaming/presentation'

export interface Crumb {
    readonly id: string
    readonly labelKey: string
    /** Text to show instead of the message, e.g. the name of an album. */
    readonly label?: string
    /** Target of the crumb; the last crumb is the current page and has none. */
    readonly to?: RouteLocationRaw
}

export interface RouteInfo {
    readonly name?: string | symbol | null
    readonly params: Readonly<Record<string, string | string[] | undefined>>
}

/** Message keys of the titles of the admin pages. */
const adminPageTitles = {
    'admin-library': 'adminLibrary.title',
    'admin-files': 'adminFiles.title',
    'admin-organize': 'organize.title',
    'admin-review': 'reviewInbox.title',
    'admin-jobs': 'adminJobs.title',
    'admin-cache': 'adminCache.title',
    'admin-services': 'services.adminTitle',
    'admin-transcoding': 'adminTranscoding.title',
    'admin-backups': 'adminBackups.title',
    'admin-trash': 'adminTrash.title',
    'admin-import-folder': 'adminImportFolder.title',
    'admin-themes': 'adminThemes.title',
    'admin-users': 'adminUsers.title',
} as const

/** Message keys of the titles of the pages below the recap. */
const recapPageTitles = {
    statistics: 'recap.nav.statistics',
    'shared-recaps': 'recap.nav.shared',
} as const

/** The section of the library each detail page belongs to. */
const detailSections: Readonly<Record<string, LibrarySection>> = {
    'library-album': 'albums',
    'library-artist': 'artists',
    'library-genre': 'genres',
    'library-mood': 'songs',
    'library-year': 'years',
    'library-track': 'songs',
}

/**
 * The crumbs of a page. Detail pages (album, artist, genre, year, track, playlist, the files of a
 * song) end with their name, once it is known; until then with their section.
 */
export function buildBreadcrumb(route: RouteInfo, detailTitle?: string | null): Crumb[] {
    const crumbs: Crumb[] = [{ id: 'music', labelKey: 'breadcrumb.music', to: { name: 'library' } }]
    const library: Crumb = { id: 'library', labelKey: 'nav.library', to: { name: 'library' } }
    const recapCrumb: Crumb = { id: 'recap', labelKey: 'recap.title', to: { name: 'recap' } }
    const playlistsCrumb: Crumb = {
        id: 'playlists',
        labelKey: 'nav.playlists',
        to: { name: 'playlists' },
    }

    switch (route.name) {
        case 'home':
            crumbs.push({ id: 'home', labelKey: 'nav.home' })
            break
        case 'now-playing':
            crumbs.push({ id: 'now-playing', labelKey: 'nav.nowPlaying' })
            break
        case 'equalizer':
            crumbs.push({
                id: 'now-playing',
                labelKey: 'nav.nowPlaying',
                to: { name: 'now-playing' },
            })
            crumbs.push({ id: 'equalizer', labelKey: 'nav.equalizer' })
            break
        case 'playlists':
        case 'playlists-new':
            crumbs.push({ id: 'playlists', labelKey: 'nav.playlists' })
            break
        case 'playlists-recently-played':
            crumbs.push(playlistsCrumb)
            crumbs.push({ id: 'recently-played', labelKey: 'playlists.recentlyPlayed' })
            break
        case 'playlist':
        case 'smart-playlist':
            crumbs.push(playlistsCrumb)
            if (detailTitle) {
                crumbs.push({ id: 'playlist', labelKey: 'nav.playlists', label: detailTitle })
            }
            break
        case 'smart-playlists-new':
            crumbs.push(playlistsCrumb)
            crumbs.push({ id: 'smart-playlist-new', labelKey: 'smartPlaylists.newTitle' })
            break
        case 'smart-playlist-edit':
            crumbs.push(playlistsCrumb)
            if (detailTitle) {
                crumbs.push({
                    id: 'playlist',
                    labelKey: 'nav.playlists',
                    label: detailTitle,
                    to: { name: 'smart-playlist', params: { id: String(route.params.id ?? '') } },
                })
            }
            crumbs.push({ id: 'smart-playlist-edit', labelKey: 'smartPlaylists.editTitle' })
            break
        case 'library-section': {
            crumbs.push(library)
            const section = findLibrarySection(route.params.section)
            if (section) {
                crumbs.push({ id: section.id, labelKey: section.labelKey })
            }
            break
        }
        case 'library-album':
        case 'library-artist':
        case 'library-genre':
        case 'library-mood':
        case 'library-year':
        case 'library-track': {
            crumbs.push(library)
            const section = findLibrarySection(detailSections[route.name])
            if (section) {
                crumbs.push({
                    id: section.id,
                    labelKey: section.labelKey,
                    to: { name: 'library-section', params: { section: section.id } },
                })
                if (detailTitle) {
                    crumbs.push({ id: route.name, labelKey: section.labelKey, label: detailTitle })
                }
            }
            break
        }
        case 'library-search':
            crumbs.push(library)
            crumbs.push({ id: 'search', labelKey: 'search.title' })
            break
        case 'settings':
            crumbs.push({ id: 'settings', labelKey: 'settings.title' })
            break
        case 'import':
            crumbs.push({ id: 'import', labelKey: 'imports.title' })
            break
        case 'settings-pin':
            crumbs.push({ id: 'settings', labelKey: 'settings.title', to: { name: 'settings' } })
            crumbs.push({ id: 'settings-pin', labelKey: 'pinSettings.title' })
            break
        case 'settings-library-import':
            crumbs.push({ id: 'settings', labelKey: 'settings.title', to: { name: 'settings' } })
            crumbs.push({ id: 'settings-library-import', labelKey: 'libraryImport.title' })
            break
        case 'settings-scrobbling-lastfm':
            crumbs.push({ id: 'settings', labelKey: 'settings.title', to: { name: 'settings' } })
            crumbs.push({ id: 'settings-scrobbling-lastfm', labelKey: 'scrobbling.lastFmTitle' })
            break
        case 'settings-streaming-spotify':
            crumbs.push({ id: 'settings', labelKey: 'settings.title', to: { name: 'settings' } })
            crumbs.push({
                id: 'settings-streaming-spotify',
                labelKey: 'streaming.spotifyCallbackTitle',
            })
            break
        case 'settings-streaming-youtube':
            crumbs.push({ id: 'settings', labelKey: 'settings.title', to: { name: 'settings' } })
            crumbs.push({ id: 'settings-streaming-youtube', labelKey: 'youtube.callbackTitle' })
            break
        case 'streaming': {
            crumbs.push({ id: 'streaming', labelKey: 'streaming.title' })
            const service = streamingServices.find((entry) => entry.id === route.params.service)
            if (service) {
                crumbs.push({ id: streamingNodeId(service.id), labelKey: service.nameKey })
            }
            break
        }
        case 'admin-track-files':
            crumbs.push({ id: 'admin', labelKey: 'admin.title', to: { name: 'admin' } })
            crumbs.push({
                id: 'admin-files',
                labelKey: adminPageTitles['admin-files'],
                to: { name: 'admin-files' },
            })
            if (detailTitle) {
                crumbs.push({
                    id: route.name,
                    labelKey: adminPageTitles['admin-files'],
                    label: detailTitle,
                })
            }
            break
        case 'admin-review-track':
            crumbs.push({ id: 'admin', labelKey: 'admin.title', to: { name: 'admin' } })
            crumbs.push({
                id: 'admin-review',
                labelKey: adminPageTitles['admin-review'],
                to: { name: 'admin-review' },
            })
            if (detailTitle) {
                crumbs.push({
                    id: route.name,
                    labelKey: adminPageTitles['admin-review'],
                    label: detailTitle,
                })
            }
            break
        case 'admin-own-album':
        case 'admin-own-album-new':
            crumbs.push({ id: 'admin', labelKey: 'admin.title', to: { name: 'admin' } })
            crumbs.push({
                id: 'admin-organize',
                labelKey: adminPageTitles['admin-organize'],
                to: { name: 'admin-organize' },
            })
            if (route.name === 'admin-own-album-new') {
                crumbs.push({ id: route.name, labelKey: 'ownAlbums.newTitle' })
            } else if (detailTitle) {
                crumbs.push({ id: route.name, labelKey: 'ownAlbums.title', label: detailTitle })
            }
            break
        case 'admin-library':
        case 'admin-files':
        case 'admin-organize':
        case 'admin-review':
        case 'admin-jobs':
        case 'admin-cache':
        case 'admin-services':
        case 'admin-transcoding':
        case 'admin-backups':
        case 'admin-trash':
        case 'admin-import-folder':
        case 'admin-themes':
        case 'admin-users':
            crumbs.push({ id: 'admin', labelKey: 'admin.title', to: { name: 'admin' } })
            crumbs.push({ id: route.name, labelKey: adminPageTitles[route.name] })
            break
        case 'recap':
            crumbs.push({ id: 'recap', labelKey: 'recap.title' })
            break
        case 'statistics':
        case 'shared-recaps':
            crumbs.push(recapCrumb)
            crumbs.push({ id: route.name, labelKey: recapPageTitles[route.name] })
            break
        case 'shared-recap':
            crumbs.push(recapCrumb)
            crumbs.push({
                id: 'shared-recaps',
                labelKey: recapPageTitles['shared-recaps'],
                to: { name: 'shared-recaps' },
            })
            if (detailTitle) {
                crumbs.push({
                    id: route.name,
                    labelKey: recapPageTitles['shared-recaps'],
                    label: detailTitle,
                })
            }
            break
        case 'not-found':
            crumbs.push({ id: 'not-found', labelKey: 'notFound.title' })
            break
    }

    return crumbs.map((crumb, index) =>
        index === crumbs.length - 1
            ? {
                  id: crumb.id,
                  labelKey: crumb.labelKey,
                  ...(crumb.label ? { label: crumb.label } : {}),
              }
            : crumb,
    )
}

/** Message key of the page title: the last crumb (detail pages show their name instead). */
export function pageTitleKey(route: RouteInfo): string {
    const crumbs = buildBreadcrumb(route)
    return crumbs[crumbs.length - 1]?.labelKey ?? 'app.name'
}

/** Id of the sidebar tree node that belongs to the current page. */
export function activeTreeId(route: RouteInfo): string | undefined {
    if (route.name === 'library-section') {
        return findLibrarySection(route.params.section)?.id
    }

    if (typeof route.name === 'string' && route.name in detailSections) {
        return detailSections[route.name]
    }

    switch (route.name) {
        case 'streaming':
            return typeof route.params.service === 'string'
                ? streamingNodeId(route.params.service)
                : undefined
        case 'playlists':
            return 'playlists'
        case 'playlists-new':
            return 'create-playlist'
        case 'playlists-recently-played':
            return 'recently-played'
        case 'playlist':
            return typeof route.params.id === 'string' ? playlistNodeId(route.params.id) : undefined
        case 'smart-playlists-new':
            return 'playlists'
        case 'recap':
            return 'recap'
        case 'statistics':
            return 'statistics'
        case 'shared-recaps':
        case 'shared-recap':
            return 'shared-recaps'
        case 'smart-playlist':
        case 'smart-playlist-edit':
            return typeof route.params.id === 'string'
                ? smartPlaylistNodeId(route.params.id)
                : undefined
        default:
            return undefined
    }
}
