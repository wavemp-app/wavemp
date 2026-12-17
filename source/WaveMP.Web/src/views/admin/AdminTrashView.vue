<script setup lang="ts">
import { computed, onMounted, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrashedFile, TrashedFileSort, TrashSummary } from '@/api/generated/schema'
import {
    deleteTrashedFile,
    emptyTrash,
    getTrashSummary,
    isTrashSort,
    listTrashedFiles,
    restoreTrashedFile,
    trashSorts,
    type TrashDeleteResult,
    type TrashRestoreResult,
} from '@/admin/trashApi'
import AdminNav from '@/components/admin/AdminNav.vue'
import TrashDeleteDialog from '@/components/admin/TrashDeleteDialog.vue'
import TrashEmptyDialog from '@/components/admin/TrashEmptyDialog.vue'
import TrashList from '@/components/admin/TrashList.vue'
import TrashSettingsForm from '@/components/admin/TrashSettingsForm.vue'
import TrashStatus from '@/components/admin/TrashStatus.vue'
import BaseAlert, { type AlertTone } from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseSegmentedControl from '@/components/base/BaseSegmentedControl.vue'
import LoadMore from '@/components/library/LoadMore.vue'
import { usePagedList } from '@/composables/usePagedList'

/**
 * Admin page of the trash of the media folders: the number and size of the files in it, the files
 * themselves (sorted by date, path or size) with restore and delete for good, emptying it after a
 * question that names what is deleted, and how many days files are kept.
 */
const { t } = useI18n()
const statusTitleId = useId()
const filesTitleId = useId()
const settingsTitleId = useId()

const summary = ref<TrashSummary | null>(null)
const summaryStatus = ref<'loading' | 'ready' | 'error'>('loading')
const sort = ref<TrashedFileSort>('TrashedAt')
const busy = ref<string | null>(null)
const emptying = ref(false)
const pendingDelete = ref<TrashedFile | null>(null)
const deleteOpen = ref(false)
const emptyOpen = ref(false)
const message = ref<{ text: string; tone: AlertTone } | null>(null)

const list = usePagedList((offset, limit) => listTrashedFiles({ offset, limit, sort: sort.value }))

const sortOptions = computed(() =>
    trashSorts.map((option) => ({
        value: option.value,
        item: option.item,
        label: t(option.labelKey),
    })),
)
const sortValue = computed({
    get: (): string => sort.value,
    set: (value: string) => {
        if (isTrashSort(value)) {
            sort.value = value
        }
    },
})

async function loadSummary(): Promise<void> {
    try {
        summary.value = (await getTrashSummary()) ?? null
        summaryStatus.value = 'ready'
    } catch {
        summaryStatus.value = 'error'
    }
}

function load(): Promise<unknown> {
    return Promise.all([loadSummary(), list.reload()])
}

const restoreMessages: Record<Exclude<TrashRestoreResult, 'restored'>, string> = {
    notFound: 'adminTrash.restoreNotFound',
    targetExists: 'adminTrash.restoreTargetExists',
    fileMissing: 'adminTrash.restoreFileMissing',
    sourceUnavailable: 'adminTrash.sourceUnavailable',
    error: 'adminTrash.restoreError',
}

const deleteMessages: Record<Exclude<TrashDeleteResult, 'deleted'>, string> = {
    notFound: 'adminTrash.restoreNotFound',
    sourceUnavailable: 'adminTrash.sourceUnavailable',
    error: 'adminTrash.deleteError',
}

async function restore(file: TrashedFile): Promise<void> {
    busy.value = file.id
    message.value = null
    const result = await restoreTrashedFile(file.id)
    busy.value = null
    message.value =
        result === 'restored'
            ? { text: t('adminTrash.restored', { path: file.originalPath }), tone: 'success' }
            : {
                  text: t(restoreMessages[result], { path: file.originalPath }),
                  tone: 'error',
              }
    await load()
}

function askDelete(file: TrashedFile): void {
    pendingDelete.value = file
    deleteOpen.value = true
}

async function confirmDelete(): Promise<void> {
    const file = pendingDelete.value
    if (!file) {
        return
    }

    busy.value = file.id
    message.value = null
    const result = await deleteTrashedFile(file.id)
    busy.value = null
    deleteOpen.value = false
    pendingDelete.value = null
    message.value =
        result === 'deleted'
            ? { text: t('adminTrash.deleted', { path: file.originalPath }), tone: 'success' }
            : { text: t(deleteMessages[result]), tone: 'error' }
    await load()
}

async function confirmEmpty(): Promise<void> {
    emptying.value = true
    message.value = null
    try {
        const result = await emptyTrash()
        const failed = result?.failedCount ?? 0
        message.value =
            failed === 0
                ? { text: t('adminTrash.emptied'), tone: 'success' }
                : {
                      text: t('adminTrash.emptiedPartly', {
                          deleted: result?.deletedCount ?? 0,
                          failed,
                      }),
                      tone: 'info',
                  }
    } catch {
        message.value = { text: t('adminTrash.emptyError'), tone: 'error' }
    } finally {
        emptying.value = false
        emptyOpen.value = false
    }

    await load()
}

watch(sort, () => list.reload())

onMounted(load)
</script>

<template>
    <div
        data-part="view"
        data-view="admin-trash"
        :aria-busy="summaryStatus === 'loading' || undefined"
    >
        <AdminNav />
        <section data-part="section" data-item="status" :aria-labelledby="statusTitleId">
            <h2 :id="statusTitleId" data-part="section-title">
                {{ t('adminTrash.statusTitle') }}
            </h2>
            <template v-if="summaryStatus === 'error'">
                <BaseAlert tone="error" :message="t('adminTrash.loadError')" />
                <div data-part="view-actions">
                    <BaseButton data-item="retry" :label="t('library.retry')" @click="load()" />
                </div>
            </template>
            <TrashStatus
                v-else-if="summary"
                :summary="summary"
                :emptying="emptying"
                @empty="emptyOpen = true"
            />
            <BaseAlert v-if="message" :tone="message.tone" :message="message.text" />
        </section>
        <section data-part="section" data-item="trash" :aria-labelledby="filesTitleId">
            <h2 :id="filesTitleId" data-part="section-title">
                {{ t('adminTrash.filesTitle') }}
            </h2>
            <BaseSegmentedControl
                v-model="sortValue"
                item="trash-sort"
                :label="t('adminTrash.sortLabel')"
                :options="sortOptions"
            />
            <div v-if="list.status.value === 'error'" data-part="empty-state">
                <p data-part="empty-state-title">{{ t('adminTrash.loadError') }}</p>
                <BaseButton :label="t('library.retry')" @click="list.reload()" />
            </div>
            <div
                v-else-if="list.status.value === 'ready' && list.items.value.length === 0"
                data-part="empty-state"
            >
                <p data-part="empty-state-title">{{ t('adminTrash.empty') }}</p>
            </div>
            <template v-else-if="list.items.value.length > 0">
                <TrashList
                    :files="list.items.value"
                    :busy="busy"
                    :loading="list.status.value === 'loading'"
                    @restore="restore"
                    @delete="askDelete"
                />
                <LoadMore
                    v-if="list.hasMore.value"
                    :loading="list.loadingMore.value"
                    @load="list.loadMore()"
                />
            </template>
        </section>
        <section data-part="section" data-item="settings" :aria-labelledby="settingsTitleId">
            <h2 :id="settingsTitleId" data-part="section-title">
                {{ t('adminTrash.settingsTitle') }}
            </h2>
            <TrashSettingsForm @saved="load()" />
        </section>
        <TrashDeleteDialog
            v-model:open="deleteOpen"
            :file="pendingDelete"
            :busy="busy !== null"
            @confirm="confirmDelete"
        />
        <TrashEmptyDialog
            v-model:open="emptyOpen"
            :summary="summary"
            :busy="emptying"
            @confirm="confirmEmpty"
        />
    </div>
</template>
