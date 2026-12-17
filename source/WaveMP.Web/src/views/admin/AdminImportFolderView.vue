<script setup lang="ts">
import { onMounted, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ImportFolderStatus as ImportFolderStatusData } from '@/api/generated/schema'
import { checkImportFolder, getImportFolder } from '@/admin/importFolderApi'
import AdminNav from '@/components/admin/AdminNav.vue'
import ImportFolderSettingsForm from '@/components/admin/ImportFolderSettingsForm.vue'
import ImportFolderStatus from '@/components/admin/ImportFolderStatus.vue'
import BaseAlert, { type AlertTone } from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'

/**
 * Admin page of the watched import folder: whether it takes files (with what to do when it is
 * missing or read-only), how many of its files wait or lie in _failed, the button that has the
 * server look into it now, and its settings. The files themselves are listed with the uploads on
 * the import page.
 */
const { t } = useI18n()
const statusTitleId = useId()
const settingsTitleId = useId()

const status = ref<ImportFolderStatusData | null>(null)
const loadState = ref<'loading' | 'ready' | 'error'>('loading')
const checking = ref(false)
const message = ref<{ text: string; tone: AlertTone } | null>(null)

async function load(): Promise<void> {
    try {
        status.value = (await getImportFolder()) ?? null
        loadState.value = 'ready'
    } catch {
        loadState.value = 'error'
    }
}

async function check(): Promise<void> {
    checking.value = true
    message.value = null
    try {
        await checkImportFolder()
        message.value = { text: t('adminImportFolder.checkStarted'), tone: 'success' }
    } catch {
        message.value = { text: t('adminImportFolder.checkError'), tone: 'error' }
    } finally {
        checking.value = false
    }

    await load()
}

onMounted(load)
</script>

<template>
    <div
        data-part="view"
        data-view="admin-import-folder"
        :aria-busy="loadState === 'loading' || undefined"
    >
        <AdminNav />
        <section data-part="section" data-item="status" :aria-labelledby="statusTitleId">
            <h2 :id="statusTitleId" data-part="section-title">
                {{ t('adminImportFolder.statusTitle') }}
            </h2>
            <p data-part="form-note">{{ t('adminImportFolder.intro') }}</p>
            <template v-if="loadState === 'error'">
                <BaseAlert tone="error" :message="t('adminImportFolder.loadError')" />
                <div data-part="view-actions">
                    <BaseButton data-item="retry" :label="t('library.retry')" @click="load()" />
                </div>
            </template>
            <ImportFolderStatus
                v-else-if="status"
                :status="status"
                :checking="checking"
                @check="check"
            />
            <BaseAlert v-if="message" :tone="message.tone" :message="message.text" />
            <p data-part="form-note">
                {{ t('adminImportFolder.listHint') }}
                <BaseLink :to="{ name: 'import' }" data-item="open-imports">{{
                    t('adminImportFolder.openImports')
                }}</BaseLink>
            </p>
        </section>
        <section data-part="section" data-item="settings" :aria-labelledby="settingsTitleId">
            <h2 :id="settingsTitleId" data-part="section-title">
                {{ t('adminImportFolder.settingsTitle') }}
            </h2>
            <ImportFolderSettingsForm @saved="load()" />
        </section>
    </div>
</template>
