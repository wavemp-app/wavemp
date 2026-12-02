<script setup lang="ts" generic="T">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ListGroupPage, ListItemGroup } from '@/api/generated/models'
import BaseButton from '@/components/base/BaseButton.vue'
import GroupOverview from './GroupOverview.vue'
import LibraryEmpty from './LibraryEmpty.vue'
import LoadMore from './LoadMore.vue'
import LoadPrevious from './LoadPrevious.vue'
import TileGroupList from './TileGroupList.vue'
import TileList, { type Tile } from './TileList.vue'
import type { PageLike } from '@/api/paging'
import { useGroupJump } from '@/composables/useGroupJump'
import { useListGroups } from '@/composables/useListGroups'
import { usePagedList, type PagedListStatus } from '@/composables/usePagedList'
import { overviewGroups as toOverviewGroups, type OverviewUnit } from '@/library/groupOverview'
import { groupRuns, type UnknownGroupKind } from '@/library/listGroups'

/**
 * Albums, artists, genres or years as tiles, loaded page by page. The list loads again whenever
 * the reload key changes (e.g. the search text or the sort order). Where the server groups the
 * list in its sort order (albums by album artist, letter or year, artists and genres by letter),
 * every entry carries its group and the tiles stand under the headings of these groups; the
 * groups of the whole list come from fetchGroups when they are needed, and the list can start at
 * any group: a click on a heading, Ctrl+Minus, Escape or pinching the tiles opens their overview,
 * which jumps to any group without loading the list up to it.
 */
const props = withDefaults(
    defineProps<{
        /** Accessible name of the list. */
        label: string
        fetchPage: (offset: number, limit: number) => Promise<PageLike<T> | undefined>
        toTile: (item: T) => Tile
        /** Any value that changes when the list must load again. */
        reloadKey?: string
        search?: string
        filtered?: boolean
        /** The group of an entry from the server; the tiles stand ungrouped while it has none. */
        groupOf?: (item: T) => ListItemGroup | null | undefined
        /** What an "unknown" group misses in the current sort order: the album artist or year. */
        unknown?: UnknownGroupKind
        /** What the entries are, for the numbers of the overview; by default after the tiles. */
        unit?: OverviewUnit
        /** The groups of the whole list with the same query (the group endpoint of the list). */
        fetchGroups?: (offset: number, limit: number) => Promise<ListGroupPage | undefined>
    }>(),
    {
        reloadKey: '',
        search: '',
        filtered: false,
        groupOf: undefined,
        unknown: 'artist',
        unit: undefined,
        fetchGroups: undefined,
    },
)

const emit = defineEmits<{
    status: [status: PagedListStatus]
}>()

const { t } = useI18n()
const list = usePagedList<T>((offset, limit) => props.fetchPage(offset, limit))
const groups = useListGroups((offset, limit) =>
    props.fetchGroups ? props.fetchGroups(offset, limit) : Promise.resolve(undefined),
)
const tiles = computed(() => list.items.value.map((item) => props.toTile(item)))
const tileGroups = computed(() => {
    const groupOf = props.groupOf
    if (!groupOf) {
        return undefined
    }

    // The tiles are made once per entry; the groups take the tile with its entry.
    const entries = list.items.value.map((item, index) => ({ item, tile: tiles.value[index] }))
    return groupRuns(entries, (entry) => groupOf(entry.item), list.start.value)?.map((run) => ({
        ...run,
        items: run.items.flatMap((entry) => (entry.tile ? [entry.tile] : [])),
    }))
})

const tileGroupList = ref<InstanceType<typeof TileGroupList> | null>(null)
const groupsElement = computed(() => {
    const element: unknown = tileGroupList.value?.$el
    return element instanceof HTMLElement ? element : null
})
/**
 * The quick jump needs two groups: in the loaded part, or in the whole list as long as only a
 * part of it is loaded and its groups are not known yet.
 */
const jumpAvailable = computed(() => {
    if (!tileGroups.value || !props.fetchGroups) {
        return false
    }

    if (groups.status.value === 'ready') {
        return groups.groups.value.length >= 2
    }

    return tileGroups.value.length >= 2 || list.hasMore.value || list.hasPrevious.value
})
const jump = useGroupJump({
    list: groupsElement,
    available: jumpAvailable,
    loadGroups: groups.load,
    jumpTo: list.jumpTo,
})
const overviewGroups = computed(() => toOverviewGroups(groups.groups.value, props.unknown))
const units: Partial<Record<string, OverviewUnit>> = { artist: 'artists', genre: 'genres' }
const unit = computed(() => props.unit ?? units[tiles.value[0]?.kind ?? ''] ?? 'albums')
const groupsState = computed(() => (jump.open.value ? 'zoomed-out' : undefined))

watch(
    () => props.reloadKey,
    () => {
        groups.invalidate()
        void list.reload()
    },
    { immediate: true },
)

watch(list.status, (status) => emit('status', status), { immediate: true })

defineExpose({ list, groups, jump })
</script>

<template>
    <div v-if="list.status.value === 'error'" data-part="empty-state">
        <p data-part="empty-state-title">{{ t('library.loadError') }}</p>
        <BaseButton :label="t('library.retry')" @click="list.reload()" />
    </div>
    <LibraryEmpty
        v-else-if="list.status.value === 'ready' && list.items.value.length === 0"
        :search="search"
        :filtered="filtered"
    />
    <template v-else-if="tiles.length > 0">
        <LoadPrevious
            v-if="list.hasPrevious.value"
            :load="list.loadPrevious"
            :loading="list.loadingPrevious.value"
            anchor="[data-part='tile-item']"
        />
        <TileGroupList
            v-if="tileGroups"
            ref="tileGroupList"
            :groups="tileGroups"
            :unknown="unknown"
            :label="label"
            :state="groupsState"
            :group-jump="jumpAvailable"
            :group-jump-open="jump.open.value"
            @group-jump="(position, opener) => jump.openOverview({ position, opener })"
        />
        <TileList v-else :tiles="tiles" :label="label" />
        <LoadMore
            v-if="list.hasMore.value"
            :loading="list.loadingMore.value"
            @load="list.loadMore()"
        />
        <GroupOverview
            v-if="tileGroups"
            v-model:open="jump.open.value"
            :groups="overviewGroups"
            :status="groups.status.value"
            :current="jump.current.value"
            :unit="unit"
            @choose="(group) => jump.choose(group.position)"
            @retry="groups.load()"
        />
    </template>
</template>
