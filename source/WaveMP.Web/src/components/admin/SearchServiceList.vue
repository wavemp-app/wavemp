<script setup lang="ts">
import { computed, nextTick, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { FieldError } from '@/api/problems'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import { validationMessage } from '@/i18n/validation'
import {
    serviceLabelOf,
    serviceTokensOf,
    type SearchServiceErrors,
    type SearchServiceField,
    type SearchServiceRow,
} from '@/searchLinks/presentation'

/**
 * The services of "Search on ..." in the order of the menu, each with a checkbox that shows or
 * hides it and buttons that move it up or down; own services have a name and an address template
 * with {query} and can be removed. The rows change in place; the form saves them.
 */
const props = withDefaults(
    defineProps<{
        /** Validation errors of the server by the place of the entry. */
        errors?: SearchServiceErrors
        disabled?: boolean
    }>(),
    { errors: () => ({ list: [], entries: new Map() }), disabled: false },
)

const rows = defineModel<SearchServiceRow[]>('rows', { required: true })

const emit = defineEmits<{
    /** A field of a row changed. */
    changed: []
    /** Rows moved or were removed, so the errors no longer fit their places. */
    restructured: []
}>()

const { t } = useI18n()
const list = useTemplateRef<HTMLElement>('list')

/** The placeholder of an address template, as the messages show it. */
const placeholder = '{query}'

const tokens = computed(() => serviceTokensOf(rows.value))

function translate(key: string, parameters: Record<string, string>): string {
    return t(key, { ...parameters, placeholder })
}

/** The name of the row as the menu shows it; an own service without a name yet is "Own service". */
function nameOf(row: SearchServiceRow): string {
    if (row.service === 'Custom' && !row.name.trim()) {
        return t('searchServices.unnamed')
    }

    const label = serviceLabelOf(row)
    return t(label.key, { ...label.params })
}

function move(index: number, offset: -1 | 1): void {
    const target = index + offset
    if (target < 0 || target >= rows.value.length) {
        return
    }

    const next = [...rows.value]
    const [row] = next.splice(index, 1)
    next.splice(target, 0, row!)
    rows.value = next
    emit('restructured')
}

function remove(index: number): void {
    rows.value = rows.value.filter((_, position) => position !== index)
    emit('restructured')
}

/** The texts of the rules of an address template, one per code of the server. */
const urlTemplateKeys = {
    whitespace: 'searchServices.errors.whitespace',
    control_characters: 'searchServices.errors.controlCharacters',
    query_missing: 'searchServices.errors.queryMissing',
    query_in_host: 'searchServices.errors.queryInHost',
    invalid_format: 'searchServices.errors.urlTemplate',
} as const

function messageOf(error: FieldError | undefined, field: SearchServiceField): string | undefined {
    if (!error) {
        return undefined
    }

    return validationMessage(error, translate, {
        keys:
            field === 'urlTemplate'
                ? urlTemplateKeys
                : field === 'service'
                  ? { duplicate: 'searchServices.errors.duplicate' }
                  : {},
    })
}

function errorOf(index: number, field: SearchServiceField): string | undefined {
    return messageOf(props.errors.entries.get(index)?.[field], field)
}

/** Moves the focus to the name of the last row, after an own service was added. */
async function focusLast(): Promise<void> {
    await nextTick()
    list.value
        ?.querySelector<HTMLInputElement>(
            ':scope > [data-part="search-service-item"]:last-child [data-field="name"] input',
        )
        ?.focus()
}

defineExpose({ focusLast })
</script>

<template>
    <ul ref="list" data-part="search-service-list" :aria-label="t('searchServices.list')">
        <li
            v-for="(row, index) in rows"
            :key="row.key"
            data-part="search-service-item"
            :data-item="tokens[index]"
            :data-state="
                [
                    row.shown ? 'shown' : 'hidden',
                    ...(row.service === 'Custom' ? ['custom'] : []),
                    ...(errors.entries.has(index) ? ['invalid'] : []),
                ].join(' ')
            "
        >
            <div data-part="search-service-info">
                <BaseCheckbox
                    v-model="row.shown"
                    data-field="shown"
                    :label="nameOf(row)"
                    :error="errorOf(index, 'service')"
                    :disabled="disabled"
                    @update:model-value="emit('changed')"
                />
                <div v-if="row.service === 'Custom'" data-part="search-service-fields">
                    <BaseTextField
                        v-model="row.name"
                        data-field="name"
                        :label="t('searchServices.name')"
                        :error="errorOf(index, 'name')"
                        :maxlength="100"
                        :disabled="disabled"
                        autocomplete="off"
                        @update:model-value="emit('changed')"
                    />
                    <BaseTextField
                        v-model="row.urlTemplate"
                        data-field="url-template"
                        type="url"
                        :label="t('searchServices.urlTemplate')"
                        :hint="t('searchServices.urlTemplateHint', { placeholder })"
                        :placeholder="t('searchServices.urlTemplatePlaceholder', { placeholder })"
                        :error="errorOf(index, 'urlTemplate')"
                        :maxlength="2048"
                        :disabled="disabled"
                        autocomplete="off"
                        @update:model-value="emit('changed')"
                    />
                </div>
            </div>
            <div data-part="search-service-actions">
                <BaseButton
                    variant="icon"
                    icon="move-up"
                    data-item="move-up"
                    :label="t('searchServices.moveUp', { name: nameOf(row) })"
                    :disabled="disabled || index === 0"
                    @click="move(index, -1)"
                />
                <BaseButton
                    variant="icon"
                    icon="move-down"
                    data-item="move-down"
                    :label="t('searchServices.moveDown', { name: nameOf(row) })"
                    :disabled="disabled || index === rows.length - 1"
                    @click="move(index, 1)"
                />
                <BaseButton
                    v-if="row.service === 'Custom'"
                    variant="icon"
                    icon="delete"
                    data-item="remove"
                    :label="t('searchServices.remove', { name: nameOf(row) })"
                    :disabled="disabled"
                    @click="remove(index)"
                />
            </div>
        </li>
    </ul>
</template>
