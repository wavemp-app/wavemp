<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type {
    MappedSong,
    PlaylistField,
    PlaylistImportPreset,
    PlaylistMapping,
    TableDelimiter,
} from '@/api/generated/schema'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseList, { type ListGroup, type ListRowBase } from '@/components/base/BaseList.vue'
import BaseSegmentedControl from '@/components/base/BaseSegmentedControl.vue'
import BaseSelect from '@/components/base/BaseSelect.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import { useFormat } from '@/composables/useFormat'
import { durationSeconds } from '@/library/presentation'
import {
    columnHeading,
    delimiterLabelKey,
    fieldLabelKey,
    isPersonalPreset,
    noPreset,
    playlistFields,
    problemMessageOf,
    sampleRows,
    tableDelimiters,
    withField,
    withPreset,
    withTable,
    type MappingChoice,
} from '@/playlists/mapping'

/**
 * The mapping of a table (CSV, TSV or JSON) of the playlist import: on the desktop the columns of
 * the file with a field below each (two thirds) beside the first songs as the mapping reads them
 * (one third), on phones one above the other. The server reads the table, detects presets and
 * proposes the fields; every change asks it for a new live preview (change). A preset applies its
 * fields in one step, and the user can save the mapping as a personal preset.
 */
const props = withDefaults(
    defineProps<{
        mapping: PlaylistMapping
        /** The presets of the profile: shipped ones, then personal ones. */
        presets: readonly PlaylistImportPreset[]
        /** The server reads the table again with a changed mapping. */
        updating?: boolean
        disabled?: boolean
        /** Saving or deleting a preset. */
        savingPreset?: boolean
        /** Message of the last save or deletion of a preset. */
        presetMessage?: string
        presetError?: string
    }>(),
    {
        updating: false,
        disabled: false,
        savingPreset: false,
        presetMessage: undefined,
        presetError: undefined,
    },
)

const emit = defineEmits<{
    /** The user changed the mapping: the dialog asks the server for a new preview. */
    change: [choice: MappingChoice]
    /** Save the current mapping under this name as a personal preset. */
    'save-preset': [name: string]
    'delete-preset': [id: string]
}>()

const { t } = useI18n()
const format = useFormat()
const setupTitleId = useId()
const previewTitleId = useId()

const presetName = ref('')
const presetNameError = ref<string | undefined>(undefined)

const detected = computed(() => new Set(props.mapping.detectedPresets.map((preset) => preset.id)))

const presetOptions = computed(() => [
    { value: noPreset, label: t('playlistImport.mapping.noPreset') },
    ...props.presets.map((preset) => ({
        value: preset.id,
        label: detected.value.has(preset.id)
            ? t('playlistImport.mapping.presetDetected', { name: preset.name })
            : preset.name,
    })),
])

const presetValue = computed({
    get: () => props.mapping.presetId ?? noPreset,
    set: (value: string) => emit('change', withPreset(props.mapping, value)),
})

const selectedPreset = computed(() =>
    props.presets.find((preset) => preset.id === props.mapping.presetId),
)

const detectedNames = computed(() =>
    props.mapping.detectedPresets.map((preset) => preset.name).join(', '),
)

const delimiterOptions = computed(() =>
    tableDelimiters.map((delimiter) => ({
        value: delimiter,
        label: t(delimiterLabelKey(delimiter)),
        item: delimiter.toLowerCase(),
    })),
)

const delimiterValue = computed({
    get: () => props.mapping.delimiter ?? '',
    set: (value: string) =>
        emit('change', withTable(props.mapping, { delimiter: value as TableDelimiter })),
})

const hasHeader = computed({
    get: () => props.mapping.hasHeader,
    set: (value: boolean) => emit('change', withTable(props.mapping, { hasHeader: value })),
})

const fieldOptions = computed(() =>
    playlistFields.map((field) => ({ value: field, label: t(fieldLabelKey(field)) })),
)

const headings = computed(() =>
    props.mapping.columns.map((column, index) =>
        columnHeading(column, index, (key, values) => t(key, values)),
    ),
)

const samples = computed(() => sampleRows(props.mapping.columns))

const problems = computed(() =>
    props.mapping.problems.map((problem) => {
        const message = problemMessageOf(problem)
        return t(message.key, { field: message.field ? t(fieldLabelKey(message.field)) : '' })
    }),
)

function setField(key: string, field: string): void {
    emit('change', withField(props.mapping, key, field as PlaylistField))
}

interface SongRow extends ListRowBase {
    readonly index: number
    readonly song: MappedSong
}

const showPlaylist = computed(() => props.mapping.playlistCount > 1)

const listColumns = computed(() => [
    { id: 'number', label: t('list.columns.number') },
    { id: 'title', label: t('list.columns.title') },
    { id: 'duration', label: t('list.columns.duration') },
    ...(showPlaylist.value
        ? [{ id: 'playlist', label: t('playlistImport.mapping.playlistColumn') }]
        : []),
])

const groups = computed<ListGroup<SongRow>[]>(() => [
    {
        id: 'songs',
        rows: props.mapping.songs.map((song, index) => ({ id: String(index), index, song })),
    },
])

// One plain list without group details, so it takes the whole width of its column.
const listState = computed(() =>
    [
        'ungrouped',
        props.mapping.songs.length === 0 ? 'placeholder' : undefined,
        props.updating ? 'busy' : undefined,
    ]
        .filter(Boolean)
        .join(' '),
)

function songDuration(song: MappedSong): string {
    const seconds = durationSeconds(song.durationMilliseconds)
    return seconds === null ? '' : format.duration(seconds)
}

function songSubtitle(song: MappedSong): string {
    return [song.artists.join(', '), song.album ?? ''].filter((part) => part !== '').join(' · ')
}

function savePreset(): void {
    const name = presetName.value.trim()
    if (name === '') {
        presetNameError.value = t('playlistImport.mapping.presetNameRequired')
        return
    }

    presetNameError.value = undefined
    emit('save-preset', name)
}

watch(
    () => props.presetMessage,
    (message) => {
        if (message) {
            presetName.value = ''
        }
    },
)
</script>

<template>
    <div
        data-part="import-mapping"
        :data-state="updating ? 'updating' : 'ready'"
        :data-table="mapping.delimiter ? 'delimited' : 'json'"
        :aria-busy="updating ? 'true' : undefined"
    >
        <section data-part="mapping-setup" :aria-labelledby="setupTitleId">
            <h3 :id="setupTitleId" data-part="section-title">
                {{ t('playlistImport.mapping.title') }}
            </h3>
            <div data-part="mapping-options">
                <BaseSelect
                    v-model="presetValue"
                    data-field="mapping-preset"
                    :label="t('playlistImport.mapping.preset')"
                    :options="presetOptions"
                    :disabled="disabled"
                />
                <BaseButton
                    v-if="isPersonalPreset(selectedPreset)"
                    data-item="delete-import-preset"
                    :label="t('playlistImport.mapping.deletePreset')"
                    :disabled="disabled || savingPreset"
                    @click="emit('delete-preset', selectedPreset!.id)"
                />
                <template v-if="mapping.delimiter">
                    <BaseSegmentedControl
                        v-model="delimiterValue"
                        item="table-delimiter"
                        :label="t('playlistImport.mapping.delimiter')"
                        :options="delimiterOptions"
                        :disabled="disabled"
                    />
                    <BaseCheckbox
                        v-model="hasHeader"
                        data-field="table-header"
                        :label="t('playlistImport.mapping.hasHeader')"
                        :disabled="disabled"
                    />
                </template>
            </div>
            <p v-if="detectedNames" data-part="form-note" data-item="detected-presets">
                {{ t('playlistImport.mapping.detected', { names: detectedNames }) }}
            </p>
            <p data-part="form-note" data-item="mapping-hint">
                {{ t('playlistImport.mapping.hint') }}
            </p>
            <div
                data-part="mapping-table-scroll"
                role="region"
                tabindex="0"
                :aria-label="t('playlistImport.mapping.columnsLabel')"
            >
                <table data-part="mapping-table">
                    <thead>
                        <tr data-part="mapping-table-row" data-state="header">
                            <th
                                v-for="(column, index) in mapping.columns"
                                :key="column.key"
                                scope="col"
                                data-part="mapping-table-heading"
                                :data-column="column.key"
                                :data-field="column.field"
                                :data-state="column.field === 'Ignore' ? 'ignored' : 'mapped'"
                            >
                                <BaseSelect
                                    :model-value="column.field"
                                    data-field="column-field"
                                    :label="headings[index] ?? column.key"
                                    :options="fieldOptions"
                                    :disabled="disabled"
                                    @update:model-value="setField(column.key, $event)"
                                />
                            </th>
                        </tr>
                    </thead>
                    <tbody>
                        <tr
                            v-for="(row, rowIndex) in samples"
                            :key="rowIndex"
                            data-part="mapping-table-row"
                            data-state="sample"
                        >
                            <td
                                v-for="(value, index) in row"
                                :key="mapping.columns[index]?.key ?? index"
                                data-part="mapping-table-cell"
                                :data-column="mapping.columns[index]?.key"
                                :data-state="
                                    mapping.columns[index]?.field === 'Ignore'
                                        ? 'ignored'
                                        : 'mapped'
                                "
                            >
                                {{ value }}
                            </td>
                        </tr>
                    </tbody>
                </table>
            </div>
            <BaseAlert
                v-for="(problem, index) in problems"
                :key="index"
                data-item="mapping-problem"
                tone="error"
                :message="problem"
            />
            <form data-part="mapping-save" @submit.prevent="savePreset">
                <BaseTextField
                    v-model="presetName"
                    data-field="import-preset-name"
                    :label="t('playlistImport.mapping.presetName')"
                    :maxlength="100"
                    :disabled="disabled || savingPreset"
                    :error="presetNameError ?? presetError"
                    :hint="t('playlistImport.mapping.presetNameHint')"
                />
                <BaseButton
                    type="submit"
                    data-item="save-import-preset"
                    :label="t('playlistImport.mapping.savePreset')"
                    :disabled="disabled || savingPreset || !mapping.canImport"
                />
            </form>
            <BaseAlert
                v-if="presetMessage"
                data-item="import-preset-saved"
                tone="success"
                :message="presetMessage"
            />
        </section>
        <section
            data-part="mapping-preview"
            :data-state="showPlaylist ? 'several-playlists' : 'one-playlist'"
            :aria-labelledby="previewTitleId"
        >
            <h3 :id="previewTitleId" data-part="section-title">
                {{ t('playlistImport.mapping.preview') }}
            </h3>
            <p data-part="form-note" data-item="mapping-counts">
                {{
                    t('playlistImport.mapping.counts', {
                        songs: format.number(mapping.songCount),
                        playlists: format.number(mapping.playlistCount),
                    })
                }}
            </p>
            <BaseList
                :columns="listColumns"
                :groups="groups"
                :label="t('playlistImport.mapping.preview')"
                :state="listState"
            >
                <template #cell="{ row, column }">
                    <template v-if="column.id === 'number'">
                        {{ format.number(row.index + 1) }}
                    </template>
                    <template v-else-if="column.id === 'title'">
                        <span data-part="label">{{ row.song.title }}</span>
                        <span data-part="list-subtitle">{{ songSubtitle(row.song) }}</span>
                    </template>
                    <template v-else-if="column.id === 'duration'">
                        {{ songDuration(row.song) }}
                    </template>
                    <template v-else-if="column.id === 'playlist'">
                        {{ row.song.playlist }}
                    </template>
                </template>
            </BaseList>
        </section>
    </div>
</template>
