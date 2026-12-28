<script setup lang="ts">
import { computed, onMounted, ref, useTemplateRef } from 'vue'
import { useI18n } from 'vue-i18n'
import type { SearchServiceEntry, SearchServiceSettings } from '@/api/generated/schema'
import { problemCodeOf, validationErrorsOf } from '@/api/problems'
import SearchServiceList from '@/components/admin/SearchServiceList.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import { useSettingsLock } from '@/composables/useSettingsLock'
import { validationMessage } from '@/i18n/validation'
import { getSearchServiceSettings, updateSearchServiceSettings } from '@/searchLinks/api'
import {
    searchServiceErrorsOf,
    type SearchServiceErrors,
    type SearchServiceRow,
} from '@/searchLinks/presentation'

/**
 * Settings of "Search on ...": the list of services (SearchServiceList), a button that adds an own
 * service and one that saves. The changes stay in the form until they are saved; the server checks
 * them and names the wrong fields of each entry.
 */
const { t } = useI18n()

const status = ref<'loading' | 'error' | 'ready'>('loading')
const rows = ref<SearchServiceRow[]>([])
const saving = ref(false)
const saved = ref(false)
const failed = ref(false)
const errors = ref<SearchServiceErrors>({ list: [], entries: new Map() })
const list = useTemplateRef<InstanceType<typeof SearchServiceList>>('list')
const locked = useSettingsLock(saving, () => status.value === 'ready')
let nextKey = 0

function rowOf(entry: SearchServiceEntry): SearchServiceRow {
    return {
        key: ++nextKey,
        service: entry.service,
        name: entry.name ?? '',
        urlTemplate: entry.urlTemplate ?? '',
        shown: !entry.hidden,
    }
}

function show(settings: SearchServiceSettings | undefined): void {
    rows.value = (settings?.services ?? []).map(rowOf)
}

async function load(): Promise<void> {
    status.value = 'loading'
    try {
        show(await getSearchServiceSettings())
        status.value = 'ready'
    } catch {
        status.value = 'error'
    }
}

function changed(): void {
    saved.value = false
}

/** Rows moved, added or removed: the errors of the server named the rows by their old places. */
function restructured(): void {
    changed()
    errors.value = { list: [], entries: new Map() }
}

async function addCustom(): Promise<void> {
    rows.value = [
        ...rows.value,
        { key: ++nextKey, service: 'Custom', name: '', urlTemplate: '', shown: true },
    ]
    restructured()
    await list.value?.focusLast()
}

const listError = computed(() => {
    const error = errors.value.list[0]
    return error
        ? validationMessage(error, (key, parameters) => t(key, parameters), {
              keys: { max_items: 'searchServices.errors.tooMany' },
          })
        : undefined
})

async function save(): Promise<void> {
    if (saving.value) {
        return
    }

    saved.value = false
    failed.value = false
    errors.value = { list: [], entries: new Map() }
    saving.value = true
    try {
        show(
            await updateSearchServiceSettings({
                services: rows.value.map((row) =>
                    row.service === 'Custom'
                        ? {
                              service: row.service,
                              name: row.name,
                              urlTemplate: row.urlTemplate,
                              hidden: !row.shown,
                          }
                        : { service: row.service, hidden: !row.shown },
                ),
            }),
        )
        saved.value = true
    } catch (error) {
        const found = searchServiceErrorsOf(validationErrorsOf(error))
        if (
            problemCodeOf(error) === 'request.invalid' &&
            (found.list.length > 0 || found.entries.size > 0)
        ) {
            errors.value = found
        } else {
            failed.value = true
        }
    } finally {
        saving.value = false
    }
}

onMounted(load)
</script>

<template>
    <template v-if="status === 'error'">
        <BaseAlert tone="error" :message="t('searchServices.loadError')" />
        <div data-part="view-actions">
            <BaseButton data-item="retry" :label="t('library.retry')" @click="load" />
        </div>
    </template>
    <form
        v-else
        data-part="form"
        data-item="search-service-settings"
        :aria-busy="status === 'loading' ? 'true' : undefined"
        novalidate
        @submit.prevent="save"
    >
        <SearchServiceList
            ref="list"
            v-model:rows="rows"
            :errors="errors"
            :disabled="locked"
            @changed="changed"
            @restructured="restructured"
        />
        <BaseAlert v-if="listError" tone="error" :message="listError" />
        <BaseAlert v-if="saved" tone="success" :message="t('searchServices.saved')" />
        <BaseAlert v-if="failed" tone="error" :message="t('searchServices.saveError')" />
        <div data-part="view-actions">
            <BaseButton
                data-item="add-search-service"
                :label="t('searchServices.add')"
                :disabled="locked"
                @click="addCustom"
            />
            <BaseButton
                type="submit"
                variant="primary"
                :label="t('searchServices.save')"
                :disabled="locked"
            />
        </div>
    </form>
</template>
