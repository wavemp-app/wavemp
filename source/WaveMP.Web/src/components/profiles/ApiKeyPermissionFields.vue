<script setup lang="ts">
import { computed, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ApiKeyPermission } from '@/api/generated/schema'
import { apiKeyPermissionPresentation } from '@/apiKeys/presentation'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'

/**
 * The permissions of a new API key: one checkbox per permission the profile may grant (as the
 * server names them, in its order), with an error below them.
 */
const props = withDefaults(
    defineProps<{
        permissions: readonly ApiKeyPermission[]
        error?: string
    }>(),
    { error: undefined },
)

const selected = defineModel<ApiKeyPermission[]>({ default: () => [] })

const { t } = useI18n()
const titleId = useId()

const options = computed(() =>
    props.permissions.map((permission) => ({
        permission,
        presentation: apiKeyPermissionPresentation(permission),
    })),
)

function select(permission: ApiKeyPermission, value: boolean): void {
    const others = selected.value.filter((item) => item !== permission)
    selected.value = value ? [...others, permission] : others
}
</script>

<template>
    <div
        data-part="api-key-permissions"
        role="group"
        :aria-labelledby="titleId"
        :data-state="error ? 'invalid' : undefined"
    >
        <span :id="titleId" data-part="label">{{ t('apiKeys.createDialog.permissions') }}</span>
        <BaseCheckbox
            v-for="option in options"
            :key="option.permission"
            :data-field="`api-key-permission-${option.presentation.token}`"
            :model-value="selected.includes(option.permission)"
            :label="t(option.presentation.labelKey)"
            :hint="t(option.presentation.hintKey)"
            @update:model-value="select(option.permission, $event)"
        />
        <span v-if="error" data-part="field-error" role="alert">
            {{ error }}
        </span>
    </div>
</template>
