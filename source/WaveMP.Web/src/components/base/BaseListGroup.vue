<script setup lang="ts" generic="Row extends ListRowBase, Group extends ListGroup<Row>">
import { inject } from 'vue'
import BaseIcon from './BaseIcon.vue'
import type { ListColumn, ListGroup, ListRowBase } from './BaseList.vue'
import { listContextKey, type ListContext } from './listContext'

/**
 * One group of a BaseList with its drawn rows. A component of its own, so a group whose props
 * stay the same is not drawn again when the list changes elsewhere (another page of rows, the
 * selection in another group). The handlers come from the list (listContext).
 */
const props = withDefaults(
    defineProps<{
        group: Group
        /** The rows of the group that are drawn (all of them, or the first ones while new). */
        rows: readonly Row[]
        columns: readonly ListColumn[]
        /** Ids of the selected rows of the group; undefined while none is selected. */
        selected?: readonly string[]
        /** Id of the row of the group that takes the focus with Tab; undefined for none. */
        tabStop?: string
        /** Shows the row group-info with the slot of the same name. */
        info?: boolean
        groupJump?: boolean
        groupJumpOpen?: boolean
        groupJumpHint?: string
    }>(),
    {
        selected: undefined,
        tabStop: undefined,
        info: false,
        groupJump: false,
        groupJumpOpen: false,
        groupJumpHint: undefined,
    },
)

defineSlots<{
    cell?(props: { row: Row; column: ListColumn }): unknown
    'group-info'?(props: { group: Group }): unknown
}>()

const list = inject(listContextKey) as ListContext<Row>

function isSelected(row: Row): boolean {
    return props.selected?.includes(row.id) ?? false
}

function rowState(row: Row): string | undefined {
    const tokens = [...(row.state ?? []), ...(isSelected(row) ? ['selected'] : [])]
    return tokens.length > 0 ? tokens.join(' ') : undefined
}
</script>

<template>
    <div
        data-part="list-group"
        role="rowgroup"
        :aria-labelledby="group.title !== undefined ? list.titleId(group.id) : undefined"
        :data-kind="group.kind"
        :data-position="group.position"
    >
        <div v-if="group.title !== undefined" data-part="list-group-header" role="row">
            <span
                :id="list.titleId(group.id)"
                data-part="list-group-title"
                role="rowheader"
                :aria-colspan="columns.length"
                :aria-label="groupJump ? undefined : group.titleLabel"
            >
                <button
                    v-if="groupJump"
                    type="button"
                    data-part="btn-group-jump"
                    tabindex="-1"
                    aria-haspopup="dialog"
                    :aria-expanded="groupJumpOpen ? 'true' : 'false'"
                    :title="groupJumpHint"
                    :aria-label="group.titleLabel"
                    @click="list.openGroupJump($event, group)"
                    @keydown="list.onGroupJumpKeydown($event, group)"
                >
                    <span data-part="label">{{ group.title }}</span>
                    <BaseIcon name="group-jump" />
                </button>
                <template v-else>{{ group.title }}</template>
            </span>
        </div>
        <div v-if="info" data-part="list-group-info" role="row">
            <slot name="group-info" :group="group" />
        </div>
        <div data-part="list-group-rows" role="presentation">
            <div
                v-for="row in rows"
                :id="list.rowElementId(row.id)"
                :key="row.id"
                data-part="list-row"
                role="row"
                :aria-selected="isSelected(row) ? 'true' : 'false'"
                :data-state="rowState(row)"
                :tabindex="row.id === tabStop ? 0 : -1"
                @click="list.onClick($event, row.id)"
                @mousedown="list.onMousedown"
                @dblclick="list.activate(row.id)"
                @keydown="list.onKeydown($event, row.id)"
                @contextmenu="list.onContextMenu($event, row.id)"
                @pointerdown="list.onPointerdown($event, row.id)"
                @pointermove="list.onPointermove"
                @pointerup="list.cancelLongPress"
                @pointercancel="list.cancelLongPress"
                @pointerleave="list.cancelLongPress"
            >
                <span
                    v-for="column in columns"
                    :key="column.id"
                    data-part="list-cell"
                    role="gridcell"
                    :data-column="column.id"
                >
                    <slot name="cell" :row="row" :column="column" />
                </span>
            </div>
        </div>
    </div>
</template>
