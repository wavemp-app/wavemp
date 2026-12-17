<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { TrashSettings } from '@/api/generated/schema'
import { problemCodeOf, validationErrorsOf } from '@/api/problems'
import { trashRetentionOptions } from '@/admin/presentation'
import { changedSettings } from '@/admin/settingsChanges'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseSelect, { type SelectOption } from '@/components/base/BaseSelect.vue'
import { useFormat } from '@/composables/useFormat'
import { useSettingsLock } from '@/composables/useSettingsLock'
import { validationMessagesByField } from '@/i18n/validation'
import { useTrashSettingsStore } from '@/stores/trashSettings'

/**
 * Settings of the trash: how many days a file stays in it before it is deleted for good. Saving
 * sends only the changed value, so settings changed elsewhere since the page was loaded stay as
 * they are.
 */
const emit = defineEmits<{
    saved: []
}>()

const { t } = useI18n()
const format = useFormat()
const store = useTrashSettingsStore()

const retention = ref('')
const saving = ref(false)
const saved = ref(false)
const failed = ref(false)
const invalid = ref<Partial<Record<'retention', string>>>({})
/** Locked until the settings are loaded, so a loaded value never replaces what was chosen. */
const locked = useSettingsLock(saving, () => !!store.settings)

function show(settings: TrashSettings | null): void {
    if (settings?.retentionDays) {
        retention.value = String(settings.retentionDays)
    }
}

const options = computed<SelectOption[]>(() => {
    const offered = trashRetentionOptions.map((days) => ({
        value: String(days),
        label: format.number(days),
    }))
    if (retention.value && !offered.some((option) => option.value === retention.value)) {
        offered.push({ value: retention.value, label: format.number(Number(retention.value)) })
    }

    return offered
})

async function save(): Promise<void> {
    if (saving.value) {
        return
    }

    saved.value = false
    failed.value = false
    invalid.value = {}
    saving.value = true
    try {
        show(
            await store.update(
                changedSettings(store.settings, { retentionDays: Number(retention.value) }),
            ),
        )
        saved.value = true
        emit('saved')
    } catch (error) {
        const messages = validationMessagesByField(
            validationErrorsOf(error),
            { retentionDays: 'retention' },
            (key, parameters) => t(key, parameters),
            () => ({ keys: { out_of_range: 'adminTrash.errors.retention' } }),
        )
        if (problemCodeOf(error) === 'request.invalid' && Object.keys(messages).length > 0) {
            invalid.value = messages
        } else {
            failed.value = true
        }
    } finally {
        saving.value = false
    }
}

watch(() => store.settings, show)

onMounted(async () => {
    if (!store.settings) {
        await store.load()
    }

    show(store.settings)
})
</script>

<template>
    <template v-if="store.status === 'error' && !store.settings">
        <BaseAlert tone="error" :message="t('adminTrash.settingsLoadError')" />
        <div data-part="view-actions">
            <BaseButton data-item="retry" :label="t('library.retry')" @click="store.load()" />
        </div>
    </template>
    <form
        v-else
        data-part="form"
        :aria-busy="store.status === 'loading' && !store.settings ? 'true' : undefined"
        @submit.prevent="save"
    >
        <BaseSelect
            v-model="retention"
            data-field="trash-retention"
            :label="t('adminTrash.retention')"
            :options="options"
            :hint="t('adminTrash.retentionHint')"
            :error="invalid.retention"
            :disabled="locked"
        />
        <BaseAlert v-if="saved" tone="success" :message="t('adminTrash.saved')" />
        <BaseAlert v-if="failed" tone="error" :message="t('adminTrash.saveError')" />
        <div data-part="view-actions">
            <BaseButton
                type="submit"
                variant="primary"
                :label="t('adminTrash.save')"
                :disabled="locked"
            />
        </div>
    </form>
</template>
