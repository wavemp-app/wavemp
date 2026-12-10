<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ImportedPlaylist, PlaylistImportPreview } from '@/api/generated/schema'
import { problemCodeOf, statusOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import PlaylistImportPlaylists from './PlaylistImportPlaylists.vue'
import PlaylistImportResults from './PlaylistImportResults.vue'
import PlaylistImportSource from './PlaylistImportSource.vue'
import { useFormat } from '@/composables/useFormat'
import { importPlaylists, previewPlaylistImport } from '@/playlists/importApi'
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

/**
 * Imports playlists from a file (dialog playlist-import): an M3U or M3U8 playlist, the CSV of an
 * export tool or the library XML of a music app, chosen or dropped. The server reads the file and
 * tells for every song whether the library has it; the profile then picks the playlists and their
 * names. Songs without file become wanted songs at their place: shown greyed out, never played,
 * and filled in by a later scan that finds their file. Nothing is stored before "Import".
 */
const emit = defineEmits<{
    /** The playlists were created. */
    imported: [playlists: ImportedPlaylist[]]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const format = useFormat()

/** choose (no file yet), reading, preview, importing, done (the playlists were created). */
type ImportState = 'choose' | 'reading' | 'preview' | 'importing' | 'done'

const state = ref<ImportState>('choose')
const fileName = ref('')
const preview = ref<PlaylistImportPreview | null>(null)
const choices = ref<ImportChoice[]>([])
const failure = ref<string | null>(null)
const showNameErrors = ref(false)
const imported = ref<ImportedPlaylist[]>([])
/** Counts the previews, so the list of a new file starts anew. */
const previewKey = ref(0)
let generation = 0

const busy = computed(() => state.value === 'reading' || state.value === 'importing')
const chosen = computed(() => choices.value.filter((choice) => choice.include).length)
const importLabel = computed(() =>
    state.value === 'importing'
        ? t('playlistImport.importing')
        : t('playlistImport.import', { count: format.number(chosen.value) }),
)

function reset(): void {
    generation++
    state.value = 'choose'
    fileName.value = ''
    preview.value = null
    choices.value = []
    failure.value = null
    showNameErrors.value = false
    imported.value = []
}

/** Sends the file to the server, which reads it and compares its songs with the library. */
async function read(file: File): Promise<void> {
    failure.value = null
    if (file.size > maxPlaylistFileBytes) {
        failure.value = t('playlistImport.errors.tooLarge')
        return
    }

    const current = ++generation
    state.value = 'reading'
    try {
        const result = await previewPlaylistImport(await file.arrayBuffer(), file.name)
        if (current !== generation) {
            return
        }

        if (!result) {
            failure.value = t('playlistImport.errors.previewFailed')
            state.value = 'choose'
            return
        }

        preview.value = result
        choices.value = initialChoices(result)
        fileName.value = file.name
        previewKey.value++
        state.value = 'preview'
    } catch (error) {
        if (current === generation) {
            failure.value =
                statusOf(error) === 413
                    ? t('playlistImport.errors.tooLarge')
                    : t(previewFailureKey(problemCodeOf(error)))
            state.value = 'choose'
        }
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
    }
})
</script>

<template>
    <BaseDialog v-model:open="open" data-item="playlist-import" :title="t('playlistImport.title')">
        <div data-part="playlist-import" :data-state="state" :aria-busy="busy ? 'true' : undefined">
            <template v-if="state === 'choose' || state === 'reading'">
                <p data-part="form-note">{{ t('playlistImport.hint') }}</p>
                <PlaylistImportSource :reading="state === 'reading'" @choose="read" />
                <BaseAlert v-if="failure" tone="error" :message="failure" />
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
                    v-if="state === 'preview' || state === 'importing'"
                    data-item="other-playlist-file"
                    :label="t('playlistImport.otherFile')"
                    :disabled="busy"
                    @click="reset"
                />
                <BaseButton :label="t('actions.cancel')" @click="open = false" />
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
