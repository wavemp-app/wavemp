<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ApiKey } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import ApiKeyCreateDialog from '@/components/profiles/ApiKeyCreateDialog.vue'
import ApiKeyList from '@/components/profiles/ApiKeyList.vue'
import ApiKeyRevokeDialog from '@/components/profiles/ApiKeyRevokeDialog.vue'
import { useApiKeysStore } from '@/stores/apiKeys'

/**
 * The personal API keys of the current profile on the settings page: external tools use the API
 * with a key instead of a profile selection. A new key is shown once after it is created, with a
 * button that copies it and one that hides it for good; keys can be revoked after a confirmation.
 */
const { t } = useI18n()
const apiKeys = useApiKeysStore()

const createOpen = ref(false)
const newKey = ref<string | null>(null)
const copied = ref(false)
const revoking = ref<ApiKey | null>(null)
const busy = ref<string | null>(null)
const message = ref<{ tone: 'error' | 'success'; text: string } | null>(null)

const ready = computed(() => apiKeys.status === 'ready')
const revokeOpen = computed({
    get: () => revoking.value !== null,
    set: (value: boolean) => {
        if (!value) {
            revoking.value = null
        }
    },
})

function openCreate(): void {
    message.value = null
    createOpen.value = true
}

function onCreated(key: string): void {
    newKey.value = key
    copied.value = false
}

/** Removes the new key from the page; it cannot be shown again. */
function hideKey(): void {
    newKey.value = null
    copied.value = false
}

async function copyKey(): Promise<void> {
    if (!newKey.value) {
        return
    }

    try {
        await navigator.clipboard.writeText(newKey.value)
        copied.value = true
    } catch {
        message.value = { tone: 'error', text: t('apiKeys.errors.copyFailed') }
    }
}

async function revoke(): Promise<void> {
    const key = revoking.value
    if (!key || busy.value !== null) {
        return
    }

    busy.value = key.id
    message.value = null
    try {
        await apiKeys.revoke(key.id)
        message.value = { tone: 'success', text: t('apiKeys.revoked', { name: key.name }) }
    } catch (failure) {
        const text =
            problemCodeOf(failure) === 'apikey.not_found'
                ? t('apiKeys.errors.notFound')
                : t('apiKeys.errors.revokeFailed')
        message.value = { tone: 'error', text }
    } finally {
        busy.value = null
        revoking.value = null
    }
}

onMounted(() => {
    void apiKeys.load()
})
</script>

<template>
    <BaseAlert v-if="message" :tone="message.tone" :message="message.text" />
    <template v-if="apiKeys.status === 'error'">
        <BaseAlert tone="error" :message="t('apiKeys.loadError')" />
        <div data-part="view-actions">
            <BaseButton data-item="retry" :label="t('library.retry')" @click="apiKeys.load()" />
        </div>
    </template>
    <p v-else-if="!ready" data-part="form-note" aria-busy="true">{{ t('apiKeys.loading') }}</p>
    <template v-else>
        <template v-if="newKey">
            <dl data-part="stat-list" data-item="new-api-key">
                <div data-part="stat-item" data-field="api-key-secret">
                    <dt data-part="label">{{ t('apiKeys.newKey') }}</dt>
                    <dd data-part="stat-value">{{ newKey }}</dd>
                </div>
            </dl>
            <p data-part="form-note" data-item="api-key-once" role="status">
                {{ copied ? t('apiKeys.copied') : t('apiKeys.newKeyHint') }}
            </p>
        </template>
        <div data-part="view-actions">
            <BaseButton
                v-if="newKey"
                data-item="copy-api-key"
                :label="t('apiKeys.copy')"
                @click="copyKey"
            />
            <BaseButton
                v-if="newKey"
                data-item="hide-api-key"
                :label="t('apiKeys.hide')"
                @click="hideKey"
            />
            <BaseButton
                data-item="create-api-key"
                icon="add"
                :label="t('apiKeys.create')"
                :disabled="busy !== null"
                @click="openCreate"
            />
        </div>
        <ApiKeyList
            :keys="apiKeys.keys"
            :label="t('apiKeys.list')"
            :empty-text="t('apiKeys.empty')"
            :busy="busy"
            @revoke="revoking = $event"
        />
    </template>
    <ApiKeyCreateDialog v-model:open="createOpen" @created="onCreated" />
    <ApiKeyRevokeDialog
        v-model:open="revokeOpen"
        :api-key="revoking"
        :busy="busy !== null"
        @confirm="revoke"
    />
</template>
