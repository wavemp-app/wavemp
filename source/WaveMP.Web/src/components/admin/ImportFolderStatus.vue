<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ImportFolderStatus } from '@/api/generated/schema'
import { runDateTimeFormat } from '@/admin/presentation'
import { importFolderStatePresentation } from '@/admin/importFolderPresentation'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * State of the watched import folder as the server reports it: whether it takes files (a badge
 * and data-state), its path, whether the file system reports new files, how many of its files
 * wait for the import and how many lie in _failed, when it was last looked into, a hint what to
 * do in its state and the button that has the server look into it now.
 */
const props = withDefaults(
    defineProps<{
        status: ImportFolderStatus
        /** Whether the look into the folder is being requested. */
        checking?: boolean
    }>(),
    { checking: false },
)

const emit = defineEmits<{
    check: []
}>()

const { t } = useI18n()
const format = useFormat()

const state = computed(() => importFolderStatePresentation(props.status.state))
const watching = computed(() => props.status.state === 'Watching')

const statistics = computed(() => [
    { id: 'path', labelKey: 'adminImportFolder.stats.path', text: props.status.path },
    {
        id: 'detection',
        labelKey: 'adminImportFolder.stats.detection',
        text: t(
            props.status.fileEvents
                ? 'adminImportFolder.detection.events'
                : 'adminImportFolder.detection.polling',
        ),
    },
    {
        id: 'waiting',
        labelKey: 'adminImportFolder.stats.waiting',
        text: format.number(props.status.waitingCount),
    },
    {
        id: 'failed',
        labelKey: 'adminImportFolder.stats.failed',
        text: format.number(props.status.failedCount),
    },
    {
        id: 'last-check',
        labelKey: 'adminImportFolder.stats.lastCheck',
        text: props.status.lastCheckedAt
            ? format.date(props.status.lastCheckedAt, runDateTimeFormat)
            : t('adminImportFolder.never'),
    },
])
</script>

<template>
    <div data-part="import-folder-status" :data-state="state.token">
        <dl data-part="stat-list" :aria-label="t('adminImportFolder.stats.label')">
            <div data-part="stat-item" data-item="state">
                <dt data-part="label">{{ t('adminImportFolder.stats.state') }}</dt>
                <dd data-part="stat-value">
                    <span data-part="badge" :data-state="state.token">
                        <span data-part="label">{{ t(state.labelKey) }}</span>
                    </span>
                </dd>
            </div>
            <div
                v-for="item in statistics"
                :key="item.id"
                data-part="stat-item"
                :data-item="item.id"
            >
                <dt data-part="label">{{ t(item.labelKey) }}</dt>
                <dd data-part="stat-value">{{ item.text }}</dd>
            </div>
        </dl>
        <span data-part="label" data-item="hint">{{
            t(state.hintKey, { path: status.path })
        }}</span>
        <BaseButton
            data-item="check-import-folder"
            icon="scan"
            :label="t('adminImportFolder.checkNow')"
            :disabled="checking || !watching"
            @click="emit('check')"
        />
    </div>
</template>
