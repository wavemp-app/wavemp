<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ImportFolderSettings } from '@/api/generated/schema'
import { problemCodeOf, validationErrorsOf } from '@/api/problems'
import {
    customImportFolderIntervalKey,
    importDuplicateOptions,
    importFolderIntervalOptions,
    isImportDuplicateHandling,
} from '@/admin/importFolderPresentation'
import { changedSettings } from '@/admin/settingsChanges'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import type { SegmentOption } from '@/components/base/BaseSegmentedControl.vue'
import BaseSegmentedField from '@/components/base/BaseSegmentedField.vue'
import BaseSelect, { type SelectOption } from '@/components/base/BaseSelect.vue'
import { useSettingsLock } from '@/composables/useSettingsLock'
import { validationMessagesByField } from '@/i18n/validation'
import { useImportFolderSettingsStore } from '@/stores/importFolderSettings'

type Field = 'interval' | 'duplicates'

/**
 * Settings of the import folder: whether it is watched, how often it is looked into and what
 * happens to a file whose song is already in the library. Saving sends only the changed values,
 * so settings changed elsewhere since the page was loaded stay as they are.
 */
const emit = defineEmits<{
    saved: []
}>()

const { t } = useI18n()
const store = useImportFolderSettingsStore()

const enabled = ref(true)
const interval = ref('')
const duplicates = ref<string>('Review')
const saving = ref(false)
const saved = ref(false)
const failed = ref(false)
const invalid = ref<Partial<Record<Field, string>>>({})
/** Locked until the settings are loaded, so a loaded value never replaces what was chosen. */
const locked = useSettingsLock(saving, () => !!store.settings)

function show(settings: ImportFolderSettings | null): void {
    if (!settings) {
        return
    }

    enabled.value = settings.enabled
    interval.value = String(settings.pollingIntervalSeconds)
    duplicates.value = settings.duplicateHandling
}

const intervalOptions = computed<SelectOption[]>(() => {
    const offered = importFolderIntervalOptions.map((option) => ({
        value: String(option.seconds),
        label: t(option.labelKey),
    }))
    if (interval.value && !offered.some((option) => option.value === interval.value)) {
        offered.push({
            value: interval.value,
            label: t(customImportFolderIntervalKey, { seconds: interval.value }),
        })
    }

    return offered
})

const duplicateOptions = computed<SegmentOption[]>(() =>
    importDuplicateOptions.map((option) => ({
        value: option.value,
        item: option.item,
        label: t(option.labelKey),
    })),
)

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
                changedSettings(store.settings, {
                    enabled: enabled.value,
                    pollingIntervalSeconds: Number(interval.value),
                    duplicateHandling: isImportDuplicateHandling(duplicates.value)
                        ? duplicates.value
                        : 'Review',
                }),
            ),
        )
        saved.value = true
        emit('saved')
    } catch (error) {
        const messages = validationMessagesByField(
            validationErrorsOf(error),
            { pollingIntervalSeconds: 'interval', duplicateHandling: 'duplicates' },
            (key, parameters) => t(key, parameters),
            () => ({ keys: { out_of_range: 'adminImportFolder.errors.interval' } }),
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
        <BaseAlert tone="error" :message="t('adminImportFolder.settingsLoadError')" />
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
        <BaseCheckbox
            v-model="enabled"
            data-field="import-folder-enabled"
            :label="t('adminImportFolder.enabled')"
            :hint="t('adminImportFolder.enabledHint')"
            :disabled="locked"
        />
        <BaseSelect
            v-model="interval"
            data-field="import-folder-interval"
            :label="t('adminImportFolder.interval')"
            :options="intervalOptions"
            :hint="t('adminImportFolder.intervalHint')"
            :error="invalid.interval"
            :disabled="locked"
        />
        <BaseSegmentedField
            v-model="duplicates"
            data-field="import-folder-duplicates"
            item="import-duplicates"
            :label="t('adminImportFolder.duplicatesLabel')"
            :options="duplicateOptions"
            :hint="t('adminImportFolder.duplicatesHint')"
            :error="invalid.duplicates"
            :disabled="locked"
        />
        <BaseAlert v-if="saved" tone="success" :message="t('adminImportFolder.saved')" />
        <BaseAlert v-if="failed" tone="error" :message="t('adminImportFolder.saveError')" />
        <div data-part="view-actions">
            <BaseButton
                type="submit"
                variant="primary"
                :label="t('adminImportFolder.save')"
                :disabled="locked"
            />
        </div>
    </form>
</template>
