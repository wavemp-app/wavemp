import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import { fileBody } from '@/api/fileUpload'
import { type Theme } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'
import { problemCodeOf } from '@/api/problems'
import { themeErrorsOf, type ThemePackageError } from '@/admin/themeErrors'
import { toThemeDefinitions, writeCustomThemes } from '@/themes/custom'
import { customThemes } from '@/themes/themes'

export type ThemesStatus = 'idle' | 'loading' | 'ready' | 'error'

export type ThemeUploadResult =
    | { readonly status: 'installed' | 'replaced'; readonly theme: Theme }
    | { readonly status: 'invalid'; readonly errors: readonly ThemePackageError[] }
    | {
          readonly status:
              'tooLarge' | 'unsupportedFormat' | 'alreadyInstalled' | 'notFound' | 'error'
      }

export type ThemeDeleteResult = 'deleted' | 'notFound' | 'error'

/** Content type of a theme package. */
export const themePackageType = 'application/zip'

/** File types the file picker of an upload offers. */
export const themePackageAccept = '.zip,application/zip,application/x-zip-compressed'

function uploadProblem(error: unknown): ThemeUploadResult {
    switch (problemCodeOf(error)) {
        case 'theme.invalid':
            return { status: 'invalid', errors: themeErrorsOf(error) }
        case 'theme.too_large':
            return { status: 'tooLarge' }
        case 'theme.unsupported_format':
            return { status: 'unsupportedFormat' }
        case 'theme.already_installed':
            return { status: 'alreadyInstalled' }
        case 'theme.not_found':
            return { status: 'notFound' }
        default:
            return { status: 'error' }
    }
}

/**
 * The themes admins uploaded. Every profile loads the list (load), which also fills the theme
 * registry (customThemes) and remembers it for the first paint; admins install, replace and
 * delete themes on the admin page.
 */
export const useThemesStore = defineStore('themes', () => {
    const items = ref<Theme[]>([])
    const status = ref<ThemesStatus>('idle')
    /**
     * Increases with every load, so only the latest one decides the list: the app and the admin
     * page load it at the same time and an upload loads it again, and an older answer that
     * arrives last would bring back a list without the new theme.
     */
    let generation = 0

    function publish(list: Theme[]): void {
        items.value = list
        const definitions = toThemeDefinitions(list)
        customThemes.value = definitions
        writeCustomThemes(definitions)
    }

    async function load(): Promise<void> {
        const current = ++generation
        if (status.value !== 'ready') {
            status.value = 'loading'
        }

        try {
            const loaded = await fetchAllPages(async (offset, limit) => {
                const { data } = await apiClient.GET('/api/v1/themes', {
                    params: { query: { offset, limit } },
                })
                return data
            })
            if (current === generation) {
                publish(loaded)
                status.value = 'ready'
            }
        } catch {
            if (current === generation) {
                status.value = 'error'
            }
        }
    }

    /** Installs a theme package (a ZIP file) as new theme. */
    async function install(content: ArrayBuffer): Promise<ThemeUploadResult> {
        let result: ThemeUploadResult
        try {
            const { data: theme } = await apiClient.POST('/api/v1/themes', {
                ...fileBody(content, 'application/zip'),
            })
            result = theme ? { status: 'installed', theme } : { status: 'error' }
        } catch (error) {
            result = uploadProblem(error)
        }

        await load()
        return result
    }

    /** Replaces an uploaded theme with a new version of its package. */
    async function replace(id: string, content: ArrayBuffer): Promise<ThemeUploadResult> {
        let result: ThemeUploadResult
        try {
            const { data: theme } = await apiClient.PUT('/api/v1/themes/{id}', {
                params: { path: { id } },
                ...fileBody(content, 'application/zip'),
            })
            result = theme ? { status: 'replaced', theme } : { status: 'error' }
        } catch (error) {
            result = uploadProblem(error)
        }

        await load()
        return result
    }

    /** Deletes an uploaded theme; profiles that chose it get the default theme. */
    async function remove(id: string): Promise<ThemeDeleteResult> {
        let result: ThemeDeleteResult
        try {
            await apiClient.DELETE('/api/v1/themes/{id}', { params: { path: { id } } })
            result = 'deleted'
        } catch (error) {
            result = problemCodeOf(error) === 'theme.not_found' ? 'notFound' : 'error'
        }

        await load()
        return result
    }

    return { items, status, load, install, replace, remove }
})
