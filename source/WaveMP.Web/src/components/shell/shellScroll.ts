// The app never scrolls as a whole, only its areas (THEMING.md): it is as high as the screen and
// clips what reaches beyond it (overflow hidden). Hidden still leaves it a scroll area that the
// browser scrolls for a scrollIntoView or a focus: when a part of a theme sticks out (the indicator
// of the bottom navigation of Accent reached one pixel below the screen), a row near the end of the
// content scrolled to its start needs more than the content can scroll, and the rest moved the whole
// app up. overflow clip would prevent that, but then pictures that load lazily no longer load
// before they come into view: the browser measures their distance to the screen only through areas
// that scroll.

/** Puts the app back in place when something scrolled it. */
export function keepShellInPlace(shell: Element): void {
    if (shell.scrollTop !== 0 || shell.scrollLeft !== 0) {
        shell.scrollTo(0, 0)
    }
}
