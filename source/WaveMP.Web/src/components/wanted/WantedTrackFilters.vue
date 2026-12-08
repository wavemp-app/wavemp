<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import type { WantedTrackSort, WantedTrackState } from '@/api/generated/models'
import BaseSearchField from '@/components/base/BaseSearchField.vue'
import BaseSegmentedControl from '@/components/base/BaseSegmentedControl.vue'
import { isWantedSort, isWantedState, wantedSorts, wantedStates } from '@/wanted/presentation'

/**
 * Search, filter and sort order of the wanted songs: which songs (still wanted, with a possible
 * match in the library, or marked as "will not be added") and the sort orders are segmented
 * controls.
 */
const search = defineModel<string>('search', { default: '' })
const state = defineModel<WantedTrackState>('state', { required: true })
const sort = defineModel<WantedTrackSort>('sort', { required: true })

const { t } = useI18n()

const stateOptions = computed(() =>
    wantedStates.map((option) => ({
        value: option.value,
        item: option.item,
        label: t(option.labelKey),
    })),
)
const sortOptions = computed(() =>
    wantedSorts.map((option) => ({
        value: option.value,
        item: option.item,
        label: t(option.labelKey),
    })),
)

const stateValue = computed({
    get: (): string => state.value,
    set: (value: string) => {
        if (isWantedState(value)) {
            state.value = value
        }
    },
})
const sortValue = computed({
    get: (): string => sort.value,
    set: (value: string) => {
        if (isWantedSort(value)) {
            sort.value = value
        }
    },
})
</script>

<template>
    <div data-part="wanted-filters">
        <BaseSearchField
            v-model="search"
            :label="t('wantedTracks.search')"
            :placeholder="t('wantedTracks.searchPlaceholder')"
            :clear-label="t('toolbar.clearSearch')"
        />
        <BaseSegmentedControl
            v-model="stateValue"
            item="wanted-state"
            :label="t('wantedTracks.stateLabel')"
            :options="stateOptions"
        />
        <BaseSegmentedControl
            v-model="sortValue"
            item="wanted-sort"
            :label="t('wantedTracks.sortLabel')"
            :options="sortOptions"
        />
    </div>
</template>
