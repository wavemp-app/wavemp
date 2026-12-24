<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import type { ApiKey } from '@/api/generated/schema'
import { apiKeyPermissionPresentation } from '@/apiKeys/presentation'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'

/**
 * Personal API keys as the server lists them: name, the start of the key, what it allows, when it
 * was created and last used, and the button that revokes it. With `showProfile` (the
 * administration) every key also names its profile.
 */
const props = withDefaults(
    defineProps<{
        keys: ApiKey[]
        label: string
        emptyText: string
        showProfile?: boolean
        busy?: string | null
    }>(),
    { showProfile: false, busy: null },
)

const emit = defineEmits<{
    revoke: [key: ApiKey]
}>()

const { t } = useI18n()
const format = useFormat()

function dateTime(value: string): string {
    return format.date(value, { dateStyle: 'medium', timeStyle: 'short' })
}

function lastUsed(key: ApiKey): string {
    return key.lastUsedAt
        ? t('apiKeys.lastUsed', { date: dateTime(key.lastUsedAt) })
        : t('apiKeys.neverUsed')
}
</script>

<template>
    <div v-if="props.keys.length === 0" data-part="empty-state">
        <p data-part="empty-state-text">{{ emptyText }}</p>
    </div>
    <ul v-else data-part="api-key-list" :aria-label="label">
        <li
            v-for="key in props.keys"
            :key="key.id"
            data-part="api-key-item"
            :data-state="busy === key.id ? 'busy' : undefined"
        >
            <div data-part="api-key-info">
                <span data-part="api-key-name">{{ key.name }}</span>
                <span data-part="api-key-meta">
                    <span v-if="showProfile" data-part="label" data-field="api-key-profile">{{
                        key.profile.name
                    }}</span>
                    <span data-part="label" data-field="api-key-prefix">{{
                        t('apiKeys.prefix', { prefix: key.prefix })
                    }}</span>
                    <span
                        v-for="permission in key.permissions"
                        :key="permission"
                        data-part="badge"
                        :data-state="apiKeyPermissionPresentation(permission).token"
                    >
                        <span data-part="label">{{
                            t(apiKeyPermissionPresentation(permission).labelKey)
                        }}</span>
                    </span>
                    <span data-part="label" data-field="api-key-created">{{
                        t('apiKeys.created', { date: dateTime(key.createdAt) })
                    }}</span>
                    <span data-part="label" data-field="api-key-last-used">{{
                        lastUsed(key)
                    }}</span>
                </span>
            </div>
            <div data-part="api-key-actions">
                <BaseButton
                    variant="icon"
                    icon="delete"
                    data-item="revoke-api-key"
                    :label="t('apiKeys.revoke', { name: key.name })"
                    :disabled="busy !== null"
                    @click="emit('revoke', key)"
                />
            </div>
        </li>
    </ul>
</template>
