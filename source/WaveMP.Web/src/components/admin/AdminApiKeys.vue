<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ApiKey } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import ApiKeyList from '@/components/profiles/ApiKeyList.vue'
import ApiKeyRevokeDialog from '@/components/profiles/ApiKeyRevokeDialog.vue'
import { useAdminApiKeysStore } from '@/stores/adminApiKeys'
import { useUsersStore } from '@/stores/users'

/**
 * The personal API keys of all profiles on the page of the profiles: the admin sees every key with
 * its profile and revokes keys after a confirmation. The list follows the profiles: a profile that
 * is deleted takes its keys along, a new name shows at its keys.
 */
const { t } = useI18n()
const apiKeys = useAdminApiKeysStore()
const users = useUsersStore()

const revoking = ref<ApiKey | null>(null)
const busy = ref<string | null>(null)
const message = ref<{ tone: 'error' | 'success'; text: string } | null>(null)

const revokeOpen = computed({
    get: () => revoking.value !== null,
    set: (value: boolean) => {
        if (!value) {
            revoking.value = null
        }
    },
})

async function revoke(): Promise<void> {
    const key = revoking.value
    if (!key || busy.value !== null) {
        return
    }

    busy.value = key.id
    message.value = null
    try {
        await apiKeys.revoke(key.id)
        message.value = {
            tone: 'success',
            text: t('apiKeys.admin.revoked', { name: key.name, profile: key.profile.name }),
        }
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

watch(
    () => users.users,
    () => {
        if (apiKeys.status === 'ready') {
            void apiKeys.refresh()
        }
    },
)

onMounted(() => {
    void apiKeys.load()
})
</script>

<template>
    <BaseAlert v-if="message" :tone="message.tone" :message="message.text" />
    <template v-if="apiKeys.status === 'error'">
        <BaseAlert tone="error" :message="t('apiKeys.admin.loadError')" />
        <div data-part="view-actions">
            <BaseButton data-item="retry" :label="t('library.retry')" @click="apiKeys.load()" />
        </div>
    </template>
    <p v-else-if="apiKeys.status !== 'ready'" data-part="form-note" aria-busy="true">
        {{ t('apiKeys.loading') }}
    </p>
    <ApiKeyList
        v-else
        :keys="apiKeys.keys"
        :label="t('apiKeys.admin.list')"
        :empty-text="t('apiKeys.admin.empty')"
        show-profile
        :busy="busy"
        @revoke="revoking = $event"
    />
    <ApiKeyRevokeDialog
        v-model:open="revokeOpen"
        :api-key="revoking"
        :busy="busy !== null"
        @confirm="revoke"
    />
</template>
