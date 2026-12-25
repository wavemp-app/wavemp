<script setup lang="ts">
import { computed, onBeforeUnmount, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type {
    ImportedPlaylist,
    PlaylistImportPreview,
    ServicePlaylist,
} from '@/api/generated/schema'
import { problemCodeOf, statusOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import PlaylistImportPlaylists from './PlaylistImportPlaylists.vue'
import PlaylistImportResults from './PlaylistImportResults.vue'
import ServicePlaylistList from './ServicePlaylistList.vue'
import { useFormat } from '@/composables/useFormat'
import { importPlaylists } from '@/playlists/importApi'
import {
    importBodyOf,
    importFailureKey,
    initialChoices,
    nameProblemOf,
    type ImportChoice,
} from '@/playlists/imports'
import { listServicePlaylists, previewServicePlaylists } from '@/playlists/serviceImportApi'
import {
    firstServicePage,
    likedSongsNameKey,
    mergePages,
    nextServicePage,
    serviceImportFailureKey,
    serviceNameKey,
    servicePageSize,
    type ImportService,
    type ServicePageCursor,
} from '@/playlists/serviceImports'
import { useStreamingStore } from '@/stores/streaming'

/**
 * Imports playlists of a streaming service (dialog service-playlist-import): the server lists the
 * playlists of the account (on Spotify with the saved songs first), the profile picks one or more,
 * and the server reads their songs for the same preview as a file. Apple Music signs the user in
 * through MusicKit first. A playlist imported before is updated by the import instead of created
 * again: its songs and their order follow the service. Only metadata is read; no audio.
 */
const props = defineProps<{
    service: ImportService
}>()

const emit = defineEmits<{
    /** The playlists were created or updated. */
    imported: [playlists: ImportedPlaylist[]]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const format = useFormat()
const streaming = useStreamingStore()

/**
 * loading (the first page of playlists or the sign-in), choose, previewing (the server reads the
 * songs), preview, importing, done.
 */
type ServiceImportState = 'loading' | 'choose' | 'previewing' | 'preview' | 'importing' | 'done'

const state = ref<ServiceImportState>('loading')
const playlists = ref<ServicePlaylist[]>([])
const nextPage = ref<ServicePageCursor | null>(null)
const loadingMore = ref(false)
const chosen = reactive(new Set<string>())
const preview = ref<PlaylistImportPreview | null>(null)
const choices = ref<ImportChoice[]>([])
const failure = ref<string | null>(null)
const showNameErrors = ref(false)
const imported = ref<ImportedPlaylist[]>([])
const previewKey = ref(0)
/** The Music User Token of the sign-in to Apple Music, while the dialog is open. */
let userToken: string | undefined
let generation = 0

const serviceName = computed(() => t(serviceNameKey(props.service)))
const busy = computed(
    () =>
        state.value === 'loading' ||
        state.value === 'previewing' ||
        state.value === 'importing' ||
        loadingMore.value,
)
const chosenInPreview = computed(() => choices.value.filter((choice) => choice.include).length)
const importLabel = computed(() =>
    state.value === 'importing'
        ? t('playlistImport.importing')
        : t('playlistImport.import', { count: format.number(chosenInPreview.value) }),
)

function failed(error: unknown): string {
    return statusOf(error) === 413
        ? t('playlistImport.serviceErrors.tooLarge')
        : t(serviceImportFailureKey(problemCodeOf(error)), { service: serviceName.value })
}

function reset(): void {
    generation++
    state.value = 'loading'
    playlists.value = []
    nextPage.value = null
    loadingMore.value = false
    chosen.clear()
    preview.value = null
    choices.value = []
    failure.value = null
    showNameErrors.value = false
    imported.value = []
    userToken = undefined
}

/** The Music User Token of Apple Music; undefined for the other services, null if the sign-in failed. */
async function tokenOf(): Promise<string | undefined | null> {
    if (props.service !== 'apple-music') {
        return undefined
    }

    userToken ??= (await streaming.appleMusicUserToken()) ?? undefined
    return userToken ?? null
}

async function loadPage(cursor: ServicePageCursor): Promise<void> {
    const current = generation
    try {
        const token = await tokenOf()
        if (current !== generation) {
            return
        }

        if (token === null) {
            failure.value = t('playlistImport.serviceErrors.signIn', { service: serviceName.value })
            return
        }

        const page = await listServicePlaylists(
            props.service,
            { ...cursor, limit: servicePageSize[props.service] },
            token,
        )
        if (current !== generation) {
            return
        }

        playlists.value = mergePages(playlists.value, page?.items ?? [])
        nextPage.value = nextServicePage(page)
        failure.value = null
    } catch (error) {
        if (current === generation) {
            failure.value = failed(error)
        }
    }
}

async function start(): Promise<void> {
    reset()
    const current = generation
    await loadPage(firstServicePage)
    if (current === generation && state.value === 'loading') {
        state.value = 'choose'
    }
}

async function loadMore(): Promise<void> {
    if (nextPage.value === null || loadingMore.value) {
        return
    }

    loadingMore.value = true
    try {
        await loadPage(nextPage.value)
    } finally {
        loadingMore.value = false
    }
}

function toggle(playlist: ServicePlaylist, include: boolean): void {
    if (include && playlist.canImport) {
        chosen.add(playlist.id)
    } else {
        chosen.delete(playlist.id)
    }
}

/** The server reads the songs of the chosen playlists and compares them with the library. */
async function compare(): Promise<void> {
    if (state.value !== 'choose' || chosen.size === 0) {
        return
    }

    const current = ++generation
    state.value = 'previewing'
    failure.value = null
    const ids = playlists.value
        .filter((playlist) => chosen.has(playlist.id))
        .map((playlist) => playlist.id)
    try {
        const token = await tokenOf()
        if (token === null) {
            throw new Error('No sign-in')
        }

        const result = await previewServicePlaylists(props.service, ids, token)
        if (current !== generation) {
            return
        }

        if (!result) {
            throw new Error('The preview of the import is missing.')
        }

        preview.value = result
        choices.value = initialChoices(result, t(likedSongsNameKey(props.service)))
        previewKey.value++
        state.value = 'preview'
    } catch (error) {
        if (current === generation) {
            failure.value = failed(error)
            state.value = 'choose'
        }
    }
}

function backToList(): void {
    if (state.value === 'preview') {
        failure.value = null
        showNameErrors.value = false
        state.value = 'choose'
    }
}

async function confirm(): Promise<void> {
    if (state.value !== 'preview' || !preview.value || chosenInPreview.value === 0) {
        return
    }

    showNameErrors.value = true
    if (choices.value.some((choice) => nameProblemOf(choice) !== undefined)) {
        return
    }

    const current = ++generation
    state.value = 'importing'
    failure.value = null
    try {
        const result = await importPlaylists(importBodyOf(preview.value, choices.value))
        if (current !== generation) {
            return
        }

        imported.value = result?.playlists ?? []
        state.value = 'done'
        emit('imported', imported.value)
    } catch (error) {
        if (current === generation) {
            failure.value = t(importFailureKey(problemCodeOf(error)))
            state.value = 'preview'
        }
    }
}

watch(
    open,
    (isOpen) => {
        if (isOpen) {
            void start()
        } else {
            reset()
        }
    },
    { immediate: true },
)

onBeforeUnmount(() => {
    generation++
})
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="service-playlist-import"
        :data-service="service"
        :data-state="state"
        :title="t('playlistImport.fromService', { service: serviceName })"
    >
        <div
            data-part="playlist-import"
            data-variant="service"
            :data-state="state"
            :aria-busy="busy ? 'true' : undefined"
        >
            <template v-if="state === 'loading' || state === 'choose' || state === 'previewing'">
                <p data-part="form-note">
                    {{ t('playlistImport.serviceHint', { service: serviceName }) }}
                </p>
                <BaseProgress
                    v-if="state === 'loading'"
                    :label="t('playlistImport.loadingServicePlaylists')"
                />
                <BaseProgress
                    v-else-if="state === 'previewing'"
                    :label="t('playlistImport.readingServicePlaylists')"
                />
                <BaseAlert v-if="failure" tone="error" :message="failure" />
                <div
                    v-if="failure && state === 'choose' && playlists.length === 0"
                    data-part="view-actions"
                >
                    <BaseButton
                        data-item="retry-service-playlists"
                        :label="t('library.retry')"
                        @click="start"
                    />
                </div>
                <ServicePlaylistList
                    v-if="playlists.length > 0"
                    :playlists="playlists"
                    :chosen="chosen"
                    :service-name="serviceName"
                    :liked-name="t(likedSongsNameKey(service))"
                    :disabled="busy"
                    @toggle="toggle"
                />
                <p
                    v-else-if="state === 'choose' && !failure"
                    data-part="form-note"
                    data-item="no-service-playlists"
                >
                    {{ t('playlistImport.noServicePlaylists') }}
                </p>
                <div v-if="nextPage !== null" data-part="view-actions">
                    <BaseButton
                        data-item="more-service-playlists"
                        :label="t('playlistImport.moreServicePlaylists')"
                        :disabled="busy"
                        @click="loadMore"
                    />
                </div>
            </template>
            <template v-else-if="state === 'preview' || state === 'importing'">
                <p data-part="form-note" data-item="service-summary">
                    {{
                        t('playlistImport.serviceSummary', {
                            service: serviceName,
                            count: format.number(preview?.playlists?.length ?? 0),
                        })
                    }}
                </p>
                <p data-part="form-note" data-item="wanted-hint">
                    {{ t('playlistImport.wantedHint') }}
                </p>
                <BaseAlert v-if="failure" tone="error" :message="failure" />
                <PlaylistImportPlaylists
                    :key="previewKey"
                    v-model:choices="choices"
                    :playlists="preview?.playlists ?? []"
                    :disabled="busy"
                    :show-name-errors="showNameErrors"
                />
            </template>
            <template v-else>
                <BaseAlert
                    tone="success"
                    :message="t('playlistImport.done', { count: format.number(imported.length) })"
                />
                <PlaylistImportResults :items="imported" />
            </template>
        </div>
        <template #footer>
            <BaseButton
                v-if="state === 'done'"
                variant="primary"
                :label="t('dialog.close')"
                @click="open = false"
            />
            <template v-else>
                <BaseButton
                    v-if="state === 'preview' || state === 'importing'"
                    data-item="back-to-service-playlists"
                    :label="t('playlistImport.backToServicePlaylists')"
                    :disabled="busy"
                    @click="backToList"
                />
                <BaseButton :label="t('actions.cancel')" @click="open = false" />
                <BaseButton
                    v-if="state === 'loading' || state === 'choose' || state === 'previewing'"
                    data-item="continue-import"
                    variant="primary"
                    :label="
                        state === 'previewing'
                            ? t('playlistImport.comparing')
                            : t('playlistImport.continue')
                    "
                    :disabled="busy || chosen.size === 0"
                    @click="compare"
                />
                <BaseButton
                    v-if="state === 'preview' || state === 'importing'"
                    data-item="import-playlists"
                    variant="primary"
                    :label="importLabel"
                    :disabled="busy || chosenInPreview === 0"
                    @click="confirm"
                />
            </template>
        </template>
    </BaseDialog>
</template>
