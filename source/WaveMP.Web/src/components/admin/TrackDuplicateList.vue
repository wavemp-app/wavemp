<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { TrackDistinction, TrackDuplicate } from '@/api/generated/schema'
import { distinctionKey, distinctionToken, mergeKindKey, mergeKindToken } from '@/admin/trackMerges'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { useFormat } from '@/composables/useFormat'
import { durationSeconds, mediaKey } from '@/library/presentation'

/**
 * The possible duplicates of a song, each with "Merge" and "Not the same song", or the songs
 * marked as "not the same song" as it, each with "Undo". Every entry links to its song and names
 * its artist, album, length and media; a duplicate also its folder and base name and the kind of
 * merge, a marked song why and when it was marked.
 */
const props = withDefaults(
    defineProps<{
        duplicates?: readonly TrackDuplicate[]
        distinctions?: readonly TrackDistinction[]
        /** Accessible name of the list. */
        label: string
        /** The song that is marked or unmarked right now; all buttons wait for it. */
        busyId?: string | null
    }>(),
    { duplicates: () => [], distinctions: () => [], busyId: null },
)

const emit = defineEmits<{
    merge: [trackId: string]
    markDistinct: [trackId: string]
    unmarkDistinct: [trackId: string]
}>()

const { t } = useI18n()
const format = useFormat()

function details(song: TrackDuplicate | TrackDistinction): string[] {
    const seconds = durationSeconds(song.durationMilliseconds)
    return [
        song.artistName ?? '',
        song.albumTitle ?? '',
        seconds === null ? '' : format.duration(seconds),
        t(mediaKey(song)),
    ].filter((value) => value !== '')
}

function state(token: string, trackId: string): string {
    return props.busyId === trackId ? `${token} busy` : token
}
</script>

<template>
    <ul data-part="duplicate-list" :aria-label="label">
        <li
            v-for="duplicate in duplicates"
            :key="duplicate.trackId"
            data-part="duplicate-item"
            :data-state="state(mergeKindToken(duplicate.mergeKind), duplicate.trackId)"
        >
            <span data-part="duplicate-info">
                <BaseLink
                    data-item="duplicate-track"
                    :to="{ name: 'library-track', params: { id: duplicate.trackId } }"
                >
                    {{ duplicate.title }}
                </BaseLink>
                <span data-part="file-path">
                    {{ duplicate.directoryPath ? `${duplicate.directoryPath}/` : ''
                    }}{{ duplicate.baseName }}
                </span>
                <span data-part="file-meta">
                    <span data-part="badge" :data-state="mergeKindToken(duplicate.mergeKind)">
                        <span data-part="label">{{ t(mergeKindKey(duplicate.mergeKind)) }}</span>
                    </span>
                    <span
                        v-for="(detail, index) in details(duplicate)"
                        :key="index"
                        data-part="label"
                    >
                        {{ detail }}
                    </span>
                </span>
            </span>
            <span data-part="duplicate-actions">
                <BaseButton
                    data-item="merge-tracks"
                    icon="merge-songs"
                    :label="t('trackMerge.merge')"
                    :disabled="busyId !== null"
                    @click="emit('merge', duplicate.trackId)"
                />
                <BaseButton
                    data-item="mark-distinct"
                    icon="mark-distinct"
                    :label="t('trackMerge.markDistinct')"
                    :disabled="busyId !== null"
                    @click="emit('markDistinct', duplicate.trackId)"
                />
            </span>
        </li>
        <li
            v-for="distinction in distinctions"
            :key="distinction.trackId"
            data-part="duplicate-item"
            :data-state="state(distinctionToken(distinction.origin), distinction.trackId)"
        >
            <span data-part="duplicate-info">
                <BaseLink
                    data-item="duplicate-track"
                    :to="{ name: 'library-track', params: { id: distinction.trackId } }"
                >
                    {{ distinction.title }}
                </BaseLink>
                <span data-part="file-meta">
                    <span data-part="badge" :data-state="distinctionToken(distinction.origin)">
                        <span data-part="label">{{ t(distinctionKey(distinction.origin)) }}</span>
                    </span>
                    <span
                        v-for="(detail, index) in details(distinction)"
                        :key="index"
                        data-part="label"
                    >
                        {{ detail }}
                    </span>
                    <span data-part="label" data-item="marked-at">
                        {{ format.date(distinction.markedAt) }}
                    </span>
                </span>
            </span>
            <span data-part="duplicate-actions">
                <BaseButton
                    data-item="unmark-distinct"
                    icon="unmark-distinct"
                    :label="t('trackMerge.unmarkDistinct')"
                    :disabled="busyId !== null"
                    @click="emit('unmarkDistinct', distinction.trackId)"
                />
            </span>
        </li>
    </ul>
</template>
