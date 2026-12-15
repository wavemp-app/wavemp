<script setup lang="ts">
import { RouterLink, type RouteLocationRaw } from 'vue-router'
import type { Track } from '@/api/generated/schema'
import ItemMenuButton from '@/components/menus/ItemMenuButton.vue'
import { useSongMenu } from '@/composables/useSongMenu'

export interface StatisticsColumn {
    readonly key: string
    readonly label: string
    /** Numbers are aligned to the end of the cell. */
    readonly numeric?: boolean
}

export interface StatisticsRow {
    readonly key: string
    readonly cells: Readonly<Record<string, string>>
    /** Page the cell of the column `title` links to, e.g. the artist. */
    readonly to?: RouteLocationRaw
    /** The song of a row of the ranking of songs: the row has the context menu of a song. */
    readonly track?: Track
}

/**
 * A ranking of the statistics page as table: one row per entry, the columns with data-column
 * (rank, title, artist, plays, time …); numeric columns have the state numeric. A row of a song has
 * the context menu of a song (right click, long press, the keyboard and the button "More options"
 * after its title).
 */
defineProps<{
    /** Id of the heading that names the table. */
    labelledby: string
    columns: readonly StatisticsColumn[]
    rows: readonly StatisticsRow[]
}>()

const { open: openMenu, trigger } = useSongMenu((row: StatisticsRow) =>
    row.track ? { type: 'song', place: 'statistics', tracks: [row.track] } : undefined,
)
</script>

<template>
    <div data-part="stats-table-scroll">
        <table data-part="stats-table" :aria-labelledby="labelledby">
            <thead>
                <tr data-part="stats-table-row" data-state="header">
                    <th
                        v-for="column in columns"
                        :key="column.key"
                        scope="col"
                        data-part="stats-table-heading"
                        :data-column="column.key"
                        :data-state="column.numeric ? 'numeric' : undefined"
                    >
                        {{ column.label }}
                    </th>
                </tr>
            </thead>
            <tbody>
                <tr
                    v-for="row in rows"
                    :key="row.key"
                    data-part="stats-table-row"
                    @contextmenu="row.track && trigger.onContextmenu($event, row)"
                    @keydown="row.track && trigger.onKeydown($event, row)"
                    @pointerdown="row.track && trigger.onPointerdown($event, row)"
                    @pointermove="trigger.onPointermove"
                    @pointerup="trigger.cancel"
                    @pointercancel="trigger.cancel"
                    @pointerleave="trigger.cancel"
                    @click.capture="trigger.onClickCapture"
                >
                    <td
                        v-for="column in columns"
                        :key="column.key"
                        data-part="stats-table-cell"
                        :data-column="column.key"
                        :data-state="column.numeric ? 'numeric' : undefined"
                    >
                        <RouterLink
                            v-if="column.key === 'title' && row.to"
                            data-part="link"
                            :to="row.to"
                        >
                            {{ row.cells[column.key] }}
                        </RouterLink>
                        <template v-else>{{ row.cells[column.key] }}</template>
                        <ItemMenuButton
                            v-if="column.key === 'title' && row.track"
                            @open="(x: number, y: number) => openMenu(row, x, y)"
                        />
                    </td>
                </tr>
            </tbody>
        </table>
    </div>
</template>
