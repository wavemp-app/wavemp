<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import DetailHeader from '@/components/library/DetailHeader.vue'
import TrackCollection from '@/components/library/TrackCollection.vue'
import { useDetailTitle } from '@/composables/useDetailTitle'
import type { PagedListStatus } from '@/composables/usePagedList'
import { useViewRoute } from '@/composables/useViewRoute'
import { parseSort } from '@/library/sorting'

/** The songs of a mood (the mood tag of their files), grouped by album and sortable. */
const props = defineProps<{
    mood: string
}>()

const { t } = useI18n()
const route = useViewRoute()
const status = ref<PagedListStatus>('idle')

const filter = computed(() => ({ mood: props.mood }))
const sortState = computed(() => parseSort('tracks', route.value.query, false))

useDetailTitle(() => props.mood)
</script>

<template>
    <div
        data-part="view"
        data-view="library-mood"
        :aria-busy="status === 'loading' ? 'true' : undefined"
    >
        <DetailHeader :title="mood" :back="{ name: 'home' }">
            <template #media>
                <BaseCover :placeholder="false">
                    <BaseIcon name="mood" />
                </BaseCover>
            </template>
        </DetailHeader>
        <TrackCollection
            :label="t('library.songsTitle')"
            :filter="filter"
            :sort="sortState.sort"
            :direction="sortState.direction"
            @status="status = $event"
        />
    </div>
</template>
