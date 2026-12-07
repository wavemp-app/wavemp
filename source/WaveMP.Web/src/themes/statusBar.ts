/**
 * The status bar beside the page instead of above it, as on the outer screen of a foldable iPhone:
 * iOS shows it as a column right of the installed app, narrows the page by its width and paints it
 * opaque in the background color of a fixed element along the right edge of the page that is at
 * least 6 pixels wide. Without one it takes the color of whatever lies at the edge. The page reports
 * no safe area for it; only the screen is wider than the page.
 */

/** Attribute on <html> with the side of the status bar beside the page ("right"), if there is one. */
export const statusBarSideAttribute = 'data-status-bar-side'

/** Widest column of the status bar beside the page; a wider gap is a window beside another app. */
const maxSideWidth = 120

/** Narrowest gap counted as a column; smaller ones are rounding. */
const minSideWidth = 6

/** What the side of the status bar is read from. */
export interface StatusBarView {
    readonly innerWidth: number
    readonly innerHeight: number
    readonly screen: { readonly width: number; readonly height: number }
    readonly standalone: boolean
}

/**
 * The side of the status bar beside the page, or null when it is above the page (or there is none):
 * only the installed app, as high as the screen, narrower than the screen by the width of a column.
 * The screen of iOS keeps its upright width when turned, so a page turned sideways is wider than it.
 */
export function statusBarSide(view: StatusBarView): 'right' | null {
    if (!view.standalone || view.innerHeight < view.screen.height - 1) {
        return null
    }
    const gap = view.screen.width - view.innerWidth
    return gap >= minSideWidth && gap <= maxSideWidth ? 'right' : null
}

/** The current view of the window. */
function viewOf(win: Window): StatusBarView {
    return {
        innerWidth: win.innerWidth,
        innerHeight: win.innerHeight,
        screen: { width: win.screen.width, height: win.screen.height },
        standalone: win.matchMedia?.('(display-mode: standalone)').matches ?? false,
    }
}

/** Sets or removes the attribute of the side of the status bar on <html>. */
export function applyStatusBarSide(doc: Document, side: 'right' | null): void {
    const root = doc.documentElement
    if (side) {
        root.setAttribute(statusBarSideAttribute, side)
    } else {
        root.removeAttribute(statusBarSideAttribute)
    }
}

/**
 * Keeps the attribute of the side of the status bar up to date: iOS narrows the page only after
 * the start, so it is read again on every resize. Returns a function that stops watching.
 */
export function watchStatusBarSide(win: Window = window): () => void {
    const update = () => applyStatusBarSide(win.document, statusBarSide(viewOf(win)))
    update()
    win.addEventListener('resize', update)
    return () => win.removeEventListener('resize', update)
}
