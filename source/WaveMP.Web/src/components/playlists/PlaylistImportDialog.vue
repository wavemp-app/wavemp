<script setup lang="ts">
import { computed, onBeforeUnmount, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type {
    ImportedPlaylist,
    PlaylistImportPreset,
    PlaylistImportPreview,
    PlaylistFileFormat,
    PlaylistMapping,
} from '@/api/generated/schema'
import { problemCodeOf, statusOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import PlaylistImportMapping from './PlaylistImportMapping.vue'
import PlaylistImportPlaylists from './PlaylistImportPlaylists.vue'
import PlaylistImportResults from './PlaylistImportResults.vue'
import PlaylistImportSource from './PlaylistImportSource.vue'
import { useFormat } from '@/composables/useFormat'
import {
    deletePlaylistImportPreset,
    deletePlaylistUpload,
    importPlaylists,
    listPlaylistImportPresets,
    previewPlaylistMapping,
    previewPlaylistUploadImport,
    savePlaylistImportPreset,
    uploadPlaylistFile,
} from '@/playlists/importApi'
import {
    formatLabelKey,
    importBodyOf,
    importFailureKey,
    initialChoices,
    maxPlaylistFileBytes,
    nameProblemOf,
    previewFailureKey,
    type ImportChoice,
} from '@/playlists/imports'
import {
    choiceOf,
    mappingFailureKey,
    mappingRequestOf,
    type MappingChoice,
} from '@/playlists/mapping'

/**
 * Imports playlists from a file (dialog playlist-import): a playlist (M3U, M3U8, WPL, ZPL, ASX,
 * PLS, B4S, XSPF, JSPF), a table of an export tool (CSV, TSV, JSON) or the library XML of a music
 * app, chosen or dropped. The file is uploaded once; for a table the profile first maps its
 * columns to the fields of a song with a live preview (or picks a preset), a playlist goes
 * straight on. The server then tells for every song whether the library has it; the profile picks
 * the playlists and their names. Songs without file become wanted songs at their place: shown
 * greyed out, never played, and filled in by a later scan that finds their file. Nothing is stored
 * before "Import" (except a preset the profile saves).
 */
const emit = defineEmits<{
    /** The playlists were created. */
    imported: [playlists: ImportedPlaylist[]]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const format = useFormat()

/**
 * choose (no file yet), reading, mapping (the columns of a table), previewing (the server compares
 * the mapped songs with the library), preview, importing, done (the playlists were created).
 */
type ImportState =
    'choose' | 'reading' | 'mapping' | 'previewing' | 'preview' | 'importing' | 'done'

const state = ref<ImportState>('choose')
const fileName = ref('')
const preview = ref<PlaylistImportPreview | null>(null)
const choices = ref<ImportChoice[]>([])
const failure = ref<string | null>(null)
const showNameErrors = ref(false)
const imported = ref<ImportedPlaylist[]>([])
/** Counts the previews, so the list of a new file starts anew. */
const previewKey = ref(0)
/** The upload on the server, while the dialog needs it. */
const uploadId = ref<string | null>(null)
const uploadFormat = ref<PlaylistFileFormat | null>(null)
/** The mapping of a table; null for a playlist file. */
const mapping = ref<PlaylistMapping | null>(null)
const mappingUpdating = ref(false)
const presets = ref<PlaylistImportPreset[]>([])
const savingPreset = ref(false)
const presetMessage = ref<string | undefined>(undefined)
const presetError = ref<string | undefined>(undefined)
let generation = 0
let mappingGeneration = 0

const busy = computed(
    () => state.value === 'reading' || state.value === 'previewing' || state.value === 'importing',
)
const chosen = computed(() => choices.value.filter((choice) => choice.include).length)
const importLabel = computed(() =>
    state.value === 'importing'
        ? t('playlistImport.importing')
        : t('playlistImport.import', { count: format.number(chosen.value) }),
)

/** Forgets the upload on the server; a failure only lets it expire there later. */
function forgetUpload(): void {
    const id = uploadId.value
    uploadId.value = null
    if (id) {
        deletePlaylistUpload(id).catch(() => undefined)
    }
}

function reset(): void {
    generation++
    mappingGeneration++
    forgetUpload()
    mapping.value = null
    uploadFormat.value = null
    mappingUpdating.value = false
    presetMessage.value = undefined
    presetError.value = undefined
    state.value = 'choose'
    fileName.value = ''
    preview.value = null
    choices.value = []
    failure.value = null
    showNameErrors.value = false
    imported.value = []
}

function readFailure(error: unknown): string {
    return statusOf(error) === 413
        ? t('playlistImport.errors.tooLarge')
        : t(previewFailureKey(problemCodeOf(error)))
}

/**
 * Uploads the file; the server reads it. A table goes to its mapping, a playlist straight to the
 * preview of the import.
 */
async function read(file: File): Promise<void> {
    failure.value = null
    if (file.size > maxPlaylistFileBytes) {
        failure.value = t('playlistImport.errors.tooLarge')
        return
    }

    forgetUpload()
    const current = ++generation
    state.value = 'reading'
    try {
        const upload = await uploadPlaylistFile(await file.arrayBuffer(), file.name)
        if (current !== generation) {
            if (upload) {
                deletePlaylistUpload(upload.id).catch(() => undefined)
            }
            return
        }

        if (!upload) {
            failure.value = t('playlistImport.errors.previewFailed')
            state.value = 'choose'
            return
        }

        uploadId.value = upload.id
        uploadFormat.value = upload.format
        fileName.value = file.name
        if (upload.mapping) {
            mapping.value = upload.mapping
            state.value = 'mapping'
            await loadPresets()
            return
        }

        mapping.value = null
        await previewImport(current, null)
    } catch (error) {
        if (current === generation) {
            failure.value = readFailure(error)
            state.value = 'choose'
        }
    }
}

async function loadPresets(): Promise<void> {
    try {
        presets.value = await listPlaylistImportPresets()
    } catch {
        // Without the list the profile maps the columns itself; detected presets still apply.
        presets.value = []
    }
}

/** The songs of the upload (mapped with the choice, for a table) compared with the library. */
async function previewImport(current: number, choice: MappingChoice | null): Promise<void> {
    const id = uploadId.value
    if (!id) {
        return
    }

    const result = await previewPlaylistUploadImport(id, choice ? mappingRequestOf(choice) : {})
    if (current !== generation) {
        return
    }

    if (!result) {
        throw new Error('The preview of the import is missing.')
    }

    preview.value = result
    choices.value = initialChoices(result)
    previewKey.value++
    state.value = 'preview'
}

/** The user changed the mapping: the server reads the table again for the live preview. */
async function changeMapping(choice: MappingChoice): Promise<void> {
    const id = uploadId.value
    if (!id || state.value !== 'mapping') {
        return
    }

    const current = ++mappingGeneration
    mappingUpdating.value = true
    failure.value = null
    presetMessage.value = undefined
    presetError.value = undefined
    try {
        const result = await previewPlaylistMapping(id, mappingRequestOf(choice))
        if (current === mappingGeneration && result) {
            mapping.value = result
        }
    } catch (error) {
        if (current === mappingGeneration) {
            mappingFailed(error)
        }
    } finally {
        if (current === mappingGeneration) {
            mappingUpdating.value = false
        }
    }
}

/** A refused mapping keeps the view; an upload the server forgot starts the dialog anew. */
function mappingFailed(error: unknown): void {
    const code = problemCodeOf(error)
    if (code === 'playlist.upload_not_found') {
        reset()
    }

    failure.value = t(mappingFailureKey(code))
}

/** On from the mapping to the preview of the import. */
async function continueToPreview(): Promise<void> {
    if (state.value !== 'mapping' || !mapping.value?.canImport) {
        return
    }

    const current = ++generation
    mappingGeneration++
    mappingUpdating.value = false
    state.value = 'previewing'
    failure.value = null
    try {
        await previewImport(current, choiceOf(mapping.value))
    } catch (error) {
        if (current === generation) {
            state.value = 'mapping'
            if (problemCodeOf(error) === 'playlist.upload_not_found') {
                reset()
            }

            failure.value = readFailure(error)
        }
    }
}

function backToMapping(): void {
    if (state.value === 'preview' && mapping.value) {
        failure.value = null
        showNameErrors.value = false
        state.value = 'mapping'
    }
}

async function savePreset(name: string): Promise<void> {
    const id = uploadId.value
    if (!id || !mapping.value) {
        return
    }

    savingPreset.value = true
    presetMessage.value = undefined
    presetError.value = undefined
    try {
        const preset = await savePlaylistImportPreset(
            id,
            name,
            mappingRequestOf(choiceOf(mapping.value)),
        )
        await loadPresets()
        presetMessage.value = t('playlistImport.mapping.presetSaved', {
            name: preset?.name ?? name,
        })
        if (preset) {
            const message = presetMessage.value
            await changeMapping({ ...choiceOf(mapping.value), presetId: preset.id, columns: null })
            presetMessage.value = message
        }
    } catch (error) {
        presetError.value = t(mappingFailureKey(problemCodeOf(error)))
    } finally {
        savingPreset.value = false
    }
}

async function deletePreset(presetId: string): Promise<void> {
    if (!mapping.value) {
        return
    }

    savingPreset.value = true
    presetError.value = undefined
    try {
        await deletePlaylistImportPreset(presetId)
        await loadPresets()
        await changeMapping({ ...choiceOf(mapping.value), presetId: null })
        presetMessage.value = t('playlistImport.mapping.presetDeleted')
    } catch (error) {
        presetError.value = t(mappingFailureKey(problemCodeOf(error)))
    } finally {
        savingPreset.value = false
    }
}

async function confirm(): Promise<void> {
    if (state.value !== 'preview' || !preview.value || chosen.value === 0) {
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

watch(open, (isOpen) => {
    if (isOpen) {
        reset()
    } else {
        generation++
        mappingGeneration++
        forgetUpload()
    }
})

onBeforeUnmount(forgetUpload)
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="playlist-import"
        :data-state="state"
        :title="t('playlistImport.title')"
    >
        <div data-part="playlist-import" :data-state="state" :aria-busy="busy ? 'true' : undefined">
            <template v-if="state === 'choose' || state === 'reading'">
                <p data-part="form-note">{{ t('playlistImport.hint') }}</p>
                <PlaylistImportSource :reading="state === 'reading'" @choose="read" />
                <BaseAlert v-if="failure" tone="error" :message="failure" />
            </template>
            <template v-else-if="(state === 'mapping' || state === 'previewing') && mapping">
                <p data-part="form-note" data-item="playlist-file">
                    {{
                        t('playlistImport.tableSummary', {
                            name: fileName,
                            format: t(formatLabelKey(uploadFormat)),
                            count: format.number(mapping.rowCount),
                        })
                    }}
                </p>
                <BaseAlert v-if="failure" tone="error" :message="failure" />
                <PlaylistImportMapping
                    :mapping="mapping"
                    :presets="presets"
                    :updating="mappingUpdating"
                    :disabled="busy"
                    :saving-preset="savingPreset"
                    :preset-message="presetMessage"
                    :preset-error="presetError"
                    @change="changeMapping"
                    @save-preset="savePreset"
                    @delete-preset="deletePreset"
                />
            </template>
            <template v-else-if="state === 'preview' || state === 'importing'">
                <p data-part="form-note" data-item="playlist-file">
                    {{
                        t('playlistImport.fileSummary', {
                            name: fileName,
                            format: t(formatLabelKey(preview?.format)),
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
                    v-if="(state === 'preview' || state === 'importing') && mapping"
                    data-item="back-to-mapping"
                    :label="t('playlistImport.backToMapping')"
                    :disabled="busy"
                    @click="backToMapping"
                />
                <BaseButton
                    v-if="state !== 'choose' && state !== 'reading'"
                    data-item="other-playlist-file"
                    :label="t('playlistImport.otherFile')"
                    :disabled="busy"
                    @click="reset"
                />
                <BaseButton :label="t('actions.cancel')" @click="open = false" />
                <BaseButton
                    v-if="state === 'mapping' || state === 'previewing'"
                    data-item="continue-import"
                    variant="primary"
                    :label="
                        state === 'previewing'
                            ? t('playlistImport.comparing')
                            : t('playlistImport.continue')
                    "
                    :disabled="busy || mappingUpdating || !mapping?.canImport"
                    @click="continueToPreview"
                />
                <BaseButton
                    v-if="state === 'preview' || state === 'importing'"
                    data-item="import-playlists"
                    variant="primary"
                    :label="importLabel"
                    :disabled="busy || chosen === 0"
                    @click="confirm"
                />
            </template>
        </template>
    </BaseDialog>
</template>
