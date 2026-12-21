<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { AutoOrganizeQueueEntry } from '@/api/generated/schema'
import { clearAutoOrganizeQueue, listAutoOrganizeQueue } from '@/admin/organizeApi'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { usePolling } from '@/composables/usePolling'
import AutoOrganizeQueueList from './AutoOrganizeQueueList.vue'

/**
 * The queue of automatic organizing: the songs waiting to follow the layout template, the next
 * due first (auto-organize-entry with why it waits in data-state and the change that queued it in
 * data-trigger). The list follows the server every few seconds; when songs leave it, "changed"
 * tells the page to load the log again. "Clear queue" leaves every waiting song where it is.
 */
const props = defineProps<{
    /** Whether automatic organizing is on; null while the settings are unknown. */
    enabled: boolean | null
}>()

const emit = defineEmits<{
    changed: []
}>()

const { t } = useI18n()

/** How often the queue follows the server. */
const refreshIntervalMs = 5000
const pageSize = 50
/** Largest page the API sends. */
const maxPageSize = 100

const entries = ref<AutoOrganizeQueueEntry[]>([])
const total = ref(0)
const status = ref<'loading' | 'error' | 'ready'>('loading')
const clearing = ref(false)
const clearFailed = ref(false)
const loadingMore = ref(false)

const hasMore = computed(() => total.value > entries.value.length)
const settingState = computed(() =>
    props.enabled === null ? 'unknown' : props.enabled ? 'on' : 'off',
)

/** Loads the songs shown so far again; songs that left the queue tell the page. */
async function refresh(): Promise<void> {
    const limit = Math.min(maxPageSize, Math.max(pageSize, entries.value.length))
    try {
        const page = await listAutoOrganizeQueue({ offset: 0, limit })
        const before = total.value
        entries.value = page?.items ?? []
        total.value = page?.total ?? 0
        if (status.value === 'ready' && total.value < before) {
            emit('changed')
        }
        status.value = 'ready'
    } catch {
        if (status.value !== 'ready') {
            status.value = 'error'
        }
    }
}

async function more(): Promise<void> {
    loadingMore.value = true
    try {
        const page = await listAutoOrganizeQueue({
            offset: entries.value.length,
            limit: pageSize,
        })
        entries.value = [...entries.value, ...(page?.items ?? [])]
        total.value = page?.total ?? total.value
    } catch {
        // The next refresh shows the queue again.
    } finally {
        loadingMore.value = false
    }
}

async function clear(): Promise<void> {
    clearing.value = true
    clearFailed.value = false
    try {
        await clearAutoOrganizeQueue()
        entries.value = []
        total.value = 0
    } catch {
        clearFailed.value = true
    } finally {
        clearing.value = false
    }
}

function retry(): void {
    status.value = 'loading'
    void refresh()
}

const polling = usePolling(refresh, refreshIntervalMs)

onMounted(async () => {
    await refresh()
    polling.start()
})
</script>

<template>
    <div data-part="auto-organize" :data-state="settingState">
        <p data-part="form-note" data-item="auto-organize-setting" :data-state="settingState">
            <span data-part="label">
                {{
                    enabled
                        ? t('organize.queue.settingOn')
                        : enabled === false
                          ? t('organize.queue.settingOff')
                          : ''
                }}
            </span>
            {{ ' ' }}
            <BaseLink :to="{ name: 'admin-library', hash: '#file-layout' }">
                {{ t('organize.queue.changeSetting') }}
            </BaseLink>
        </p>
        <template v-if="status === 'error'">
            <BaseAlert tone="error" :message="t('organize.queue.loadError')" />
            <div data-part="view-actions">
                <BaseButton data-item="retry" :label="t('library.retry')" @click="retry" />
            </div>
        </template>
        <div
            v-else-if="entries.length === 0 && status === 'ready'"
            data-part="empty-state"
            data-item="auto-organize-queue"
        >
            <p data-part="empty-state-text">{{ t('organize.queue.empty') }}</p>
        </div>
        <AutoOrganizeQueueList v-else :entries="entries" :loading="status === 'loading'" />
        <BaseAlert v-if="clearFailed" tone="error" :message="t('organize.queue.clearError')" />
        <div data-part="view-actions">
            <BaseButton
                v-if="hasMore"
                data-item="more"
                :label="t('organize.queue.more')"
                :disabled="loadingMore"
                @click="more"
            />
            <BaseButton
                data-item="clear-auto-organize-queue"
                icon="clear-queue"
                :label="t('organize.queue.clear')"
                :disabled="clearing || entries.length === 0"
                @click="clear"
            />
        </div>
    </div>
</template>
