import type { InjectionKey } from 'vue'
import type { ListGroup, ListRowBase } from './BaseList.vue'

/**
 * What the groups of a BaseList take from the list: the ids of their elements and the handlers of
 * their rows and headings. One object for the lifetime of the list, so it never makes a group draw
 * itself again.
 */
export interface ListContext<Row extends ListRowBase = ListRowBase> {
    rowElementId(rowId: string): string
    titleId(groupId: string): string
    onClick(event: MouseEvent, rowId: string): void
    onMousedown(event: MouseEvent): void
    activate(rowId: string): void
    onKeydown(event: KeyboardEvent, rowId: string): void
    onContextMenu(event: MouseEvent, rowId: string): void
    onPointerdown(event: PointerEvent, rowId: string): void
    onPointermove(event: PointerEvent): void
    cancelLongPress(): void
    openGroupJump(event: MouseEvent, group: ListGroup<Row>): void
    onGroupJumpKeydown(event: KeyboardEvent, group: ListGroup<Row>): void
}

export const listContextKey: InjectionKey<ListContext> = Symbol('list')
