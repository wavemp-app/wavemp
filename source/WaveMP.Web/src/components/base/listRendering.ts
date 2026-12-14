// Drawing the rows of a long list over several frames (BaseList). A page of a song list holds 100
// rows of about 40 elements each; creating, styling and laying them out in one go blocks the page
// for several hundred milliseconds. BaseList therefore draws the rows that are new in chunks, one
// chunk per frame, and adapts the size of the chunks to the time the frame of a chunk took (script,
// style, layout and painting, which differ a lot between themes and devices). Rows that are drawn
// stay drawn; only new rows wait for their frame.

/** Key of a row within its group: a row that moves to another group is drawn anew. */
export function rowKey(groupId: string, rowId: string): string {
    return `${groupId}\u0000${rowId}`
}

/** The rows to draw next, and whether they lie above all rows drawn so far. */
export interface ListChunk {
    readonly keys: readonly string[]
    /**
     * The chunk is inserted above the drawn rows (the list loaded its previous page): the page
     * keeps the row in view in place while it is inserted.
     */
    readonly above: boolean
}

/**
 * The next rows to draw of a list (keys in the order of the list), at most budget of them: first
 * the rows above the first drawn row, the nearest first, then the rows after it from the top.
 */
export function nextListChunk(
    keys: readonly string[],
    drawn: ReadonlySet<string>,
    budget: number,
): ListChunk {
    const limit = Math.max(1, Math.floor(budget))
    const first = keys.findIndex((key) => drawn.has(key))
    if (first > 0) {
        return { keys: keys.slice(Math.max(0, first - limit), first), above: true }
    }

    const chunk: string[] = []
    for (const key of keys) {
        if (!drawn.has(key)) {
            chunk.push(key)
            if (chunk.length >= limit) {
                break
            }
        }
    }

    return { keys: chunk, above: false }
}

/**
 * Rows of the first chunk, and of every chunk before the first one was timed: about a screen of a
 * phone. The first chunk is drawn with the update that brings the rows, together with the rest of
 * the page, so it is kept small; the next chunks grow to the time their frames take.
 */
export const initialListBudget = 15

/** Bounds of the rows of a chunk. */
export const minListBudget = 5
export const maxListBudget = 60

/**
 * Milliseconds the frame of a chunk may take, from drawing its rows to the next frame (script,
 * style, layout and painting): far below 200 ms, so other work of the page (e.g. a response that
 * arrives) fits into the same frame.
 */
export const listChunkTarget = 50

/**
 * Rows of the next chunk: as many as fit into the target at the speed of the last chunk, which
 * took the milliseconds for its rows. It grows by half at most, since a frame that waited for the
 * screen (about 16 ms) says little about how long more rows take.
 */
export function nextListBudget(budget: number, rows: number, milliseconds: number): number {
    if (rows <= 0 || milliseconds <= 0) {
        return budget
    }

    const fitting = Math.floor((rows * listChunkTarget) / milliseconds)
    const growing = Math.max(minListBudget, Math.floor(rows * 1.5))
    return Math.min(maxListBudget, growing, Math.max(minListBudget, fitting))
}

/** Calls back at the next frame; replaceable in tests. */
export interface ListFrameScheduler {
    request(callback: () => void): unknown
    cancel(handle: unknown): void
}

function animationFrames(): ListFrameScheduler | null {
    if (typeof requestAnimationFrame !== 'function') {
        return null
    }

    return {
        request: (callback) => requestAnimationFrame(() => callback()),
        cancel: (handle) => cancelAnimationFrame(handle as number),
    }
}

let scheduler: ListFrameScheduler | null = animationFrames()

/** The scheduler of the frames, or null: lists then draw all rows at once (unit tests). */
export function listFrameScheduler(): ListFrameScheduler | null {
    return scheduler
}

/** Replaces the scheduler of the frames; null draws all rows at once. */
export function setListFrameScheduler(value: ListFrameScheduler | null): void {
    scheduler = value
}

/**
 * The groups of a list, where a group equal to the one with its id before (equal) is that object
 * again: a group of BaseList whose object stays the same is not drawn again. Returns the groups
 * and the map for the next call.
 */
export function keepUnchangedGroups<T extends { readonly id: string }>(
    previous: ReadonlyMap<string, T>,
    next: readonly T[],
    equal: (before: T, after: T) => boolean,
): { groups: T[]; byId: Map<string, T> } {
    const byId = new Map<string, T>()
    const groups = next.map((group) => {
        const before = previous.get(group.id)
        const kept = before && equal(before, group) ? before : group
        byId.set(group.id, kept)
        return kept
    })
    return { groups, byId }
}
