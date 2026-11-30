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
    type ServiceFieldPresentation,
} from '@/serviceKeys/presentation'
import { deleteServiceKey, saveServiceKey, testServiceKey } from '@/serviceKeys/serviceKeyApi'

/**
 * The keys of one external service of the server: what they enable and what happens without them,
 * their state, a step-by-step guide, the fields to enter them and the buttons to save, test and
 * remove them. The fields never show a stored value: they only say that one is saved, and a field
 * left empty keeps it. Keys set by environment variables can be tested but not changed.
 */
type Member = ServiceFieldPresentation['member']

const props = withDefaults(
    defineProps<{
        service: ExternalService
        /** The state of the keys as the server sent it; undefined while it loads. */
        serviceKey?: ServiceKey
        /** Values of this server the guide asks to enter at the service. */
        values?: Readonly<Partial<Record<GuideValueName, string>>>
        /** Locks the item, e.g. while the page loads. */
        disabled?: boolean
    }>(),
    { serviceKey: undefined, values: () => ({}), disabled: false },
)

const emit = defineEmits<{
    changed: [key: ServiceKey]
    /** The keys were removed; the page loads their new state. */
    removed: []
}>()

/** The format of a value the API accepts (SaveServiceKey). */
const valueFormat = /^[A-Za-z0-9]+$/

const { t } = useI18n()
const format = useFormat()

const presentation = computed(() => serviceKeyPresentation(props.service))
const name = computed(() => t(presentation.value.nameKey))
const state = computed(() => serviceKeyState(props.serviceKey))
const failure = computed(() => serviceKeyFailure(props.serviceKey))
const environment = computed(() => isSetByEnvironment(props.serviceKey))

const typed = ref<Record<Member, string>>({ apiKey: '', sharedSecret: '' })
const errors = ref<Partial<Record<Member, string>>>({})
const busy = ref<'save' | 'test' | 'remove' | null>(null)
const message = ref<{ tone: AlertTone; text: string } | null>(null)
const locked = computed(() => props.disabled || busy.value !== null)

const fields = computed(() =>
    presentation.value.fields.map((field) => {
        const stored = props.serviceKey?.fields?.find((entry) => entry.field === field.field)
        return { ...field, isSet: stored?.isSet === true, maxLength: stored?.maxLength ?? 64 }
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
        const value = typed.value[field.member].trim()
        if (value === '') {
            if (!field.isSet) {
                found[field.member] = t('services.errors.required')
            }
            continue
        }

        if (!valueFormat.test(value) || value.length > field.maxLength) {
            found[field.member] = t('services.errors.format', { max: field.maxLength })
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
        const saved = await saveServiceKey(props.service, values)
        typed.value = { apiKey: '', sharedSecret: '' }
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
        const tested = await testServiceKey(props.service)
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
        await deleteServiceKey(props.service)
        typed.value = { apiKey: '', sharedSecret: '' }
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
            <BaseTextField
                v-for="field in fields"
                :key="field.field"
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
    </li>
</template>
