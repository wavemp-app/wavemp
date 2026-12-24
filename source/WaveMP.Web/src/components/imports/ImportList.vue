<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { Import } from '@/api/generated/schema'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import { useFormat } from '@/composables/useFormat'
import {
    importErrorKey,
    importStageKey,
    importStatusPresentation,
    isImportRunning,
    uploadedShare,
} from '@/imports/presentation'

/**
 * The imports with their file name, the place in the library, status and step, where a file of
 * the import folder came from and where it went when it was not imported, why one was rejected,
 * a possible duplicate, the match found online, size and time; uploads with their progress.
 * Every import can be removed from the list (an upload is canceled) unless the server processes
 * it right now.
 */
withDefaults(
    defineProps<{
        items: readonly Import[]
        /** Ids of uploads that stopped in this browser. */
        stopped?: ReadonlySet<string>
        /** Id of the import that is being removed. */
        busy?: string | null
        /** Shown while the list loads again. */
        loading?: boolean
    }>(),
    { stopped: () => new Set<string>(), busy: null, loading: false },
)

const emit = defineEmits<{
    remove: [item: Import]
}>()

const { t } = useI18n()
const format = useFormat()

function states(item: Import, busy: string | null, stopped: ReadonlySet<string>): string {
    return [
        importStatusPresentation(item.status).token,
        ...(stopped.has(item.id) ? ['stopped'] : []),
        ...(busy === item.id ? ['busy'] : []),
    ].join(' ')
}

function dateTime(date: string): string {
    return format.date(date, { dateStyle: 'medium', timeStyle: 'short' })
}
</script>

<template>
    <ul
        data-part="media-import-list"
        :aria-label="t('imports.list')"
        :aria-busy="loading ? 'true' : undefined"
    >
        <li
            v-for="item in items"
            :key="item.id"
            data-part="media-import-item"
            :data-kind="item.kind.toLowerCase()"
            :data-origin="item.origin.toLowerCase()"
            :data-state="states(item, busy, stopped)"
        >
            <div data-part="media-import-info">
                <span data-part="media-import-name">{{ item.fileName }}</span>
                <span v-if="item.targetPath" data-part="media-import-path">{{
                    item.targetPath
                }}</span>
                <span data-part="media-import-meta">
                    <span
                        data-part="badge"
                        :data-state="importStatusPresentation(item.status).token"
                    >
                        <span data-part="label">{{
                            t(importStatusPresentation(item.status).labelKey)
                        }}</span>
                    </span>
                    <span
                        v-if="item.status === 'Processing' && importStageKey(item.stage)"
                        data-part="label"
                        data-item="stage"
                        >{{ t(importStageKey(item.stage)!) }}</span
                    >
                    <span v-if="item.origin === 'Folder'" data-part="label" data-item="origin">{{
                        t('imports.fromFolder', { path: item.originPath ?? item.fileName })
                    }}</span>
                    <span v-else-if="item.origin === 'Cd'" data-part="label" data-item="origin">{{
                        t('imports.fromCd')
                    }}</span>
                    <span
                        v-if="importErrorKey(item.errorCode)"
                        data-part="label"
                        data-item="error"
                        >{{ t(importErrorKey(item.errorCode)!) }}</span
                    >
                    <span v-if="item.failedPath" data-part="label" data-item="failed-path">{{
                        t('imports.movedToFailed', { path: item.failedPath })
                    }}</span>
                    <span v-if="stopped.has(item.id)" data-part="label" data-item="stopped">{{
                        t('imports.stopped')
                    }}</span>
                    <span v-if="item.duplicateTrackId" data-part="badge" data-state="duplicate">
                        <span data-part="label">{{ t('imports.possibleDuplicate') }}</span>
                    </span>
                    <span
                        v-if="item.lookup?.status === 'Matched' && item.lookup.score != null"
                        data-part="label"
                        data-item="lookup"
                        >{{ t('imports.lookupMatched', { score: item.lookup.score }) }}</span
                    >
                    <span
                        v-else-if="item.lookup?.status === 'NoMatch'"
                        data-part="label"
                        data-item="lookup"
                        >{{ t('imports.lookupNoMatch') }}</span
                    >
                    <span data-part="label" data-item="size">{{
                        format.fileSize(item.sizeBytes)
                    }}</span>
                    <span data-part="label" data-item="created-at">{{
                        dateTime(item.createdAt)
                    }}</span>
                </span>
                <BaseProgress
                    v-if="item.status === 'Uploading'"
                    :label="t('imports.uploadProgress', { name: item.fileName })"
                    :value="uploadedShare(item)"
                    :value-text="
                        t('imports.uploaded', {
                            received: format.fileSize(item.receivedBytes),
                            size: format.fileSize(item.sizeBytes),
                        })
                    "
                />
                <BaseProgress
                    v-else-if="isImportRunning(item)"
                    :label="t('imports.processing', { name: item.fileName })"
                />
            </div>
            <div data-part="media-import-actions">
                <BaseLink
                    v-if="item.status === 'Imported' && item.trackId"
                    :to="{ name: 'library-track', params: { id: item.trackId } }"
                    data-item="open-track"
                    >{{ t('imports.openTrack') }}</BaseLink
                >
                <BaseButton
                    variant="icon"
                    icon="remove-import"
                    data-item="remove-import"
                    :label="
                        item.status === 'Uploading'
                            ? t('imports.cancel', { name: item.fileName })
                            : t('imports.remove', { name: item.fileName })
                    "
                    :disabled="busy !== null || isImportRunning(item)"
                    @click="emit('remove', item)"
                />
            </div>
        </li>
    </ul>
</template>
