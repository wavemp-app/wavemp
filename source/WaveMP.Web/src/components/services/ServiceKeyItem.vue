<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import {
    ProblemCodeObject,
    type ExternalService,
    type SaveServiceKey,
    type ServiceKey,
} from '@/api/generated/models'
import { problemCodeOf, validationErrorsOf } from '@/api/problems'
import BaseAlert, { type AlertTone } from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseTextArea from '@/components/base/BaseTextArea.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import ServiceGuide from '@/components/services/ServiceGuide.vue'
import { useFormat } from '@/composables/useFormat'
import { validationMessagesByField } from '@/i18n/validation'
import {
    environmentVariables,
    isSetByEnvironment,
    serviceKeyErrorKey,
    serviceKeyFailure,
    serviceKeyPresentation,
    serviceKeyState,
    serviceKeyStateHintKey,
    serviceKeyStateKey,
    serviceKeyTestResultKey,
    type GuideValueName,
    type ServiceKeyMember,
} from '@/serviceKeys/presentation'
import {
    deleteServiceKey,
    saveServiceKey,
    testServiceKey,
    type ServiceKeyScope,
} from '@/serviceKeys/serviceKeyApi'

/**
 * The keys of one external service of the server or of the profile: what they enable and what happens without them,
 * their state, a step-by-step guide, the fields to enter them and the buttons to save, test and
 * remove them. The fields never show a stored value: they only say that one is saved, and a field
 * left empty keeps it. Keys set by environment variables can be tested but not changed.
 */
type Member = ServiceKeyMember

const props = withDefaults(
    defineProps<{
        service: ExternalService
        /** The state of the keys as the server sent it; undefined while it loads. */
        serviceKey?: ServiceKey
        /** Values of this server the guide asks to enter at the service. */
        values?: Readonly<Partial<Record<GuideValueName, string>>>
        /** Locks the item, e.g. while the page loads. */
        disabled?: boolean
        /** Whose keys: the server's (admin page) or those of the profile (settings). */
        scope?: ServiceKeyScope
    }>(),
    { serviceKey: undefined, values: () => ({}), disabled: false, scope: 'server' },
)

const emit = defineEmits<{
    changed: [key: ServiceKey]
    /** The keys were removed; the page loads their new state. */
    removed: []
}>()

const { t } = useI18n()
const format = useFormat()

const presentation = computed(() => serviceKeyPresentation(props.service))
const name = computed(() => t(presentation.value.nameKey))
const state = computed(() => serviceKeyState(props.serviceKey))
const failure = computed(() => serviceKeyFailure(props.serviceKey))
const environment = computed(() => isSetByEnvironment(props.serviceKey))

const typed = ref<Partial<Record<Member, string>>>({})
const errors = ref<Partial<Record<Member, string>>>({})
const busy = ref<'save' | 'test' | 'remove' | null>(null)
const message = ref<{ tone: AlertTone; text: string } | null>(null)
const locked = computed(() => props.disabled || busy.value !== null)

const fields = computed(() =>
    presentation.value.fields.map((field) => {
        const stored = props.serviceKey?.fields?.find((entry) => entry.field === field.field)
        return {
            ...field,
            isSet: stored?.isSet === true,
            maxLength: stored?.maxLength ?? (field.multiline ? 4096 : 64),
        }
    }),
)

const testedAt = computed(() => {
    const date = props.serviceKey?.testedAt
    return date ? format.date(date, { dateStyle: 'medium', timeStyle: 'short' }) : ''
})

function badgeState(): string {
    return failure.value ? `${state.value} ${failure.value}` : state.value
}

function clearMessages(): void {
    message.value = null
    errors.value = {}
}

/** The typed values, checked like the server does; undefined after an error in a field. */
function valuesToSave(): SaveServiceKey | undefined {
    const values: SaveServiceKey = {}
    const found: Partial<Record<Member, string>> = {}
    for (const field of fields.value) {
        const value = (typed.value[field.member] ?? '').trim()
        if (value === '') {
            if (!field.isSet) {
                found[field.member] = t('services.errors.required')
            }
            continue
        }

        if (!field.pattern.test(value) || value.length > field.maxLength) {
            found[field.member] = t(field.formatKey ?? 'services.errors.format', {
                max: field.maxLength,
            })
            continue
        }

        values[field.member] = value
    }

    if (Object.keys(found).length === 0 && Object.keys(values).length === 0) {
        found[fields.value[0]!.member] = t('services.errors.nothingTyped')
    }

    errors.value = found
    return Object.keys(found).length === 0 ? values : undefined
}

async function save(): Promise<void> {
    if (locked.value || environment.value) {
        return
    }

    clearMessages()
    const values = valuesToSave()
    if (!values) {
        return
    }

    busy.value = 'save'
    try {
        const saved = await saveServiceKey(props.service, values, props.scope)
        typed.value = {}
        if (saved) {
            emit('changed', saved)
        }
        message.value = {
            tone: 'success',
            text: t('services.results.saved', { service: name.value }),
        }
    } catch (error) {
        const messages = validationMessagesByField<Member>(
            validationErrorsOf(error),
            Object.fromEntries(fields.value.map((field) => [field.member, field.member])),
            (key, parameters) => t(key, parameters),
            () => ({
                keys: {
                    required: 'services.errors.required',
                    invalid_format: 'services.errors.format',
                    max_length: 'services.errors.format',
                },
            }),
        )
        if (
            problemCodeOf(error) === ProblemCodeObject.RequestInvalid &&
            Object.keys(messages).length > 0
        ) {
            errors.value = messages
        } else {
            message.value = { tone: 'error', text: t(serviceKeyErrorKey(error, 'save')) }
        }
    } finally {
        busy.value = null
    }
}

async function test(): Promise<void> {
    if (locked.value) {
        return
    }

    clearMessages()
    busy.value = 'test'
    try {
        const tested = await testServiceKey(props.service, props.scope)
        if (tested) {
            emit('changed', tested)
        }
        message.value = {
            tone: serviceKeyState(tested) === 'working' ? 'success' : 'error',
            text: t(serviceKeyTestResultKey(tested), { service: name.value }),
        }
    } catch (error) {
        message.value = { tone: 'error', text: t(serviceKeyErrorKey(error, 'test')) }
    } finally {
        busy.value = null
    }
}

async function remove(): Promise<void> {
    if (locked.value || environment.value) {
        return
    }

    clearMessages()
    busy.value = 'remove'
    try {
        await deleteServiceKey(props.service, props.scope)
        typed.value = {}
        emit('removed')
        message.value = {
            tone: 'success',
            text: t('services.results.removed', { service: name.value }),
        }
    } catch (error) {
        message.value = { tone: 'error', text: t(serviceKeyErrorKey(error, 'remove')) }
    } finally {
        busy.value = null
    }
}
</script>

<template>
    <li
        data-part="service-item"
        :data-item="presentation.token"
        :data-state="busy ? `${badgeState()} busy` : badgeState()"
        :aria-busy="busy ? 'true' : undefined"
    >
        <div data-part="service-info">
            <h3 data-part="service-name">{{ name }}</h3>
            <span data-part="service-meta">
                <span data-part="badge" :data-state="badgeState()">
                    <span data-part="label">{{ t(serviceKeyStateKey(state)) }}</span>
                </span>
                <span v-if="environment" data-part="label" data-field="source">{{
                    t('services.source.environment', {
                        names: environmentVariables(serviceKey).join(', '),
                    })
                }}</span>
                <span v-if="testedAt" data-part="label" data-field="tested-at">{{
                    t('services.testedAt', { time: testedAt })
                }}</span>
            </span>
        </div>
        <div data-part="service-summary">
            <p data-part="form-note" data-field="enables">{{ t(presentation.enablesKey) }}</p>
            <p data-part="form-note" data-field="without">{{ t(presentation.withoutKey) }}</p>
        </div>
        <ul v-if="presentation.limitKeys" data-part="service-limits">
            <li v-for="limit in presentation.limitKeys" :key="limit" data-part="service-limit">
                {{ t(limit) }}
            </li>
        </ul>
        <p data-part="form-note" data-field="state-hint" :data-state="badgeState()">
            {{ t(serviceKeyStateHintKey(serviceKey)) }}
        </p>
        <ServiceGuide :steps="presentation.steps" :values="values" />
        <form
            data-part="form"
            data-item="service-key"
            novalidate
            :aria-label="t('services.formLabel', { service: name })"
            @submit.prevent="save"
        >
            <template v-for="field in fields" :key="field.field">
                <BaseTextArea
                    v-if="field.multiline"
                    v-model="typed[field.member]"
                    :data-field="field.token"
                    :rows="5"
                    :label="t(field.labelKey)"
                    :placeholder="field.isSet ? t('services.fields.saved') : undefined"
                    :hint="field.isSet && !environment ? t('services.fields.keepHint') : undefined"
                    :error="errors[field.member]"
                    :maxlength="field.maxLength"
                    :disabled="locked || environment"
                />
                <BaseTextField
                    v-else
                    v-model="typed[field.member]"
                    :data-field="field.token"
                    type="password"
                    :label="t(field.labelKey)"
                    :placeholder="field.isSet ? t('services.fields.saved') : undefined"
                    :hint="field.isSet && !environment ? t('services.fields.keepHint') : undefined"
                    :error="errors[field.member]"
                    :maxlength="field.maxLength"
                    :disabled="locked || environment"
                    autocomplete="new-password"
                />
            </template>
            <div data-part="service-actions">
                <BaseButton
                    type="submit"
                    variant="primary"
                    data-item="save"
                    :label="t('services.actions.save')"
                    :disabled="locked || environment"
                />
                <BaseButton
                    data-item="test"
                    icon="test-service"
                    :label="t('services.actions.test')"
                    :disabled="locked || state === 'not-set'"
                    @click="test"
                />
                <BaseButton
                    v-if="state !== 'not-set' && !environment"
                    data-item="remove"
                    icon="delete"
                    :label="t('services.actions.remove')"
                    :disabled="locked"
                    @click="remove"
                />
            </div>
        </form>
        <BaseAlert
            v-if="message"
            data-field="result"
            :tone="message.tone"
            :message="message.text"
        />
        <!-- What else belongs to the service, e.g. the connection of the profile to its account. -->
        <slot />
    </li>
</template>
