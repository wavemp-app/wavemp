<script setup lang="ts">
import { computed, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrackMerge } from '@/api/generated/schema'
import {
    mergeActionKey,
    mergeActionToken,
    mergeFileChoices,
    mergeKindKey,
    movedData,
} from '@/admin/trackMerges'
import MergeFileChoiceGroup from '@/components/admin/MergeFileChoiceGroup.vue'
import { useFormat } from '@/composables/useFormat'
import { fileKindKey, fileKindToken } from '@/library/presentation'

/**
 * What the server says a merge does: the songs (the one that stays first), the audio file and
 * video to keep where the songs have several, what happens to every file, and the data of the
 * profiles that moves to the song that stays. Without a merge it says that the server is still
 * asked.
 */
const props = withDefaults(
    defineProps<{
        /** The answer of the server; null while it is asked. */
        merge: TrackMerge | null
        /** While the merge is asked again the choices do nothing. */
        busy?: boolean
    }>(),
    { busy: false },
)

const emit = defineEmits<{
    chooseAudio: [fileId: string]
    chooseVideo: [fileId: string]
}>()

const { t } = useI18n()
const format = useFormat()
const audioTitleId = useId()
const videoTitleId = useId()

const audioChoices = computed(() => (props.merge ? mergeFileChoices(props.merge, 'Audio') : []))
const videoChoices = computed(() => (props.merge ? mergeFileChoices(props.merge, 'Video') : []))
const staying = computed(() => props.merge?.tracks.find((track) => track.stays) ?? null)
const moved = computed(() =>
    props.merge
        ? movedData(props.merge).map((entry) => ({
              item: entry.item,
              text: t(entry.key, { count: format.number(entry.count) }),
          }))
        : [],
)
const hasTrash = computed(() => !!props.merge?.files.some((file) => file.action === 'Trash'))
</script>

<template>
    <p v-if="!merge" data-part="merge-status" aria-live="polite">
        {{ t('trackMerge.loading') }}
    </p>
    <template v-else>
        <p data-part="merge-text">
            {{
                t('trackMerge.text', {
                    count: format.number(merge.tracks.length),
                    title: staying?.title ?? '',
                    kind: t(mergeKindKey(merge.kind)),
                })
            }}
        </p>
        <ul data-part="merge-songs" :aria-label="t('trackMerge.songsLabel')">
            <li
                v-for="song in merge.tracks"
                :key="song.trackId"
                data-part="merge-song"
                :data-state="song.stays ? 'stays' : 'merged'"
            >
                <span data-part="label" data-item="title">{{ song.title }}</span>
                <span v-if="song.artistName" data-part="label" data-item="artist">
                    {{ song.artistName }}
                </span>
                <span data-part="badge" :data-state="song.stays ? 'stays' : 'merged'">
                    <span data-part="label">
                        {{ t(song.stays ? 'trackMerge.stays' : 'trackMerge.merged') }}
                    </span>
                </span>
            </li>
        </ul>
        <template v-if="audioChoices.length > 0">
            <h3 :id="audioTitleId" data-part="section-title" data-item="audio">
                {{ t('trackMerge.chooseAudio') }}
            </h3>
            <MergeFileChoiceGroup
                kind="Audio"
                :choices="audioChoices"
                :labelledby="audioTitleId"
                :disabled="busy"
                @choose="(id) => emit('chooseAudio', id)"
            />
        </template>
        <template v-if="videoChoices.length > 0">
            <h3 :id="videoTitleId" data-part="section-title" data-item="video">
                {{ t('trackMerge.chooseVideo') }}
            </h3>
            <MergeFileChoiceGroup
                kind="Video"
                :choices="videoChoices"
                :labelledby="videoTitleId"
                :disabled="busy"
                @choose="(id) => emit('chooseVideo', id)"
            />
        </template>
        <ul data-part="merge-files" :aria-label="t('trackMerge.filesLabel')">
            <li
                v-for="file in merge.files"
                :key="file.id"
                data-part="merge-file"
                :data-state="mergeActionToken(file.action)"
                :data-kind="fileKindToken(file.kind)"
            >
                <span data-part="file-path">{{ file.relativePath }}</span>
                <span
                    v-if="file.action === 'Move' && file.newRelativePath"
                    data-part="merge-file-target"
                >
                    {{ t('trackMerge.newPath', { path: file.newRelativePath }) }}
                </span>
                <span data-part="file-meta">
                    <span data-part="badge" :data-state="fileKindToken(file.kind)">
                        <span data-part="label">{{ t(fileKindKey(file.kind)) }}</span>
                    </span>
                    <span data-part="badge" :data-state="mergeActionToken(file.action)">
                        <span data-part="label">{{ t(mergeActionKey(file.action)) }}</span>
                    </span>
                </span>
            </li>
        </ul>
        <template v-if="moved.length > 0">
            <p data-part="merge-text" data-item="data">{{ t('trackMerge.dataText') }}</p>
            <ul data-part="merge-data" :aria-label="t('trackMerge.dataLabel')">
                <li
                    v-for="entry in moved"
                    :key="entry.item"
                    data-part="merge-data-item"
                    :data-item="entry.item"
                >
                    {{ entry.text }}
                </li>
            </ul>
        </template>
        <p data-part="merge-hint">
            {{ t(hasTrash ? 'trackMerge.trashHint' : 'trackMerge.hint') }}
        </p>
    </template>
</template>
