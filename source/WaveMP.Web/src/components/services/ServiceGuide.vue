<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import type { GuideStep, GuideValueName } from '@/serviceKeys/presentation'

/**
 * The step-by-step guide of a service, closed by default: what to do at the service, with links to
 * its official pages (opened in a new tab) and the values of this server to enter there, each with
 * a button that copies it. The value stays visible, so it can also be selected by hand where the
 * browser does not allow copying (e.g. on an address without HTTPS).
 */
const props = withDefaults(
    defineProps<{
        steps: readonly GuideStep[]
        /** Key of the title of the guide. */
        titleKey?: string
        /** The values the steps refer to. */
        values?: Readonly<Partial<Record<GuideValueName, string>>>
    }>(),
    { titleKey: 'services.guide.title', values: () => ({}) },
)

const { t } = useI18n()
const copied = ref<{ name: GuideValueName; state: 'copied' | 'failed' } | null>(null)

async function copy(name: GuideValueName): Promise<void> {
    const value = props.values[name]
    if (!value) {
        return
    }

    try {
        await navigator.clipboard.writeText(value)
        copied.value = { name, state: 'copied' }
    } catch {
        copied.value = { name, state: 'failed' }
    }
}

function copyState(name: GuideValueName): 'copied' | 'failed' | undefined {
    return copied.value?.name === name ? copied.value.state : undefined
}
</script>

<template>
    <details data-part="disclosure" data-item="guide">
        <summary data-part="disclosure-summary">
            <span data-part="label">{{ t(titleKey) }}</span>
        </summary>
        <ol data-part="guide-steps">
            <li
                v-for="(step, index) in steps"
                :key="step.textKey"
                data-part="guide-step"
                :data-index="index + 1"
            >
                <span data-part="label">{{ t(step.textKey) }}</span>
                <a
                    v-if="step.link"
                    data-part="link"
                    :data-item="step.link.item"
                    :href="step.link.url"
                    target="_blank"
                    rel="noopener noreferrer"
                    >{{ t(step.link.labelKey) }}</a
                >
                <span
                    v-if="step.value && values[step.value.name]"
                    data-part="guide-value"
                    :data-field="step.value.name"
                    :data-state="copyState(step.value.name)"
                >
                    <span data-part="label">{{ t(step.value.labelKey) }}</span>
                    <code data-part="guide-value-text">{{ values[step.value.name] }}</code>
                    <BaseButton
                        data-item="copy"
                        icon="copy"
                        :label="t('services.guide.copy', { name: t(step.value.labelKey) })"
                        @click="copy(step.value.name)"
                    />
                    <span v-if="copyState(step.value.name)" data-part="field-hint" role="status">{{
                        copyState(step.value.name) === 'copied'
                            ? t('services.guide.copied')
                            : t('services.guide.copyFailed')
                    }}</span>
                </span>
            </li>
        </ol>
    </details>
</template>
