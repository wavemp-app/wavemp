<script setup lang="ts">
import { ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ApiKeyPermission } from '@/api/generated/schema'
import { problemCodeOf, statusOf, validationErrorsOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import ApiKeyPermissionFields from '@/components/profiles/ApiKeyPermissionFields.vue'
import { validationMessagesByField } from '@/i18n/validation'
import { useApiKeysStore } from '@/stores/apiKeys'

/**
 * Creates a personal API key: a name and the permissions the profile may grant (the server names
 * them). Emits the key itself once it is created, so the settings show it this once.
 */
const emit = defineEmits<{
    created: [key: string]
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const apiKeys = useApiKeysStore()
const formId = useId()

/** Longest name of a key, as the server checks it. */
const nameMaxLength = 100

const name = ref('')
const selected = ref<ApiKeyPermission[]>([])
const nameError = ref<string | undefined>(undefined)
const permissionsError = ref<string | undefined>(undefined)
const error = ref<string | null>(null)
const saving = ref(false)

watch(open, (value) => {
    if (value) {
        name.value = ''
        selected.value = ['ReadLibrary']
        nameError.value = undefined
        permissionsError.value = undefined
        error.value = null
    }
})

function report(failure: unknown): void {
    if (problemCodeOf(failure) === 'apikey.limit_reached') {
        error.value = t('apiKeys.errors.limitReached')
    } else if (statusOf(failure) === 400) {
        const messages = validationMessagesByField(
            validationErrorsOf(failure),
            { name: 'name', permissions: 'permissions' } as const,
            (key, parameters) => t(key, parameters),
            (field) =>
                field === 'permissions'
                    ? { keys: { min_items: 'apiKeys.errors.noPermission' } }
                    : {},
        )
        nameError.value = messages.name
        permissionsError.value = messages.permissions
        error.value = t('apiKeys.errors.invalid')
    } else {
        error.value = t('apiKeys.errors.createFailed')
    }
}

async function save(): Promise<void> {
    if (saving.value) {
        return
    }

    saving.value = true
    nameError.value = undefined
    permissionsError.value = undefined
    error.value = null
    try {
        const key = await apiKeys.create(name.value.trim(), selected.value)
        open.value = false
        emit('created', key)
    } catch (failure) {
        report(failure)
    } finally {
        saving.value = false
    }
}
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="create-api-key"
        :title="t('apiKeys.createDialog.title')"
    >
        <form
            :id="formId"
            data-part="form"
            data-item="create-api-key"
            novalidate
            @submit.prevent="save"
        >
            <BaseAlert v-if="error" tone="error" :message="error" />
            <BaseTextField
                v-model="name"
                data-field="api-key-name"
                :label="t('apiKeys.createDialog.name')"
                :hint="t('apiKeys.createDialog.nameHint')"
                :error="nameError"
                :maxlength="nameMaxLength"
                autocomplete="off"
                required
            />
            <ApiKeyPermissionFields
                v-model="selected"
                :permissions="apiKeys.grantable"
                :error="permissionsError"
                @update:model-value="permissionsError = undefined"
            />
        </form>
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                type="submit"
                variant="primary"
                data-item="confirm-create-api-key"
                :form="formId"
                :label="t('apiKeys.createDialog.create')"
                :disabled="saving"
            />
        </template>
    </BaseDialog>
</template>
