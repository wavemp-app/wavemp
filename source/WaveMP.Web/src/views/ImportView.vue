<script setup lang="ts">
import { computed, onMounted, onUnmounted, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Import } from '@/api/generated/schema'
import BaseAlert, { type AlertTone } from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseSegmentedControl, {
    type SegmentOption,
} from '@/components/base/BaseSegmentedControl.vue'
import ImportDropZone from '@/components/imports/ImportDropZone.vue'
import ImportList from '@/components/imports/ImportList.vue'
import ImportRefusalList from '@/components/imports/ImportRefusalList.vue'
import LoadMore from '@/components/library/LoadMore.vue'
import { useDevicesStore } from '@/stores/devices'
import { useImportsStore } from '@/stores/imports'
import { useSessionStore } from '@/stores/session'

/**
 * Page of the import of audio and video files (profiles with the permission ImportFiles): files
 * dropped or chosen are uploaded one after the other; the server checks them, puts them into the
 * library after the layout template and lists the new songs in the review. The list shows every
 * import with its state, live through the device hub; admins see those of every profile or only
 * their own, and files of the watched import folder, which the admin page of the import folder
 * sets up.
 */
const { t } = useI18n()
const imports = useImportsStore()
const session = useSessionStore()
const devices = useDevicesStore()
const uploadTitleId = useId()
const listTitleId = useId()

const busy = ref<string | null>(null)
const message = ref<{ text: string; tone: AlertTone } | null>(null)

const scopeOptions = computed<SegmentOption[]>(() => [
    { value: 'all', item: 'all', label: t('imports.scopes.all') },
    { value: 'mine', item: 'mine', label: t('imports.scopes.mine') },
])
const scope = computed({
    get: (): string => (imports.mine ? 'mine' : 'all'),
    set: (value: string) => void imports.setMine(value === 'mine'),
})

function choose(files: File[]): void {
    message.value = null
    void imports.upload(files)
}

const removeMessages: Record<'notFound' | 'inProgress' | 'error', string> = {
    notFound: 'imports.removeNotFound',
    inProgress: 'imports.removeInProgress',
    error: 'imports.removeError',
}

async function remove(item: Import): Promise<void> {
    busy.value = item.id
    message.value = null
    const result = await imports.remove(item.id)
    busy.value = null
    if (result !== 'deleted') {
        message.value = { text: t(removeMessages[result], { name: item.fileName }), tone: 'error' }
    }
}

let stopListening: (() => void) | null = null

onMounted(() => {
    stopListening = devices.onImportChanged(imports.applyChange)
    if (imports.status !== 'ready') {
        void imports.load()
    }
})

onUnmounted(() => stopListening?.())
</script>

<template>
    <div
        data-part="view"
        data-view="media-import"
        :aria-busy="imports.status === 'loading' || undefined"
    >
        <section data-part="section" data-item="upload" :aria-labelledby="uploadTitleId">
            <h2 :id="uploadTitleId" data-part="section-title">{{ t('imports.uploadTitle') }}</h2>
            <p data-part="form-note">{{ t('imports.intro') }}</p>
            <p v-if="session.isAdmin" data-part="form-note" data-item="import-folder">
                {{ t('imports.folderHint') }}
                <BaseLink :to="{ name: 'admin-import-folder' }" data-item="open-import-folder">{{
                    t('imports.openFolder')
                }}</BaseLink>
            </p>
            <ImportDropZone :busy="imports.busy" @choose="choose" />
            <p v-if="imports.waiting > 0" data-part="form-note" data-item="waiting">
                {{ t('imports.waiting', { count: imports.waiting }) }}
            </p>
            <ImportRefusalList
                v-if="imports.refused.length > 0"
                :refused="imports.refused"
                @dismiss="imports.dismissRefused"
            />
        </section>
        <section data-part="section" data-item="imports" :aria-labelledby="listTitleId">
            <h2 :id="listTitleId" data-part="section-title">{{ t('imports.listTitle') }}</h2>
            <BaseSegmentedControl
                v-if="session.isAdmin"
                v-model="scope"
                item="import-scope"
                :label="t('imports.scopeLabel')"
                :options="scopeOptions"
            />
            <BaseAlert v-if="message" :tone="message.tone" :message="message.text" />
            <div v-if="imports.status === 'error'" data-part="empty-state">
                <p data-part="empty-state-title">{{ t('imports.loadError') }}</p>
                <BaseButton :label="t('library.retry')" @click="imports.load()" />
            </div>
            <div
                v-else-if="imports.status === 'ready' && imports.items.length === 0"
                data-part="empty-state"
            >
                <p data-part="empty-state-title">{{ t('imports.empty') }}</p>
            </div>
            <template v-else-if="imports.items.length > 0">
                <ImportList
                    :items="imports.items"
                    :stopped="imports.stopped"
                    :busy="busy"
                    :loading="imports.status === 'loading'"
                    @remove="remove"
                />
                <LoadMore
                    v-if="imports.hasMore"
                    :loading="imports.loadingMore"
                    @load="imports.loadMore()"
                />
            </template>
        </section>
    </div>
</template>
