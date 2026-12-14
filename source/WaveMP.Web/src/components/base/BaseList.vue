<script lang="ts">
export interface ListColumn {
    readonly id: string
    readonly label: string
}

export interface ListRowBase {
    readonly id: string
    /** data-state tokens of the row besides "selected", e.g. "has-video". */
    readonly state?: readonly string[]
}

export interface ListGroup<Row extends ListRowBase> {
    readonly id: string
    /**
     * Title of the group; a group without title has no heading row (e.g. the one group of a plain
     * list), and the list names its rows.
     */
    readonly title?: string
    /** Accessible name of the title where it differs from the text, e.g. for "#". */
    readonly titleLabel?: string
    /** What the rows of the group have in common (data-kind of list-group), e.g. "album". */
    readonly kind?: string
    /** Whether the group shows its cover and details (the slot group-info); true by default. */
    readonly info?: boolean
    /**
     * Position of the first row of the group in the whole list (data-position), for lists that
     * load a window of a long list.
     */
    readonly position?: number
    readonly rows: readonly Row[]
}
</script>

<script
    setup
    lang="ts"
    generic="Row extends ListRowBase, Group extends ListGroup<Row> = ListGroup<Row>"
>
import { computed, nextTick, onBeforeUnmount, provide, shallowRef, useId, watch } from 'vue'
import BaseListGroup from './BaseListGroup.vue'
import { listContextKey, type ListContext } from './listContext'
import {
    initialListBudget,
    listFrameScheduler,
    nextListBudget,
    nextListChunk,
    rowKey,
} from './listRendering'
import { isMenuKey } from './menu'
import {
    choose,
    chooseAll,
    chooseForMenu,
    prune,
    selectionMode,
    type RowSelection,
    type SelectionMode,
} from './selection'
import { useLongPress } from '@/composables/useLongPress'
import { captureScrollAnchor } from '@/router/scrollAnchor'

/**
 * A grid of rows in groups, with selection, keyboard and context menu. Rows that are new to the
 * list (a page loaded at its end or start, a jump to another position) are drawn over several
 * frames (listRendering.ts): a first chunk at once, the rest one chunk per frame, so no frame
 * blocks the page for long. Rows inserted above the drawn ones keep the row in view in place. A
 * row that has to be shown before its frame (the focus moves to it, a jump to its group) is drawn
 * at once.
 */

const props = withDefaults(
    defineProps<{
        columns: readonly ListColumn[]
        groups: readonly (Group & ListGroup<Row>)[]
        /** Accessible name of the list. */
        label: string
        /** data-state tokens of the list, e.g. "placeholder". */
        state?: string
        /**
         * Rows have a context menu: right click, the context menu key, Shift+F10 and a long press
         * on touch screens emit row-menu instead of opening the menu of the browser.
         */
        rowMenu?: boolean
        /**
         * A tap on a touch screen activates the row (row-activate) instead of only selecting it,
         * for lists whose rows start something, e.g. playback.
         */
        activateOnTap?: boolean
        /**
         * Several rows can be selected: Ctrl or Cmd with a click or Space adds or removes a row,
         * Shift with a click or an arrow key selects a range, Ctrl+A selects all rows.
         */
        multiSelect?: boolean
        /**
         * The headings of the groups are buttons (btn-group-jump) that open the overview of the
         * groups (group-jump), for lists with at least two groups. The overview is open while
         * groupJumpOpen is set (aria-expanded).
         */
        groupJump?: boolean
        groupJumpOpen?: boolean
        /** Tooltip of the headings that open the overview. */
        groupJumpHint?: string
    }>(),
    {
        state: undefined,
        rowMenu: false,
        activateOnTap: false,
        multiSelect: false,
        groupJump: false,
        groupJumpOpen: false,
        groupJumpHint: undefined,
    },
)

const emit = defineEmits<{
    /** The context menu of the row; it applies to the selection, which contains the row. */
    'row-menu': [rowId: string, x: number, y: number]
    /** Double click, Enter or (with activateOnTap) a tap on a touch screen. */
    'row-activate': [rowId: string]
    /** The heading of a group was chosen: open the overview of the groups. */
    'group-jump': [position: number | undefined, opener: HTMLElement]
}>()

const slots = defineSlots<{
    cell?(props: { row: Row; column: ListColumn }): unknown
    'group-info'?(props: { group: Group }): unknown
}>()

/** Id of the row with the focus: the selected row, or the one chosen last of several. */
const selected = defineModel<string | undefined>('selected', { default: undefined })

/** Ids of the selected rows in the order of the list (one row without multiSelect). */
const selection = defineModel<readonly string[]>('selection', { default: () => [] })

const listId = useId()
const allRows = computed(() => props.groups.flatMap((group) => group.rows))
const order = computed(() => allRows.value.map((row) => row.id))
const tabStop = computed(() => selected.value ?? allRows.value[0]?.id)
const selectedIds = computed(
    () =>
        new Set(
            props.multiSelect
                ? selection.value
                : selected.value === undefined
                  ? []
                  : [selected.value],
        ),
)
let anchor: string | undefined

function current(): RowSelection {
    return { ids: selection.value, anchor: anchor ?? selected.value }
}

// Rows that leave the list (e.g. removed from a playlist) leave the selection as well.
watch(order, (value) => {
    const pruned = prune(current(), value)
    if (pruned.ids.length !== selection.value.length) {
        selection.value = pruned.ids
        anchor = pruned.anchor
    }
})

function rowElementId(rowId: string): string {
    return `${listId}-row-${rowId}`
}

function titleId(groupId: string): string {
    return `${listId}-group-${groupId}`
}

/** Ids of the selected rows per group; groups without a selected row are missing. */
const selectedByGroup = computed(() => {
    const ids = selectedIds.value
    const result = new Map<string, string[]>()
    if (ids.size === 0) {
        return result
    }

    for (const group of props.groups) {
        const selectedRows = group.rows.filter((row) => ids.has(row.id)).map((row) => row.id)
        if (selectedRows.length > 0) {
            result.set(group.id, selectedRows)
        }
    }
    return result
})

/** The group of the row that takes the focus with Tab. */
const tabStopGroup = computed(() => {
    const rowId = tabStop.value
    return rowId === undefined
        ? undefined
        : props.groups.find((group) => group.rows.some((row) => row.id === rowId))?.id
})

// Drawing over several frames: the keys of the drawn rows (rowKey), and the rows of the next
// chunks.
const drawn = shallowRef<ReadonlySet<string>>(new Set())
const listElement = shallowRef<HTMLElement | null>(null)
let budget = initialListBudget
let frame: unknown = undefined
/**
 * The last chunk was drawn outside of a frame callback (with an update of the list): the frame
 * that shows it is still to come, so the next chunk waits for the frame after it.
 */
let skipFrame = false
/** The last chunk drawn in a frame callback: its rows and when they were drawn (timing). */
let lastChunk: { rows: number; start: number } | null = null
let frameScheduler = listFrameScheduler()

const keyedGroups = computed(() =>
    props.groups.map((group) => ({
        group,
        keys: group.rows.map((row) => rowKey(group.id, row.id)),
    })),
)
const allKeys = computed(() => keyedGroups.value.flatMap((entry) => entry.keys))

/** The groups with their drawn rows; a group none of whose rows is drawn yet is left out. */
const drawnGroups = computed(() => {
    const keys = drawn.value
    const result: { group: Group; rows: readonly Row[] }[] = []
    for (const { group, keys: groupKeys } of keyedGroups.value) {
        let count = 0
        for (const key of groupKeys) {
            if (keys.has(key)) {
                count++
            }
        }

        if (count === groupKeys.length) {
            result.push({ group, rows: group.rows })
        } else if (count > 0) {
            result.push({
                group,
                rows: group.rows.filter((_, index) => keys.has(groupKeys[index]!)),
            })
        }
    }
    return result
})

function cancelFrame(): void {
    if (frame !== undefined) {
        frameScheduler?.cancel(frame)
        frame = undefined
    }
}

/** Rows of the list wait for their frame (drawn only ever holds keys of the list). */
const drawing = computed(() => drawn.value.size < allKeys.value.length)

function hasPending(): boolean {
    return drawing.value
}

/** Draws the keys in addition to the drawn rows (with the next update of the DOM). */
function draw(keys: readonly string[]): void {
    if (keys.length > 0) {
        drawn.value = new Set([...drawn.value, ...keys])
    }
}

/** Draws the next chunk at the next frame, as long as rows wait. */
function scheduleChunk(): void {
    if (frame !== undefined || !frameScheduler || !hasPending()) {
        return
    }

    frame = frameScheduler.request(() => {
        frame = undefined
        // The frame of the last chunk is over: it took from drawing its rows until now.
        const now = performance.now()
        if (lastChunk) {
            budget = nextListBudget(budget, lastChunk.rows, now - lastChunk.start)
            lastChunk = null
        }

        if (skipFrame) {
            skipFrame = false
            scheduleChunk()
            return
        }

        const chunk = nextListChunk(allKeys.value, drawn.value, budget)
        if (chunk.keys.length === 0) {
            return
        }

        // Rows inserted above the drawn ones would push the row in view down.
        const restore = chunk.above
            ? captureScrollAnchor(listElement.value, "[data-part='list-row']")
            : undefined
        lastChunk = { rows: chunk.keys.length, start: now }
        draw(chunk.keys)
        void nextTick(() => {
            restore?.()
            scheduleChunk()
        })
    })
}

// New rows: the first chunk with this update, the rest in the next frames. Keys of rows that left
// the list are forgotten, so a row that comes back is drawn anew like any new row.
watch(
    allKeys,
    (keys) => {
        frameScheduler = listFrameScheduler()
        const present = new Set(keys)
        const kept = [...drawn.value].filter((key) => present.has(key))
        const next = new Set(kept)
        if (!frameScheduler) {
            drawn.value = present
            return
        }

        const first = nextListChunk(keys, next, budget)
        for (const key of first.keys) {
            next.add(key)
        }
        drawn.value = next
        skipFrame = true
        lastChunk = null
        scheduleChunk()
    },
    { immediate: true },
)

onBeforeUnmount(cancelFrame)

const drawnRowIds = computed(
    () => new Set(drawnGroups.value.flatMap((entry) => entry.rows.map((row) => row.id))),
)

/** Draws every waiting row up to the one at the index of the list at once. */
function drawUpTo(index: number): void {
    const keys = allKeys.value
    draw(keys.slice(0, index + 1).filter((key) => !drawn.value.has(key)))
}

/**
 * Draws the group that starts at the position (data-position) at once, with the rows before it
 * that still wait: a jump to it then finds it. Does nothing if no group starts there.
 */
function revealPosition(position: number): void {
    let index = -1
    for (const { group, keys } of keyedGroups.value) {
        index += keys.length
        if (group.position === position) {
            drawUpTo(index)
            return
        }
    }
}

async function focusRow(rowId: string): Promise<void> {
    if (!drawnRowIds.value.has(rowId)) {
        const index = order.value.indexOf(rowId)
        if (index >= 0) {
            drawUpTo(index)
        }
    }
    await nextTick()
    document.getElementById(rowElementId(rowId))?.focus()
}

function apply(next: RowSelection, rowId: string, focus: boolean): void {
    anchor = next.anchor
    selection.value = next.ids
    selected.value = rowId
    if (focus) {
        void focusRow(rowId)
    }
}

function select(rowId: string, mode: SelectionMode = 'only', focus = false): void {
    apply(choose(current(), order.value, rowId, props.multiSelect ? mode : 'only'), rowId, focus)
}

function selectForMenu(rowId: string): void {
    const next = props.multiSelect
        ? chooseForMenu(current(), order.value, rowId)
        : choose(current(), order.value, rowId, 'only')
    apply(next, rowId, false)
}

/** Kind of the pointer of the last press, to tell taps from clicks. */
let lastPointerType = ''
let menuOpened = false

const longPress = useLongPress<string>((rowId, x, y) => {
    menuOpened = true
    selectForMenu(rowId)
    emit('row-menu', rowId, x, y)
})

function onClick(event: MouseEvent, rowId: string): void {
    const mode = selectionMode(event)
    select(rowId, mode, props.multiSelect && mode !== 'only')
    if (props.activateOnTap && lastPointerType === 'touch' && !menuOpened) {
        emit('row-activate', rowId)
    }

    menuOpened = false
}

/** Shift and Ctrl with a click choose rows; they must not select the text of the list. */
function onMousedown(event: MouseEvent): void {
    if (props.multiSelect && selectionMode(event) !== 'only') {
        event.preventDefault()
    }
}

function openGroupJump(event: MouseEvent, group: ListGroup<Row>): void {
    emit('group-jump', group.position, event.currentTarget as HTMLElement)
}

/** The arrow down key moves from the heading of a group to its first row. */
function onGroupJumpKeydown(event: KeyboardEvent, group: ListGroup<Row>): void {
    const first = group.rows[0]
    if (event.key === 'ArrowDown' && first) {
        event.preventDefault()
        select(first.id, 'only', true)
    }
}

function activate(rowId: string): void {
    select(rowId)
    emit('row-activate', rowId)
}

function onContextMenu(event: MouseEvent, rowId: string): void {
    if (!props.rowMenu) {
        return
    }

    event.preventDefault()
    longPress.cancel()
    selectForMenu(rowId)
    emit('row-menu', rowId, event.clientX, event.clientY)
}

function onPointerdown(event: PointerEvent, rowId: string): void {
    lastPointerType = event.pointerType
    menuOpened = false
    if (props.rowMenu) {
        longPress.onPointerdown(event, rowId)
    }
}

function openMenuAtRow(event: KeyboardEvent, rowId: string): void {
    event.preventDefault()
    selectForMenu(rowId)
    const rect = (event.currentTarget as HTMLElement).getBoundingClientRect()
    emit('row-menu', rowId, rect.left, rect.bottom)
}

function onKeydown(event: KeyboardEvent, rowId: string): void {
    if (props.rowMenu && isMenuKey(event)) {
        openMenuAtRow(event, rowId)
        return
    }

    const rows = allRows.value
    const index = rows.findIndex((row) => row.id === rowId)
    const target = {
        ArrowDown: rows[index + 1],
        ArrowUp: rows[index - 1],
        Home: rows[0],
        End: rows[rows.length - 1],
    }[event.key]

    if (event.key === 'Enter') {
        event.preventDefault()
        activate(rowId)
        return
    }

    if (event.key === ' ') {
        event.preventDefault()
        select(rowId, selectionMode(event))
        return
    }

    if (
        props.multiSelect &&
        (event.ctrlKey || event.metaKey) &&
        !event.shiftKey &&
        event.key.toLowerCase() === 'a'
    ) {
        event.preventDefault()
        apply(chooseAll(current(), order.value), rowId, false)
        return
    }

    if (target) {
        event.preventDefault()
        if (props.multiSelect && (event.ctrlKey || event.metaKey) && !event.shiftKey) {
            // Ctrl with an arrow key moves the focus only; Ctrl+Space then adds the row.
            selected.value = target.id
            void focusRow(target.id)
        } else {
            select(target.id, event.shiftKey ? 'range' : 'only', true)
        }
    }
}

const context: ListContext<Row> = {
    rowElementId,
    titleId,
    onClick,
    onMousedown,
    activate,
    onKeydown,
    onContextMenu,
    onPointerdown,
    onPointermove: (event) => longPress.onPointermove(event),
    cancelLongPress: () => longPress.cancel(),
    openGroupJump,
    onGroupJumpKeydown,
}
provide(listContextKey, context as unknown as ListContext)

defineExpose({ revealPosition, drawing })
</script>

<template>
    <div
        ref="listElement"
        data-part="list"
        role="grid"
        aria-readonly="true"
        :aria-label="label"
        :aria-multiselectable="multiSelect ? 'true' : undefined"
        :data-state="state"
    >
        <div data-part="list-header" role="row">
            <span
                v-for="column in columns"
                :key="column.id"
                data-part="list-column"
                role="columnheader"
                :data-column="column.id"
            >
                <span data-part="label">{{ column.label }}</span>
            </span>
        </div>
        <BaseListGroup
            v-for="entry in drawnGroups"
            :key="entry.group.id"
            :group="entry.group"
            :rows="entry.rows"
            :columns="columns"
            :selected="selectedByGroup.get(entry.group.id)"
            :tab-stop="tabStopGroup === entry.group.id ? tabStop : undefined"
            :info="!!slots['group-info'] && entry.group.info !== false"
            :group-jump="groupJump"
            :group-jump-open="groupJumpOpen"
            :group-jump-hint="groupJumpHint"
        >
            <template #cell="cellProps">
                <slot name="cell" v-bind="cellProps" />
            </template>
            <template #group-info="infoProps">
                <slot name="group-info" v-bind="infoProps" />
            </template>
        </BaseListGroup>
    </div>
</template>
