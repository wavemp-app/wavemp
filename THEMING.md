# WaveMP Theme API

Version 18

This document describes how themes change the look of the WaveMP web app: the parts of the DOM a theme can address, their states, the CSS variables and the icons. It is meant for theme authors.

## Overview

A theme is exactly one CSS file plus its graphics and, if it brings its own, its fonts. The themes shipped with WaveMP live in `/assets/web/themes/<id>/` and are served as `/themes/<id>/theme.css`, their graphics under `/themes/<id>/images/` and their fonts (WOFF2, with the license text) under `/themes/<id>/fonts/`; Midnight, for example, ships the font Selawik (SIL Open Font License 1.1), so it looks the same on every system. Admins can upload further themes as ZIP packages, see [Uploaded themes](#uploaded-themes). The app loads the active theme with a `<link id="wavemp-theme">` element.

The DOM is the same for every theme, except where a theme switches on one of the [Layout options](#layout-options) on the desktop. Every element a theme can address has a stable `data-part` attribute, for example `data-part="transport"` or `data-part="btn-play"`. States are expressed with `data-state` tokens and ARIA attributes. Icons and labels are always separate child elements (`data-part="icon"`, `data-part="label"`), so the pseudo-elements `::before` and `::after` of all areas and buttons are free for the theme, for example for gloss and glow effects.

The root element carries the active theme, its shown variant and the version of this API:

```html
<html lang="en" data-theme="midnight" data-theme-variant="dark" data-theme-api="18">
```

Every profile chooses its theme on the settings page, for all its devices or only for the device it is used on; the app switches it at once, without reloading the page. A theme can have a light and a dark variant, see [Variants](#variants).

A theme can change everything: colors, graphics, fonts, sizes and the desktop layout. Only the mobile layout is fixed (see [Responsive layout](#responsive-layout)).

Selectors should use attribute selectors with the part names, for example:

```css
[data-part='transport'] [data-part='btn-play']:hover {
    --wmp-image-play-button-hover: url('/themes/example/images/play-hover.svg') center / 100% 100% no-repeat;
}
```

Every element with a `data-part` also carries the class `wmp-part-<name>` of its part, for example `class="wmp-part-btn-play"`, and no other class of this form. Browsers sort the rules of a stylesheet by the classes of the element they style, but all attribute selectors of one attribute into one group: with the part names in attribute selectors, every element of the page is tested against nearly every rule, which makes long lists slow to show. The build of WaveMP therefore rewrites every exact part selector (`[data-part='x']`) of the base styles and of the shipped themes to the class of the part (`.wmp-part-x`); both have the same specificity and match the same elements. Themes keep writing attribute selectors, as above. An uploaded theme is not rewritten: its rules match the same elements, but it can use the class selectors itself where speed matters. Other classes the DOM may carry are no part of this API.

## Cascade

The base styles of WaveMP live completely in cascade layers (`wavemp.reset`, `wavemp.base`, `wavemp.components`, `wavemp.layout`, `wavemp.dev`, `wavemp.mobile`). A theme has no layer, so its rules always win against the base styles, independent of specificity and loading order. Rules of the theme are therefore simple and need no `!important`.

Rules for theme files:

- No `@layer` rules: the theme must stay outside the layers of the base.
- No `@import` rules and no external URLs (`http:`, `https:` or `//`): a theme only uses its own files.
- Every `url()` is root-absolute, for example `url('/themes/midnight/images/glass-button.svg')`. Relative URLs inside CSS variables are resolved against the stylesheet that uses the variable (the base CSS of the app), not against the theme file, so they would point to the wrong place.
- `[hidden]` always hides an element; this cannot be overridden.

## Responsive layout

The layout uses CSS Grid with `grid-template-areas`. The names of the grid areas are the part names, for example `header`, `toolbar`, `sidebar`, `content`, `transport` and `bottom-nav`.

- **Below 64rem** (`@media (width < 64rem)`), the fixed mobile base applies to every theme: a header with menu button, logo, server status and profile button, the search as toolbar, the content, the transport bar as mini player above the bottom navigation, the sidebar as drawer and the full-screen player (`transport` with the state `expanded`: `swipe-grip` and `btn-collapse` at the top, the cover with `player-media` and the title, `player-view-switch` while it is open, then the actions, the seek bar and the controls; on a phone held sideways (`orientation: landscape` and less than 32rem high) the actions move into the top row, at its end, the cover and the title take the left half and the seek bar and the controls lie in the middle of the right half; swiped down it follows the finger with `translate`). Its layout properties are `!important` inside a cascade layer and cannot be changed by a theme, not even with `!important`. Colors, graphics, fonts and sizes still come from the theme. On detail pages (with a `detail-header`) the mobile base hides `content-title` visually, because `detail-title` shows the name.
- **From 64rem on** (`@media (width >= 64rem)`), the layout of the theme applies. The base provides a neutral desktop layout that a theme replaces in its own `@media (width >= 64rem)` rules. The breakpoint is fixed, because media queries cannot use variables.

The app fills the screen up to its edges (`viewport-fit=cover`). The installed app on iPhone and iPad has an opaque status bar (`apple-mobile-web-app-status-bar-style` `default`), which iOS draws in the theme color, like the status bar of any other app; its content starts below the status bar, so its safe area at the top is 0. iOS takes the color of that status bar from the background color of a fixed element at the top edge of the page that is at least a few points high; without one it lays a blur of the page under the status bar. The shell provides that element (`status-bar-backdrop`, below). `app` is exactly as high as the screen, the variable `--wmp-app-height` of the base (themes do not set it, and a theme cannot make `app` higher or lower): `100dvh` in a browser tab; in the installed app (`display-mode: standalone`) `min(100lvh, 100dvh + env(safe-area-inset-top))`, the same value with an opaque status bar, and the whole screen in apps installed before with a translucent status bar, where iOS measures the dynamic viewport too short at launch. Overlays of a theme that cover the whole screen should be as high as `--wmp-app-height`, never `100vh`.

The safe areas belong to the shell, not to the theme:

- **Top:** the area of the shell at the top is as high as the variable `--wmp-safe-area-top` of the base (themes do not set it): `env(safe-area-inset-top)` in a browser tab (0 without a safe area at the top, for example on the desktop), and in the installed app (`display-mode: standalone`) at least `0.75rem`, also where the safe area at the top is 0 because of the opaque status bar. `status-bar-backdrop` is a fixed, opaque strip of that height. It shows the color of the status bar without its transparency as background color (`--wmp-theme-color`, or `--wmp-player-theme-color` while the full-screen player is open, see [Status bar and header](#status-bar-and-header)) and lies above every area of the app, also above the drawer and the full-screen player, which start below it. It is one element of the page before `profile-select` and `app`, kept while the page switches between them (on the iPad, iOS kept the blur when the strip was replaced). It is not a part a theme can style: all its properties are locked (a layered `!important`), so a theme cannot hide, move, blur or tint it, and a theme color with transparency is laid over an opaque color. Glass and backgrounds of a theme therefore always start below the safe area at the top; nothing blurred or translucent shows under the status bar. `app` pads `--wmp-safe-area-top` at the top and the safe areas at the sides; below 64rem this padding is locked as well. On the desktop a theme that sets the padding of `app` keeps at least `var(--wmp-safe-area-top)` at its top, otherwise the strip covers the top of its areas; overlays of a theme that cover the whole screen keep their content below it the same way.
- **Status bar beside the page:** on the outer screen of a foldable iPhone the installed app has its status bar in a column right of the page; iOS narrows the page by the width of that column and reports no safe area for it, and paints it in the background color of a fixed element along the whole right edge of the page that is at least 6 pixels wide. While the app sees such a column (installed app, as high as the screen and narrower than it by at most 120 points), the root element has `data-status-bar-side="right"`, and the strip `status-bar-side` of the shell, `0.75rem` wide, shows the color of the status bar without its transparency along the right edge, like `status-bar-backdrop`, and is locked like it. The variable `--wmp-safe-area-right` of the base (themes do not set it) is the width of the area of the shell at the right edge, `env(safe-area-inset-right)` or, with the status bar beside the page, at least `0.75rem`; `app` pads it at the right, and below 64rem, where the areas reach into the safe areas at the sides, `header`, `toolbar`, `content`, `transport` and `bottom-nav` pad it inside instead of `env(safe-area-inset-right)`. A theme that pads the right edge of these areas for the safe area uses `var(--wmp-safe-area-right)`.
- **Bottom:** below 64rem `bottom-nav` is the tab bar of the shell: its background reaches the bottom edge and the edges at the sides, and only its entries keep out of the safe areas. Its padding (`env(safe-area-inset-bottom)` at the bottom, once, and the safe areas at the sides), margin and height are locked; spacing of a theme goes into `bottom-nav-item`. On the desktop the transport bar pads its bottom with `env(safe-area-inset-bottom)`; themes that set the padding of `transport` on the desktop should keep `max(..., env(safe-area-inset-bottom))` at its bottom.
- **Sides:** below 64rem the mobile base moves the safe areas at the sides (a phone held sideways) from `app` into the areas: `header`, `toolbar`, `content`, `transport`, `bottom-nav` and the drawer reach the edges of the screen with their backgrounds and pad their content with `max(..., env(safe-area-inset-left))` and `max(..., env(safe-area-inset-right))`; themes that set the padding of these areas below 64rem should keep that.

The page itself never scrolls: `app` is exactly as high as the screen, and only its areas scroll (`sidebar` and `content`, on Now Playing also `queue`, and the docked `queue-pane`), each with `overscroll-behavior: contain`. `sidebar` and `content` are containing blocks (`position: relative`), so absolutely positioned content inside them, for example a hidden label, cannot make the page wider or higher. A theme that makes other areas scroll should do the same. When another page opens, the app scrolls `content` (and the window) back to its top; back and forward (and `btn-detail-back`) return to the position the page had when it was left. Pages with lists (the home page, the library and its search, albums, artists, genres, years, the playlists, the review inbox of the administration) stay in the background with their loaded content while another page is shown, so back and forward find them unchanged, however far their list was loaded; a theme should therefore not rely on a page being built anew. Changes of the query alone (sorting, the scope of the library, the search term) keep the position.

The DOM is a superset: all areas exist on every device, including `tabs` and `bottom-nav`, `logo`, `content-title`, `btn-menu`, `sidebar-backdrop`, `btn-sidebar-toggle` and `btn-collapse`. The desktop layout of a theme decides which of them are visible. A part that is hidden in a grid layout should get `display: none`; parts that are not part of `grid-template-areas` would otherwise create implicit grid cells. To hide a label or a title but keep it for assistive technology, use the pattern from [Rules](#rules).

These parts are grids with named areas:

| Grid | Areas | Base desktop layout |
|---|---|---|
| `app` | `header`, `toolbar`, `sidebar`, `content`, `queue-pane`, `transport`, `bottom-nav` | `'header header' 'toolbar toolbar' 'sidebar content' 'transport transport'`; with the docked play queue ([Layout options](#layout-options)) `'header header header' 'toolbar toolbar toolbar' 'sidebar content queue-pane' 'transport transport transport'` |
| `header` | `btn-menu`, `logo`, `nav-history`, `breadcrumb`, `tabs`, `server-status`, `btn-profile` | `'logo nav-history tabs server-status btn-profile'`; for admins `'logo nav-history tabs . server-status btn-profile'`, the empty cell takes `btn-review-inbox`. With the breadcrumb in the header ([Layout options](#layout-options)) `'logo nav-history breadcrumb tabs server-status btn-profile'`, for admins `'logo nav-history breadcrumb tabs . server-status btn-profile'` |
| `toolbar` | `breadcrumb`, `view-switch`, `sort`, `search` | `'breadcrumb view-switch sort search'`; with the breadcrumb in the header its cell stays empty |
| `transport` | `seek`, `now-playing-mini`, `transport-controls`, `now-playing-actions`, `mode-switch`, `btn-collapse` | `'seek seek seek seek seek' 'now-playing-mini now-playing-mini transport-controls now-playing-actions mode-switch'` with the columns `repeat(2, minmax(0, 1fr)) auto repeat(2, minmax(auto, 1fr))`: two tracks on each side keep the transport controls in the middle while there is room; the tracks of `now-playing-actions` (`justify-self: start`) and `mode-switch` (`justify-self: end`) never get narrower than their content (both parts have `min-inline-size: min-content`), so in a narrow window the song gives up width and the controls move towards the start instead of the two running into each other. A theme that rearranges `transport` places `now-playing-actions` in an area of its own as well |

The `list` is no grid with areas but one grid with columns: `list-header`, `list-group`, `list-group-rows` and `list-row` are subgrids (`grid-template-columns: subgrid`) that span all columns of the list, so column headers and cells share the same columns and stay in line while the list scrolls and its width changes. Its columns are `--wmp-list-columns`; on the desktop, the base puts a first column of `--wmp-list-group-info-width` in front of them for `list-group-info` (`grid-column: 1`), lets `list-group-rows` and the first `list-column` start in the second column and lets `list-group-header` span all columns. On mobile, `list-group-info` spans all columns above the rows. Column headers and cells get the padding at the start and end of the row (`--wmp-space-s` on the first and the last one); `list-header` and `list-row` have no padding and no border of their own. A theme keeps them in line as long as it gives `list-column` and `list-cell` the same padding and border widths, and draws frames of rows inside them (for example with an inset `box-shadow`) instead of with a `border`. Column headers clip their content at their column; the `label` of the column header `favorite` is too wide for the heart column and is kept for assistive technology only. The video `badge` of a song sits before its title in the `list-cell` `title`; while one song of the list has a video (state `has-video` of `list`), the column header and the cells `title` are grids with a first column of `--wmp-list-badge-width` for the badge and a second one for the `label`, so the titles of songs with and without a video stay in line on the desktop and on phones. Phones leave out the column `artist`; there the `list-subtitle` after the `label` names the artist of the song as a second line below its title wherever the list does not name it otherwise (state `other-artist`: compilations, plain lists, playlists and songs of other artists than the album), in a `list` with the state `has-video` in the second row of the grid of the cell.

The `logo` in `header` is a link to the start page on every device; the base keeps the color of the header for it and draws no underline.

On the desktop, the profile can collapse the sidebar with `btn-sidebar-toggle`; the choice is kept per profile. The collapsed `sidebar` has the state `collapsed` and shows only the icons of the tree: the base hides the `label`s of the `tree-item`s visually (they show as tooltip and stay for assistive technology), leaves out `tree-toggle` and the indentation. While it is collapsed, the base sets `--wmp-sidebar-width` on `app` to `--wmp-sidebar-collapsed-width`, so the base layout and every theme layout that sizes the sidebar column with `var(--wmp-sidebar-width)` narrow it; a theme that sets `--wmp-sidebar-width` should do so on `:root`, not on `app`. On mobile the drawer always shows the whole tree and the mobile base hides `btn-sidebar-toggle`.

Example of a desktop layout with the sidebar on the right:

```css
@media (width >= 64rem) {
    [data-part='app'] {
        grid-template-areas:
            'header header'
            'toolbar toolbar'
            'content sidebar'
            'transport transport';
        grid-template-columns: minmax(0, 1fr) var(--wmp-sidebar-width);
    }
}
```

### Status bar and header

`--wmp-theme-color` is the one color of the status bar and of the area at the top. The strip `status-bar-backdrop` shows it, iOS paints the status bar of the installed app in it (taken from that strip), and the app hands it to the browser as `<meta name="theme-color">` for the bars of the browser, uses it as background of the root element and remembers it for the next start (so the installed app starts with the status bar of the theme it showed last). In the installed app the status bar lies directly on top of the area at the top of `app` (the `header`, or the area the desktop layout of the theme puts there, such as `transport`), so the two have to look like one surface, in every variant and right after a change of the theme:

- **Same color at the seam:** set `--wmp-theme-color` to the color of the top edge of that area, for a translucent area the color it shows over what lies behind it. If the desktop layout has another area at the top, set the color of that area in its `@media (width >= 64rem)` rules.
- **No edge under the status bar:** the area starts in exactly that color. No border, light line, inset shadow, gloss split, picture or grain at its top: its top `0.5rem` stays within a few shades of the theme color.
- **No band of another color:** the background of its upper half stays close to the theme color. A glossy bar whose upper half is lighter or darker than the rest turns the plain status bar above it into a band of another color (on the black header of Midnight, a grey band); paint such a bar in the color of its body from its top edge on, or let it change only gradually.

A theme whose header has a gloss, a gradient across the width, a picture or glass over a field may keep it in a browser tab and give the installed app a plain version in `@media (display-mode: standalone)` (with `and (width >= 64rem)` for the desktop layout only), including another `--wmp-theme-color` there; the shipped themes do this. If the header becomes plainer under `prefers-reduced-transparency: reduce` or `prefers-contrast: more`, set the theme color to match there as well. The app hands the theme color to the browser again after a change of the theme or its variant (once its stylesheet is loaded) and whenever the layout, the display mode, reduced transparency, more contrast or forced colors change (`themeColorMediaQueries` in `src/themes/themes.ts`); the strip itself follows the variable at once. On the iPhone, iOS paints the status bar in the new color right away; the iPad keeps the color of the launch for as long as the app runs (also after it was in the background) and shows the new one from the next launch on. So after a change of the theme or its variant on the settings page, the installed app on the iPad starts once more by itself (a reload, `src/themes/launchStatusBar.ts`), as soon as the change is saved and no music plays there; while music plays, a second `field-hint` (`data-item="theme-restart"`, `role="status"`) in the `field` `theme` says that the app restarts once the music is paused. Themes need nothing for it. The WebKit test `tests/webkit/installed-app.spec.ts` compares the pixels of the strip with the area below it in every shipped theme and variant, right after choosing it on the settings page: at most 2 per channel at the top row, 6 over the top `0.5rem` and 24 over the background of the upper half.

**Above the full-screen player.** Below 64rem the full-screen player (`transport` with the state `expanded`) covers the app right below the status bar, and the status bar continues the player instead of the header, as in native apps. While the player is open, the root element has `data-full-player="open"` and the color of the status bar is `--wmp-player-theme-color` (default `var(--wmp-theme-color)`): the strips `status-bar-backdrop` and `status-bar-side` show it, and the app hands it to the browser as `<meta name="theme-color">` (a color mixed from others as `#rrggbb`). Once the player closes, the theme color applies again; the color remembered for the next start stays the theme color, as the app always starts with the player closed. The base keeps the current color of the status bar in its variable `--wmp-status-bar-color` (`--wmp-theme-color`, or `--wmp-player-theme-color` while the player is open below 64rem); themes do not set it, it is locked. The rules above apply to the top of the player as well:

- Set `--wmp-player-theme-color` to the plain, opaque color of the top edge of the player.
- Let the player start in exactly that color: without the top border or the inset highlight of the transport bar (`border-block-start: 0` and `box-shadow: none` in the state `expanded`), and with glows, pictures, textures and the blurred `artwork-backdrop` fading in only below its top `0.5rem`, for example under a first background layer `linear-gradient(var(--wmp-player-theme-color) 0.5rem, transparent 3.5rem)` or with a `mask-image` of the `artwork-backdrop`.
- The variable may mix in the cover color, for example `color-mix(in srgb, var(--wmp-cover-color, #404040) 55%, #000000)`. The app hands it to the browser again whenever the cover color changes while the player is open, so it uses `--wmp-cover-color` itself, not a registered property of the theme that fades to it: the browser would get the color at the start of the fade.

Further down the player may change its color; the rule of the upper half does not apply to it. As after a change of the theme, the iPhone repaints its status bar when the player opens and closes, while the iPad keeps the color of the launch (on an iPad the full-screen player opens below 64rem only, held upright or in Split View). The WebKit test compares the strip with the top of the open player in every shipped theme and variant on the iPhone and the iPad held upright: at most 2 per channel at the top row and 6 over the top `0.5rem`.

**Above the profile selection.** The profile selection (`profile-select`) is a page without a header, with a background of its own (`--wmp-profile-select-background`). The status bar keeps the theme color there, as the iPad keeps the color of the launch for as long as the app runs (a status bar in another color on the profile selection would stay above the header of the app on an iPad launched there). Instead, in the installed app, the base lays a first layer over the background of the page: the color of the status bar, without its transparency, for `0.5rem` below the area of the shell at the top, fading into the background of the theme over the next `3rem` (`linear-gradient(<color of the status bar> calc(var(--wmp-safe-area-top) + 0.5rem), transparent calc(var(--wmp-safe-area-top) + 3.5rem))`). With the status bar beside the page (`data-status-bar-side="right"`, the strip `status-bar-side`), a second layer fades in from the right edge the same way, over `--wmp-safe-area-right` and the `3.5rem` left of it. So status bar and page look like one surface in every theme without a change to it. A theme sets the background of the page only through `--wmp-profile-select-background`, never `background` of `profile-select` itself, which would replace the layer; it may let glows or pictures start at the top edge, they show below the fade. The WebKit test compares the strip with the top of the profile selection in every shipped theme and variant on the iPhone and the iPad, held upright and sideways: at most 2 per channel at the top row and 6 over the top `0.5rem`; on the outer screen of a foldable iPhone it compares the strip at the side with the right edge of the page the same way.

### Touch targets

Below 64rem, everything a finger taps is at least `--wmp-touch-target-size` high, and never less than `2.75rem` (44 pixels): the `logo` in `header`, `btn-review-inbox`, `btn-group-jump` (the heading of a group), the `tree-item`s of the drawer, the `segment`s, `now-playing-mini`, checkbox `field`s, the `select`s and inputs (through `--wmp-field-height`) and all buttons. Buttons with only an icon (`btn-item-menu`, also on tiles, `btn-favorite`, `btn-dislike`, `btn-clear` of `search`, the icon buttons of `visualization-controls`) and `review-select` are also at least as wide, `btn-preset-picker`, `btn-color-scheme-picker`, the `template-token`s of the layout template and the `chip`s of `genre-chips` and `mood-chips` are as high; the `segment`s of a `segmented-control` are as high and keep the width of their label; `tree-toggle` takes a column of that width and height at the start of its `tree-item`, and the base indents every level of the tree by that column (the start padding of `tree-item` is part of the protected layout), so the entries of a node start below its icon. The minimum sizes are `!important` inside the mobile layer: a theme can make a target larger, not smaller. Links (`link`, `review-title`, `file-selection-title`, `library-issue-title`) are inline blocks with a padding above and below their line, which a theme cannot change either, so they reach the same height without a background of their own. A horizontal `slider` is as high as a touch target and a vertical one as wide (the `slider-thumb` stays small; the whole slider takes the touch); the thin `seek` of the mini player is no touch target. The `chart-bar`s of the statistics are exempt, the table below the chart lists the same numbers. On phones the `meta-item`s of a `list-group-meta` stand in a row that wraps, so their links do not pile up next to the cover, and every `meta-item` of a `detail-info` is as high as a touch target, with name and value centered in it.

### Form fields on touch devices

Safari on iOS zooms the page into a form field that gets the focus while its text is smaller than 16 pixels, and the page stays zoomed in after the field loses the focus. On touch devices (`@media (pointer: coarse)`, phones and tablets of every width) the text of every field a keyboard or picker opens for is therefore at least 16 pixels: `input`s other than checkboxes, radio buttons, sliders, color and file inputs and buttons (the `input`s of `field`s, `search` and `artist-tokens`, the hidden `pin-field` of the PIN pad), every `select` and every `textarea`. The base sets their `font-size` to `max(16px, var(--wmp-font-size-field-touch))`, `!important` inside its layer: a theme cannot make the text of a field smaller there, only larger through `--wmp-font-size-field-touch` (default `1rem`). With a mouse the fields keep the sizes of the theme, so the rule changes nothing on the desktop. Theme authors keep at least 16 pixels for form fields on touch devices; the web app does not lock the zoom of the page (no `maximum-scale`, no `user-scalable=no`), pinching to zoom stays possible. A test checks the computed size of the fields on a phone in every shipped theme. Pixel themes choose between a whole multiple of their native size for `--wmp-font-size-field-touch` and a font that is slightly less crisp in the fields (see [Fonts of an uploaded theme](#fonts-of-an-uploaded-theme)).

## Layout options

Some parts of the desktop layout are optional. A theme switches them on with these variables on `:root`; the app reads them from the computed style of the root element when the theme is loaded or switched and when the window crosses 64rem, and changes the DOM accordingly. A theme may set them in a rule for `:root` or inside its `@media (width >= 64rem)` rules. The defaults keep the DOM and the layout of a theme that sets none of them exactly as they are. Below 64rem no option applies: phones always show the fixed mobile base. An empty or unknown value counts as the default.

| Variable | Values (default first) | Effect on the desktop |
|---|---|---|
| `--wmp-layout-breadcrumb` | `toolbar`, `header` | `header`: the `breadcrumb` (with all its parts) is a child of `header` right after `nav-history` instead of the first child of `toolbar`. There is always exactly one `breadcrumb`. The base gives it the grid area `breadcrumb` of `header` and, for a `header` with a `breadcrumb` (`:has(> [data-part='breadcrumb'])`), the template `'logo nav-history breadcrumb tabs server-status btn-profile'` (for admins with the empty cell for `btn-review-inbox` before `server-status`), in which the breadcrumb takes the free width. A theme with its own `grid-template-areas` for `header` adds the area `breadcrumb` in a rule for `[data-part='header']:has(> [data-part='breadcrumb'])` |
| `--wmp-layout-queue-pane` | `none`, `docked` | `docked`: the play queue is a pane beside the content, the `queue-pane`, a child of `app` right after `content`, on every page but Now Playing (which shows the `queue` itself). It holds the `segmented-control` `queue-pane-view` (`segment`s `queue` and `lyrics`), the `queue-pane-header` with the current song, the `queue` (the same parts as on Now Playing, without `autoplay`) or the `lyrics` of the current song, and the `queue-pane-summary`. The base gives it the grid area `queue-pane` and, for an `app` with a pane (`:has(> [data-part='queue-pane'])`), the template `'header header header' 'toolbar toolbar toolbar' 'sidebar content queue-pane' 'transport transport transport'` with a third column of `--wmp-queue-pane-width`. The pane scrolls itself like `sidebar`; inside it the base lets the `queue` scroll between the current song and the summary, keeping its current entry in view. A theme with its own `grid-template-areas` for `app` adds the area `queue-pane` in a rule for `[data-part='app']:has(> [data-part='queue-pane'])` |
| `--wmp-layout-view-options` | `off`, `on` | `on`: `view-switch` is enabled on the pages that show the songs of the library page by page (songs, recently added, an artist, a genre, a year) and opens the view menu, a `context-menu` with the `menuitemradio` entries `view-grouped` (in the groups of the sort order, the default) and `view-list` (a plain list) with the icon slots of the same names. The choice is part of the address of the page (`?view=list`). In the plain list the `list` has the state `ungrouped` and one `list-group` without `list-group-header` and without `list-group-info`; the base then gives the `list` only the columns `--wmp-list-columns` and lets the column headers and `list-group-rows` start in its first column. A theme with its own `grid-template-columns` for `list` sets them for `[data-part='list'][data-state~='ungrouped']` and `[data-part='list'][data-state~='no-group-info']` as well. While the option is `off`, the lists stay grouped as the server groups their sort order and `view-switch` stays disabled |

`--wmp-queue-pane-width` (`18rem`) is the width of the column of the docked play queue.

Of the shipped themes, Daylight switches on all three options (`assets/web/themes/daylight/theme.css`): it is a working example of a desktop layout with the breadcrumb in the header, the docked play queue with its tabs at the height of the toolbar and the view options.

Example: a theme that shows the breadcrumb in the header on the desktop.

```css
@media (width >= 64rem) {
    :root {
        --wmp-layout-breadcrumb: header;
    }
}
```

## Variants

A theme has one or two variants, `light` and `dark`, both in its one CSS file. The root element always names the shown variant in `data-theme-variant`, also for a theme with one variant. A theme with both variants follows the appearance of the profile (settings: "Light or dark" with `system`, `light` and `dark`; `system` follows the dark mode of the device); a theme with one variant always shows it. The variants of a shipped theme are listed in its registry entry (`source/WaveMP.Web/src/themes/themes.ts`).

The CSS of the theme selects the dark variant with the attribute, never with `@media (prefers-color-scheme)`, because the profile may choose another appearance than the device:

```css
:root {
    --wmp-color-text: #1b1b1b;
    --wmp-color-surface: #fbfbfb;
}

:root[data-theme-variant='dark'] {
    color-scheme: dark;
    --wmp-color-text: #ffffff;
    --wmp-color-surface: #272727;
}
```

The media features a theme may use are `width` (the layout breakpoint), `prefers-reduced-motion`, `prefers-reduced-transparency: reduce`, `prefers-contrast: more`, `forced-colors: active`, `hover: hover`, `pointer: coarse`, `pointer: fine` (see [Scrollbars](#scrollbars)) and `display-mode: standalone` (the installed app, see [Status bar and header](#status-bar-and-header)); a test checks this for the shipped themes.

Each variant has a preview picture for the theme picker of the settings, `/assets/web/themes/<id>/preview-<variant>.webp` (480 pixels wide, the artist overview on the desktop, which shows the chrome of the theme and its cover placeholders), made with `npm run theme:screenshots -- --theme <id> --preview` (see [Checking a theme](#checking-a-theme)).

### Cover color

While a song with a cover is current, the app sets the dominant color of its cover on the root element: `--wmp-cover-color` (for example `rgb(31 92 160)`) and `--wmp-cover-color-contrast` (`#000000` or `#ffffff`, whichever reads better on the cover color). Without a current song or cover both are missing, so a theme always gives a fallback:

```css
[data-part='transport'] {
    background: color-mix(in srgb, var(--wmp-cover-color, #8aa4c8) 35%, transparent);
}
```

The color changes with the song; a theme can let it fade with `transition` on the property that uses it.

## Parts

| Part | Element / role | Parent | Description |
|---|---|---|---|
| `app` | `div` | | Grid of all main areas |
| `header` | `header` | `app` | Top bar |
| `btn-menu` | `button` (`aria-expanded`, `aria-controls`) | `header` | Opens the sidebar as drawer (mobile) |
| `logo` | `a` (in `header`), `span` (in `profile-select`) | `header`, `profile-select` | App logo with `logo-image` and `label`; in `header` a link to the start page |
| `logo-image` | `span` | `logo` | Graphic of the logo (`--wmp-image-logo`) |
| `nav-history` | `div` (`role="group"`) | `header` | Back and forward buttons |
| `btn-back` | `button` | `nav-history` | Back in the history |
| `btn-forward` | `button` | `nav-history` | Forward in the history |
| `tabs` | `nav` | `header` | Main navigation: an `indicator` and one `tab` per entry; tells the active `tab` with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `tab` | `a` (`aria-current`) | `tabs` | Entry of the main navigation with `icon`, `label` and an `indicator` of its own (the arrow of the active tab) |
| `server-status` | `div` (`role="status"`) | `header` | Connection to the server with `status-indicator` and `label` |
| `status-indicator` | `span` | `server-status` | Dot that shows the state |
| `btn-review-inbox` | `a` (`aria-label` with the number, `aria-current`) | `header` | Entry of the review inbox, only for admins: `icon` (slot `review-inbox`), `label` and, while songs are unreviewed, a `badge` with the number as `label`. It has no grid area of its own (`grid-row: 1`): it takes the first free cell of the first row of `header`. The base layouts leave an empty cell (`.`) for it before `server-status`; in a layout without a free cell it gets a new column at the end of the header, so a theme with its own `grid-template-areas` should leave a `.` for it, for example in a rule for `header:has(> [data-part='btn-review-inbox'])`. On mobile it shows the `icon` and the number only |
| `btn-profile` | `button` (`aria-haspopup="menu"`, `aria-expanded`) | `header` | Opens the profile menu (settings, switch profile); `avatar` and `label` with the name |
| `toolbar` | `div` | `app` | Bar below the header |
| `breadcrumb` | `nav` | `toolbar`, or `header` (after `nav-history`) where the theme sets `--wmp-layout-breadcrumb: header` on the desktop | Location of the current page; there is always exactly one |
| `breadcrumb-list` | `ol` | `breadcrumb` | List of the breadcrumb items |
| `breadcrumb-item` | `li` | `breadcrumb-list` | One location with link and separator |
| `breadcrumb-link` | `a`, or `span` (`aria-current="page"`) for the current page | `breadcrumb-item` | Name of a location; the first one has the icon `breadcrumb-root` |
| `breadcrumb-separator` | `span` | `breadcrumb-item` | Separator icon between two items |
| `view-switch` | `button` (`aria-haspopup="menu"`) | `toolbar` | View options of the list: disabled, unless the theme switches on `--wmp-layout-view-options` and the page shows the songs of the library ([Layout options](#layout-options)); then it opens the view menu (grouped by album or a plain list) |
| `sort` | `button` (`aria-haspopup="menu"`) | `toolbar` | Opens the sort options of the current list (a `context-menu` with `menuitemradio` entries); disabled where the list cannot be sorted, always hidden on mobile |
| `search` | `div` (`role="search"`) | `toolbar` | Search field with `icon`, `input` and `btn-clear` |
| `input` | `input` (`aria-invalid`), or `textarea` with `data-variant="multiline"` | `search`, `field` | Text input; as `textarea` text over several lines (the lyrics of the upload of lyrics), which the base makes as wide as its `field` and at least four field heights high |
| `btn-clear` | `button` | `search` | Clears the search; `hidden` while the field is empty |
| `sidebar` | `aside` | `app` | Navigation tree; a drawer on mobile; on the desktop collapsible to its icons, see [Responsive layout](#responsive-layout) |
| `btn-sidebar-toggle` | `button` (`aria-expanded`, `aria-controls`) | `sidebar` | Collapses the sidebar to its icons (icon `sidebar-collapse`) or expands it again (icon `sidebar-expand`); before the `tree`; desktop only |
| `sidebar-backdrop` | `div` | `app` | Backdrop behind the drawer (mobile) |
| `status-bar-backdrop` | `div` (`aria-hidden`) | `body` (before `app` and `profile-select`) | Fixed, opaque strip of the shell in the color of the status bar (`--wmp-theme-color`, or `--wmp-player-theme-color` above the full-screen player) over the area at the top (`--wmp-safe-area-top`); its properties are locked, a theme cannot style it, see [Responsive layout](#responsive-layout) |
| `status-bar-side` | `div` (`aria-hidden`) | `body` (after `status-bar-backdrop`) | Fixed, opaque strip of the shell in the color of the status bar, like `status-bar-backdrop`, along the right edge, shown only with `data-status-bar-side="right"` on the root element (status bar beside the page); its properties are locked, a theme cannot style it, see [Responsive layout](#responsive-layout) |
| `tree` | `ul` (`role="tree"`) | `sidebar` | Tree view: an `indicator` (a `li` with `role="none"`) and its `tree-node`s; tells the `tree-item` of the current page among the visible items with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `tree-node` | `li` (`role="none"`) | `tree`, `tree-group` | Node with its item and its children |
| `tree-item` | `a` or `span` (`role="treeitem"`) | `tree-node` | Row of a node with `tree-toggle`, `icon` and `label` |
| `tree-toggle` | `span` | `tree-item` | Expand and collapse icon of nodes with children |
| `tree-group` | `ul` (`role="group"`) | `tree-node` | Children of a node |
| `content` | `main` | `app` | Content of the current page |
| `content-title` | `h1` | `content` | Title of the page |
| `view` | `div` | `content` | Page, see `data-view` in [States](#states) |
| `placeholder-notice` | `p` (`role="note"`) | `view` | Notice that the content is a placeholder; currently only shown in the component overview |
| `empty-state` | `div` | `view`, `stage`, `profile-select`, `section`, `queue-pane`, `group-overview` | Message for empty content, or that something could not be loaded |
| `empty-state-title` | `p` | `empty-state` | Title of the message |
| `empty-state-text` | `p` | `empty-state` | Text of the message |
| `link` | `a` | `empty-state`, `view`, `section`, `meta-value`, `artist-credit-license`, `artist-credit-source` | Text link in the content, for example to an album, an artist, a genre or a year |
| `stage` | `div` | `view` | Stage of the Now Playing page: `stage-views`, `visualization-controls` while the visualization is shown, `stage-notice` if the video fails, then `stage-info` (or `empty-state` while nothing plays) and `stage-actions`. The base makes it a size container named `wavemp-stage` (`container: wavemp-stage / inline-size`), so it takes the width of its place and never widens the page; below a width of `32rem` it shows the `segment`s of `stage-actions` with their icons only (the `label`s stay for assistive technology), from a width of `44rem` on it lays out `visualization-controls` in one row |
| `stage-views` | `div` | `stage` | The views of the current song on top of each other in a box of a stable size (16:9): one `stage-view` each for the cover, the video (songs with a video only), the visualization and the lyrics (songs with lyrics only) |
| `stage-view` | `div` (`data-kind`) | `stage-views` | One view of the stage: `cover` (the `cover`), `video` (the `video-stage`), `visualization` (the `visualization`) or `lyrics` (the `lyrics`). Only the shown view is visible (`data-state="active"`); the base fades between them with an opacity transition of `--wmp-stage-transition-duration`. The video view stays in the page while it is not shown, its video waits paused; the lyrics view stays while the song has lyrics and does no work while it is hidden |
| `stage-notice` | `p` (`role="status"`) | `stage` | Hint that the video of the song cannot be played while the song goes on (only while the video view is chosen and the video failed), with `data-kind="cast"` the casting device that plays ("Playing on ..."), or with `data-kind="remote"` the device of the profile that plays while this one is its remote |
| `stage-info` | `div` | `stage` | Title, artist and album of the current song |
| `stage-title` | `p` | `stage-info` | Title of the current song |
| `stage-subtitle` | `p` | `stage-info` | Artists and album of the current song: every artist as an `artist-link`, then the album as text |
| `stage-actions` | `div` | `stage` | Chooses the view of the stage with a `segmented-control` (`data-item="stage-view"`) of the `segment`s `cover`, `video`, `visualization` and `lyrics` (with the icons `view-cover`, `view-video`, `view-visualization` and `view-lyrics`); while a song is current. The choice is kept per profile; switching never interrupts the music. `cover` is checked for songs without a video while the video is chosen and for songs without lyrics while the lyrics are chosen, `video` while the video still loads; `video` is disabled for songs without a video, `lyrics` for songs without lyrics |
| `lyrics` | `div` (`data-words`) | `stage-view`, `queue-pane` | The lyrics of the current song with `lyrics-lines`. Its state tells whether they follow the music (`synchronized`) or not (`static`); `data-words="true"` marks synchronized lyrics with word timestamps. It carries `--wmp-item-count` (the number of lines) and, while synchronized, `--wmp-active-index` (the current line, `-1` before the first). Synchronized lyrics scroll the current line into the middle (smoothly, with `prefers-reduced-motion` at once); static lyrics scroll calmly from the top to the bottom over the song while it plays, not with `prefers-reduced-motion`. After the listener scrolls, the view waits a few seconds before it follows again |
| `lyrics-lines` | `ol` (`aria-label`) | `lyrics` | The scrolling list of the lines, one `lyrics-line` each; the base fades it out at the top and bottom edges |
| `lyrics-line` | `li` (`data-index`, `data-empty`, `aria-current`) | `lyrics-lines` | A line of the lyrics: in synchronized lyrics a `lyrics-line-button`, in static lyrics a `label`. `data-index` is its index, `data-empty="true"` marks a part without singing (no text). In synchronized lyrics the state tells whether it was sung (`past`), is sung (`active`, also `aria-current`) or comes later (`upcoming`); the active line carries `--wmp-line-progress`. The base shows the active line larger and bright, the others dimmed |
| `lyrics-line-button` | `button` | `lyrics-line` | Seeks to the start of the line on click or tap; holds the line as `label`, or one `lyrics-word` per word for lines with word timestamps. An empty line has an `aria-label` |
| `lyrics-word` | `span` | `lyrics-line-button` | A word or syllable of a line with word timestamps, with its spaces. Its state is `past`, `active` or `upcoming`; within lines that are not active it has the state of its line. The active word carries `--wmp-word-progress`, with which the base fills it from the start to the end while it is sung |
| `lyrics-note` | `p` (`data-item`) | `lyrics` | A note before `lyrics-lines` with a `label`: `other-version` for lyrics of another version of the song (another duration), which do not follow it. The base shows it as a small caption above the lines, which keep the rest of the height |
| `visualization` | `div` (`data-module`, `data-quality`, `data-intensity`) | `stage-view` | The visualization of the music, drawn by a module (`data-module`: `milkdrop` with Milkdrop presets, `aforce`, the own visualization A-Force with its modes as presets and color schemes, or `blackcap`, the own visualization BlackCap with its modes as presets and color schemes) in sync with what is heard, at a quality level (`data-quality` while it draws or pauses) and an intensity (`data-intensity`); a flash guard keeps every module below three flashes a second: `visualization-canvas` and `visualization-message` until it draws; nothing lies on the picture, its controls are `visualization-controls` below the `stage-views`. Its state (see [States](#states)) tells whether it loads, waits for the music, draws or pauses; nothing is drawn while the view is hidden, the page is in the background or the stage is out of the viewport. Shown in full screen as a whole, without controls (`fullscreen`; with `btn-fullscreen`, a double click, the key F or the context menu of the stage, only while the visualization view is shown; Escape, a double click or F leave it) |
| `visualization-canvas` | `canvas` (`aria-hidden`) | `visualization` | The drawing of the module; the base lays it over the whole `visualization` and hides it until the module draws. A new canvas element may replace it while the visualization runs |
| `visualization-message` | `p` (`role="status"`) | `visualization` | Hint while the visualization does not draw, with an `icon` (`view-visualization`) and a `label`: while it loads, waits for the music (the player has no output before its first song), cannot be shown by the browser or failed; the state of `visualization` tells which |
| `visualization-controls` | `div` (`role="group"`) | `stage` | Controls of the visualization, a toolbar right below the `stage-views` while the visualization view is shown, so they never cover the picture: `btn-preset-previous`, `btn-preset-picker`, `btn-preset-next`, `btn-auto-change`, `btn-fullscreen`, `btn-color-scheme-picker` (only for modules with color schemes), the `segmented-control` `visualization-module` (the `segment`s `milkdrop`, `aforce` and `blackcap`; the choice is kept per profile and starts the visualization again with the other module); the `context-menu`s of the presets (`data-kind="visualization-presets"`) and of the color schemes (`data-kind="visualization-color-schemes"`) follow it in the `stage`, outside the toolbar, so they inherit nothing from it. States `loading` until the presets of the module are loaded, then `ready`; additionally `has-color-schemes` while the module offers color schemes. The base lays it out as a grid with named areas (`previous`, `picker`, `next`, `auto-change`, `fullscreen`, `scheme`, `module`) as wide as the `stage-views`: on a stage narrower than `44rem` the buttons share the first row (the picker takes the free width) and the module choice is centered in a second row, with `has-color-schemes` `btn-color-scheme-picker` (at most `12rem` wide) centered in a third row; from `44rem` on everything is one row, the picker at most `18rem` wide, then `btn-color-scheme-picker`, the module choice and `btn-auto-change` and `btn-fullscreen`. The buttons keep their places whatever the preset is called. The base pulls it closer to the `stage-views` than the other parts of the `stage` (a negative top margin) |
| `btn-preset-picker` | `button` (`aria-haspopup="menu"`, `aria-expanded`) | `visualization-controls` | Shows the name of the current preset (`label`, cut off with an ellipsis) and the `icon` `dropdown`, and opens the presets of the module as a `context-menu` (`data-kind="visualization-presets"`, one `menuitemradio` `menu-item` per preset, the current one checked and focused): on the desktop always above the button (`data-placement="above"`), on phones as a sheet at the bottom of the screen (`data-placement="sheet"`). If the room above the button is too small, the page first scrolls the button down. States `open` and `closed`; disabled until the presets are loaded |
| `btn-preset-previous` | `button` | `visualization-controls` | Shows the preset before the current one in the list (icon `preset-previous`); disabled until the presets are loaded. A chosen preset is kept per profile |
| `btn-preset-next` | `button` | `visualization-controls` | Shows the preset after the current one in the list (icon `preset-next`); disabled until the presets are loaded |
| `btn-color-scheme-picker` | `button` (`aria-haspopup="menu"`, `aria-expanded`) | `visualization-controls` | Only for modules with color schemes: shows the `icon` `color-scheme`, the name of the current color scheme (`label`, cut off with an ellipsis; on a stage narrower than `44rem` visually hidden, it stays the accessible name) and the `icon` `dropdown`, and opens the color schemes of the module as a `context-menu` (`data-kind="visualization-color-schemes"`, one `menuitemradio` `menu-item` per color scheme, the current one checked and focused), placed like the presets of `btn-preset-picker`. The color scheme is chosen apart from the preset, kept per profile and never changed by the automatic change. States `open` and `closed` |
| `btn-auto-change` | `button` (`aria-pressed`) | `visualization-controls` | Turns the automatic change of the preset on and off (icon `auto-change`, states `on` and `off`); the interval is set on the settings page, both are kept per profile. The automatic change picks a random preset and waits while nothing is drawn |
| `video-stage` | `div` (`data-orientation`) | `stage-view` | The video of the current song with `video-backdrop`, `video`, `video-seek` and `btn-fullscreen`; shown in full screen as a whole, only through `btn-fullscreen` (Escape leaves it). While the video view is shown, a double click or double tap on its left half jumps back and on its right half forward (see `video-seek`); a single click does nothing. When it closes, the song simply goes on. `data-orientation` and `--wmp-video-aspect-ratio` describe the picture of the video, so the theme can design the free areas beside a portrait video or above and below a wide one |
| `video-backdrop` | `span` (`aria-hidden`) | `video-stage` | Decorative layer behind the `video` that fills the whole `video-stage`; it shows in the free areas around the picture. Without a theme rule it is transparent and the background of the stage (`--wmp-stage-view-background`) shows |
| `video-ambient` | `div` (`aria-hidden`); `span` in `player-media` | `video-stage`, `player-media` | The ambient light between `video-backdrop` and `video`: soft light in the colors of the current picture that fills the whole `video-stage` and so shows in the free areas around the picture, also in full screen. In the full-screen player (mobile) it lies between the `cover` and `player-video` and fills the whole `player-media`; the base shows it only while `player-media` has the state `video`. Its state (see [States](#states)) tells whether it is off, waits for a picture, draws, pauses or shows one static color (`--wmp-video-ambient-color`) for `prefers-reduced-motion: reduce`. The profile switches it on and off on the settings page (on by default). The base sets its opacity to `--wmp-video-ambient-intensity` and hides it while it is `off` or `waiting` |
| `video-ambient-canvas` | `canvas` | `video-ambient` | One of two canvases with a tiny picture of the video (at most 32 pixels on the long side, in its aspect ratio), drawn by turns about four times per second while the video plays and is visible; the newest one is `current`, the one before it `previous`. The base stretches both over the `video-ambient`, enlarges them by `--wmp-video-ambient-scale`, blurs them by `--wmp-video-ambient-blur`, saturates them by `--wmp-video-ambient-saturation` and fades the `current` one in above the `previous` one in `--wmp-video-ambient-transition-duration`, so the colors flow smoothly; hidden while the `video-ambient` is `static` |
| `video` | `video` (`aria-label`, `aria-keyshortcuts`, `tabindex`) | `video-stage` | The video element, always muted and without native controls: the sound comes from the player, the video follows its position plus the offset of the song; the transport bar controls both. It takes the focus while the video view is shown; then the arrow keys jump 5 seconds and J and L 10 seconds back or forward, with `video-seek`. The base lays it over the whole `video-stage` with a transparent background and shows the picture whole, undistorted and centered (`object-fit: contain`), also in full screen and for portrait videos |
| `btn-fullscreen` | `button` | `video-stage`, `visualization-controls` | Shows the `video-stage` or the `visualization` in full screen (icon `fullscreen`) or leaves it (icon `exit-fullscreen`); disabled where the browser has no full screen and while its view is not shown. On the iPhone the video element itself goes full screen with the controls of the system; the visualization has no full screen there. In `visualization-controls` it takes the grid area `fullscreen` |
| `video-seek` | `div` (`role="status"`, `data-kind`, `data-count`); `span` (`aria-hidden`) in `player-media` | `video-stage`, `player-media` | The jump of a double click or double tap on the video (and of its keys): an `icon` (`video-seek-backward` or `video-seek-forward`) and a `label` with the seconds of the series, for example `−20 s`. Every further click or tap on the same half right after it adds the seconds of the profile again, and the music jumps once at the end of the series; at the start or the end of the song the series stops growing (state `limit`). It stays in the page and shows while a series runs (state `active`), so a theme can fade it in and out; `data-kind` is the direction (`backward` or `forward`), `data-count` the clicks, taps or keys of the series, and its `icon` is created anew with each of them, so an animation on it starts again. The base lays it over the left half of the video while it goes back and over the right half while it goes forward, with the icon above the label, `--wmp-video-seek-color` on `--wmp-video-seek-background`, fades it with `--wmp-video-seek-duration` and lets the icon pop up; with reduced motion it only fades. Clicks go through it. In the full-screen player (mobile) it lies over the `player-video` while it shows the video; a single tap there opens `player-view-switch` once the time for a second tap has passed |
| `video-diagnostics` | `aside` (`aria-labelledby`, `data-delivery`) | `video-stage` | The diagnostics of the video, only while the developer setting "Show video diagnostics" of the device is on (settings page, `section` `developer`): how the video follows the music, with `diagnostics-title`, `diagnostics-values`, `diagnostics-log` (once something happened) and the `button` `copy-video-diagnostics` (`data-item`), which copies the whole log of the current video as JSON (state `copied` or `failed` afterwards). Its state is `stutter` while the video stutters, otherwise `smooth`; `data-delivery` tells whether the video plays as a file or as HLS. The base lays it over the top left corner of the `video-stage` (over its whole width on phones) with `--wmp-video-diagnostics-background`, `--wmp-video-diagnostics-color` and `--wmp-video-diagnostics-font-size` and marks the state `stutter` with `--wmp-video-diagnostics-alert-color` |
| `diagnostics-title` | `h2` | `video-diagnostics` | Title of the diagnostics |
| `diagnostics-values` | `dl` | `video-diagnostics` | The values of the last check of the video, one `diagnostics-value` each |
| `diagnostics-value` | `div` (`data-field`) | `diagnostics-values` | One value: its name as `label` (`dt`) and the value as `diagnostics-figure` (`dd`): the delivery, the drift of the video against the music in milliseconds, the speed of the video, what the follower does, the seeks, the time a seek takes, the `readyState` of the video, the buffered range, the dropped frames and whether it stutters |
| `diagnostics-figure` | `dd` in `diagnostics-value`, `span` in `diagnostics-event` | `diagnostics-value`, `diagnostics-event` | A value or the details of an entry of the log; the base uses tabular figures |
| `diagnostics-log` | `ol` (`aria-label`) | `video-diagnostics` | The newest entries of the log of the current video, newest first |
| `diagnostics-event` | `li` (`data-kind`) | `diagnostics-log` | An entry of the log: `diagnostics-time`, a `label` with what happened and a `diagnostics-figure` with the drift, the `readyState` and the seconds buffered ahead at that time; `data-kind` tells what happened |
| `diagnostics-time` | `span` | `diagnostics-event` | Seconds since the video was loaded |
| `cover` | `span` | `stage-view`, `list-group-info`, `now-playing-mini`, `queue-item-info`, `queue-pane-header`, `autoplay-item-info`, `tile`, `detail-header`, `review-item`, `picture-candidate`, `online-section` of the `dialog` `artist-picture`, `cover-current`, `cover-own`, `cover-source` | Cover: `cover-image`, or the placeholder icon (`data-state="placeholder"`); on tiles and detail pages of genres and years the `icon` of their kind. The picture of an artist (its one picture, or the `icon` `artist` without one; never covers of its albums) is a `cover` with `data-kind="artist"`, which the base rounds with `--wmp-artist-picture-radius` |
| `cover-image` | `img` (`alt=""`) | `cover` | Picture of the cover, loaded from the server |
| `song-segments` | `div` (`data-state` `loading` or `ready`) | `section` `song-segments` in the metadata editor of a song | Where the song starts and ends in the audio file and the video of a song (admins): a `form-note`, one `song-segment` per file, `alert`s and the `view-actions` with the `button` `analyze-song` |
| `song-segment` | `div` (`role="group"`, `data-kind` `audio` or `video`, `data-state`) | `song-segments` | One file: `song-segment-header`, `song-strip`, `song-strip-legend`, a `field-row` with the `field`s `song-start` and `song-end` (seconds of the file), a `form-note` with the values of the analysis and `view-actions` with the `button`s `preview-song-start`, `preview-song-end` (`aria-pressed` while they play) and `use-analysis` |
| `song-segment-header` | `div` | `song-segment` | `icon` (slot `song-audio` or `song-video`), `song-segment-title` and `song-segment-status` |
| `song-segment-title` | `h4` | `song-segment-header` | Name of the file kind |
| `song-segment-status` | `span` (`data-state` like its `song-segment`) | `song-segment-header` | How the analysis found the song and how sure it is: an `icon` (slot `song-segment-notice`, only while it is unsure, does not match or failed) and a `label` |
| `song-strip` | `div` (`role="img"`, `aria-label`) | `song-segment` | The file as a bar; `previewing` in `data-state` while a preview of this file plays. It uses the variables of `progress` |
| `song-strip-piece` | `span` | `song-strip` | A part of the file that belongs to the song; intro, outro and cut parts stay empty. Its position and length are shares of the file in `--wmp-piece-start` and `--wmp-piece-length` (0 to 1) |
| `song-strip-playhead` | `span` | `song-strip` | Position of a preview as a share of the file in `--wmp-playhead`; only while a preview of this file plays |
| `song-strip-legend` | `p` | `song-segment` | Start, end and length of the file in seconds as text |
| `list` | `div` (`role="grid"`) | `view` | Table of tracks grouped by album |
| `list-header` | `div` (`role="row"`) | `list` | Column headers |
| `list-column` | `span` (`role="columnheader"`) | `list-header` | Column header with `label` |
| `list-group` | `div` (`role="rowgroup"`, `data-kind`, `data-position`) | `list` | Group of rows, for example an album; see `data-kind` and `data-position` in [Other attributes](#other-attributes) |
| `list-group-header` | `div` (`role="row"`) | `list-group` | Heading row of the group; missing in the one group of a plain list (state `ungrouped` of `list`) |
| `list-group-title` | `span` (`role="rowheader"`) | `list-group-header` | Title of the group; in a list with two groups or more the title is a `btn-group-jump` |
| `list-group-info` | `div` (`role="row"`) | `list-group` | Cover and details of the group; only in groups of an album or an artist (and of the songs without album or artist where the list is sorted by them), not in groups of a letter, genre or year |
| `list-group-meta` | `div` (`role="gridcell"`) | `list-group-info` | Details of the group |
| `meta-item` | `span` | `list-group-meta`, `detail-info` | One detail with `label` and `meta-value`, see `data-field` in [States](#states) |
| `meta-value` | `span` | `meta-item` | Value of a detail, often a `link`; the `meta-item`s `artist` and `album-artist` hold one `link` per artist with `artist-separator`s between them |
| `list-group-rows` | `div` (`role="presentation"`) | `list-group` | Rows of the group |
| `list-row` | `div` (`role="row"`, `aria-selected`) | `list-group-rows` | Row of a track |
| `list-cell` | `span` (`role="gridcell"`) | `list-row` | Cell of a row; in the column `title` the video `badge` of a song with a video (first), the title as `label` and `list-subtitle` |
| `list-subtitle` | `span` | `list-cell` with `data-column="title"` | The artists of the song as `label` (an `artist-link` per artist with `artist-separator`s), a second line below the title. The base leaves it out on the desktop, where the column `artist` shows the artist, and shows it on phones, which leave out that column, for the songs with the state `other-artist` |
| `badge` | `span` | `list-cell`, `user-meta`, `scan-status`, `run-item`, `run-meta`, `job-meta`, `file-meta`, `transcode-meta`, `backup-meta`, `trash-meta`, `media-import-meta`, `scrobble-meta`, `theme-meta`, `stat-value`, `btn-review-inbox`, `review-meta`, `review-tags`, `library-issue-meta`, `segment`, `artist-match` | Small hint with `icon` and `label`, for example that a video exists; in `user-meta` the role, in `scan-status`, `run-item`, `run-meta` and `job-meta` a state, in `file-meta` the kind and use of a file, in `transcode-meta` the media of a transcode and its speed (`data-field="speed"`), in `stat-value` the state of the hardware acceleration, in `review-meta` and `review-tags` the review and the missing tags, in `theme-meta` that an uploaded theme is outdated or blocked, in `btn-review-inbox` the number of unreviewed songs, in `library-issue-meta` the kind of a problem of the library check, in a `segment` of `issue-type` the number of its problems, each with a visible `label` |
| `tile-groups` | `div` (`role="group"`, `aria-label`) | `view` | Albums or artists as tiles in groups, in the library sections of albums (sorted by artist: one group per album artist; by title: per initial letter; by year: per year) and artists (sorted by name: per initial letter); other sort orders show a plain `tile-list` |
| `tile-group` | `section` (`aria-labelledby`, `data-kind`, `data-position`) | `tile-groups` | One group: `tile-group-header` and the `tile-list` of its tiles; see `data-kind` and `data-position` in [Other attributes](#other-attributes) |
| `tile-group-header` | `div` | `tile-group` | Heading of the group with `tile-group-title` |
| `tile-group-title` | `h2` | `tile-group-header` | Name of the group: the album artist ("Unknown artist" for albums without one), the letter of the group as the server gives it (the first letter or digit of the name, also of other scripts, for example `A`, `7` or `Ж`; `#` for names without any letter or digit, read out as "Symbols"), or the year ("Unknown year"). The base sets letters larger than the other names |
| `btn-group-jump` | `button` (`aria-haspopup="dialog"`, `aria-expanded`) | `list-group-title`, `tile-group-title` | Only in lists with two groups or more (also while only a part of a long list is loaded): the name of the group as `label` and the `icon` `group-jump`; opens the `group-overview` with this group as the current one. In `list-group-title` it is no tab stop of its own (the rows of the grid are; the arrow down key moves to the first row of the group), in `tile-group-title` it is. The base keeps the look of the heading |
| `tile-list` | `ul` | `view`, `section`, `tile-group` | Albums, artists, genres or years as tiles |
| `tile-item` | `li` | `tile-list` | One tile |
| `tile` | `a` | `tile-item` | Link to the page of the entry with `cover`, `tile-title` and optionally `tile-subtitle`, see `data-kind` in [States](#states) |
| `tile-title` | `span` | `tile` | Name of the entry |
| `tile-subtitle` | `span` | `tile` | Detail of the entry, for example the album artist or the number of songs |
| `tile-badge` | `span` | `tile` (after the cover) | Symbol of the kind of the entry with an `icon`, on tiles of smart playlists the icon `smart-playlist`; the base lays it on the top start corner of the cover (the first child of `tile` and the badge share the first cell of its grid) |
| `detail-header` | `div` | `view` | Head of a detail page (album, artist, genre, year, song, playlist) with a `cover` (or `playlist-cover`) and `detail-info` |
| `detail-info` | `div` | `detail-header` | `detail-title`, the details as `meta-item` and optionally `detail-actions` |
| `detail-title` | `h2` | `detail-info` | Name of the album, artist, genre, year or song |
| `detail-actions` | `div` | `detail-info` | Actions of a detail page as `button`s, for example "Edit metadata" of a song for admins, see `data-item` in [States](#states) |
| `btn-detail-back` | `button` (`data-variant`) | `view` (directly before `detail-header`), `dialog-header` (before `dialog-title`, metadata editor) | Back to the previous page at its position, with the icon `detail-back` and a `label`; on a page that was opened directly it leads to the overview the page belongs to (for example the songs from the page of a song), in the metadata editor it closes the editor. On detail pages a `button` of `data-variant="default"`, in the metadata editor `data-variant="icon"` |
| `load-more` | `button` | `view`, `section` | Loads the next page of a list; also loads by itself when it scrolls into view |
| `load-previous` | `button` | `view` | Only while a long list of songs or tiles is shown from the middle (after a jump to a group): loads the page before the shown part, above the list; also loads by itself when it scrolls into view. The entry at the top of the content area stays in place while the page is inserted |
| `group-overview` | `dialog` (modal, `aria-labelledby`, `aria-busy` while loading) | `view` | Overview of the groups of a list (quick jump): opens with a click or tap on a `btn-group-jump`, with Ctrl+Minus or Escape and by pinching a grouped list on touch screens; `group-overview-header`, optionally `letter-bar`, then `group-grid` (or an `empty-state` if the groups could not be loaded). The base shows it as a sheet over the whole screen on phones, with the letters as a rail at the right edge, and as a pane in the middle of the screen with the letters in a row under the header from the desktop width on |
| `group-overview-header` | `div` | `group-overview` | `group-overview-title` and `btn-close` |
| `group-overview-title` | `h2` | `group-overview-header` | Title of the overview ("Jump to") |
| `letter-bar` | `nav` (`aria-label`) | `group-overview` | Only with 30 groups or more that carry at least two different letters (lists sorted by a text): one `letter` per letter of the groups, in the order of the list; the number of letters varies with the list, and `#` is always last |
| `letter` | `button` (`data-item`) | `letter-bar` | One letter of the groups (`data-item` the letter, digit or `#`, read out as "Symbols") with a `label`; moves the focus and the grid to the first group of the letter without closing the overview |
| `group-grid` | `div` (`role="list"`, `aria-label`) | `group-overview` | The groups in the order of the list: an `indicator` as first child and one `group-item` per group; tells the current group with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group). Scrolls by itself |
| `group-item` | `div` (`role="listitem"`) | `group-grid` | Holds one `group-tile` |
| `group-tile` | `button` (`data-kind`) | `group-item` | One group; choosing it closes the overview and jumps to the group. A `cover` (albums: the album cover; artists: the icon `artist`; songs without album and artist: the placeholder), the name as `label`, optionally `group-tile-detail` and the `group-tile-count`; see `data-kind` in [Other attributes](#other-attributes). One tab stop for all tiles: the arrow keys move by rows and columns, Home, End, Page Up and Page Down further, typing moves to the next group whose name starts with the typed letters |
| `group-tile-detail` | `span` | `group-tile` | The artist of an album |
| `group-tile-count` | `span` | `group-tile` | Number of entries of the group, for example "Songs: 12" |
| `file-list` | `ul` | `section` | Files of a song on its page, for admins; also in the `section`s `all-files` of the page of its files and `files` of the page of a song of the review inbox, where files can be deleted |
| `file-item` | `li` | `file-list` | One file with `file-path`, `file-meta` and, where files can be deleted, `file-actions` |
| `file-path` | `span` | `file-item`, `deletion-file`, `file-selection-info`, `file-choice`, `review-info` | Path of the file relative to the media folder; in `file-selection-info` the folder and base name of the files of the song, in a `file-choice` the path of the file (or of a selected file that is gone) or, for the automatic choice, its name; in `review-info` the folder and base name of the files of the song |
| `file-meta` | `span` | `file-item`, `deletion-file`, `file-selection-info`, `file-choice` | Kind, use and problem of the file as `badge` with a visible `label`, and its technical details (format, bitrate, resolution, size, ...) as `label`s; in `file-selection-info` the categories with a selection as `badge`s and the number of audio files, videos and covers as `label`s (`data-field` `audio`, `video`, `cover`; a song has no choice of covers); in a `file-choice` the kind, the `badge`s `active`, `best`, `lossless` or `missing` and the technical details, for the automatic choice the file it picks as `label` |
| `file-actions` | `span` | `file-item` | The `button` `delete-file`, which asks to delete the file (a `dialog` `delete-track`) |
| `artist-credit` | `p` (`data-provider`) | `detail-info` (artist page, while the online picture is shown), `online-section` `online-picture` and `candidates` of the `dialog` `artist-picture` | Credit of a picture from an online service (`data-provider` `Wikimedia` or `FanartTv`) as one sentence: `artist-credit-author`, `artist-credit-license` and `artist-credit-source`, only those the service names. Texts of the services are always shown as text |
| `artist-credit-author` | `span` | `artist-credit` | Author of the picture |
| `artist-credit-license` | `span` | `artist-credit` | License of the picture, a `link` to its text (new tab) where the service names an https address |
| `artist-credit-source` | `span` | `artist-credit` | Name of the service, a `link` to the page of the picture (new tab) where it has an https address |
| `artist-link` | `a` (`data-role`) | `list-cell` with `data-column="artist"`, `label` of `list-subtitle`, `stage-subtitle`, `queue-pane-subtitle` | One artist of a song or album, a link to the page of the artist; songs and albums with several artists have one per artist, the main artists first (`data-role="main"`), then the featured ones (`featured`), with `artist-separator`s between them. Pages of details use the `link` instead (with the same `data-role`) in the `meta-value`. In the rows of a list it is no tab stop and a click on it does not choose or play the row |
| `artist-name` | `span` (`data-role`, `data-state`) | where `artist-link` is, `artist-split-names` | An artist without a page (no id, or shown without links), or the text for songs without an artist (state `unknown`) |
| `artist-separator` | `span` (`data-kind`) | where `artist-link` is, `artist-split-names` | Between two artists: `data-kind="list"` (", ") or `featuring` (" feat. ", before the first featured artist) |
| `artist-tokens` | `div` (`data-state`) | `field` (`data-field` `artist` and `album-artist` of the metadata editor) | Token input of the artists of a song or the album artists: a box that looks like an input with `artist-token-list`, the `input` (`role="combobox"`, `aria-expanded`, `aria-activedescendant`) and `artist-suggestions`. States `open` (the suggestions show), `empty` (no artist yet) and `busy` (the search runs). The `field` around it (a `div`) has the states `invalid`, `disabled` and `full` (the most artists are reached) |
| `artist-token-list` | `ul` (`aria-labelledby`) | `artist-tokens` | The chosen artists in their order, one `artist-token` each |
| `artist-token` | `li` (`data-role`, `data-state`) | `artist-token-list` | One artist as chip: the `drag-handle` (a `button` here, which also moves the chip with the arrow keys, Home and End; hidden with a single artist), its name as `label` (`data-field="name"`), for songs the toggle `artist-role` and the `button` `remove` (`data-item`, icon `artist-remove`). `data-role` is `main` or `featured`, `data-state` `known` (picked from the library) or `new` (a typed name) |
| `artist-role` | `button` (`aria-pressed`) | `artist-token` | Toggle of a featured artist with the `label` "feat.", pressed for a featured artist; only for the artists of a song |
| `artist-suggestions` | `ul` (`role="listbox"`, `aria-busy`) | `artist-tokens` | Artists of the library that match the typed text, below the box while the input has the focus and there is something to suggest |
| `artist-suggestion` | `li` (`role="option"`, `aria-selected`, `data-state`) | `artist-suggestions` | One suggestion with `icon` and `label`: an artist of the library (`known`, icon `artist-match`) or, last, the typed text as a new artist (`new`, icon `artist-new`); `aria-selected` marks the option Enter takes |
| `artist-tokens-status` | `span` (`role="status"`) | `field` with `artist-tokens` | Announces added, removed and moved artists to screen readers; hidden visually by the base |
| `playlist-cover` | `span` (`aria-hidden`, `data-count`) | `tile`, `detail-header`, `playlist-choice` | Cover of a playlist without a picture of its own: a 2x2 grid of four `playlist-cover-tile`s with the covers of up to twelve of its songs (of different albums); `data-count` and `--wmp-item-count` hold their number. The first four fill the tiles (with fewer, they repeat on the diagonal: AB/BA, AB/CA or all four the same); with more than four the tiles change one at a time (state `rotating`), calmly and never two at once on the page, while the cover is in view. The base lays out the grid with the gap `--wmp-playlist-cover-gap`. A playlist with its own picture shows a `cover` instead, one without any song cover a `cover` with the icon `playlist` |
| `playlist-cover-tile` | `span` (`data-index`) | `playlist-cover` | One tile of the grid with its `playlist-cover-slide`s, in reading order: `data-index` `0` top start, `1` top end, `2` bottom start, `3` bottom end. State `changing` while a new cover enters it. The base clips the tile, so a new cover appears from its edge |
| `playlist-cover-slide` | `span` (`data-from`) | `playlist-cover-tile` | One song cover (a `cover`) of a tile. The shown one is `active`; a new one is added above it in the state `loading` (invisible, while its picture loads), then becomes `entering` and slides in over the shown one from the outer edge of its tile named in `data-from` (`start` or `top` for the top start tile, `end` or `top` for the top end tile, `start` or `bottom` for the bottom start tile, `end` or `bottom` for the bottom end tile, chosen at random; `start` and `end` follow the writing direction). Once it is in place it becomes `active` and the slide below it goes. The base animates `entering` with `translate` (keyframes `wmp-playlist-cover-from-left`, `-right`, `-top` and `-bottom`) in `--wmp-playlist-cover-slide-duration` with `--wmp-playlist-cover-slide-easing`; with `prefers-reduced-motion` it fades in (`wmp-playlist-cover-fade-in`, `--wmp-playlist-cover-fade-duration`). A theme can replace the `animation` of `entering`; the change ends with its `animationend`, without an animation after a few seconds |
| `playlist-choices` | `ul` (`aria-label`) | `dialog-body` | Playlists of the profile in the dialog "Add to playlist". In a `dialog` with `data-scroll="list"` it is the only part that scrolls |
| `playlist-choice` | `button` | `playlist-choices` (in a `li`) | One playlist with its cover, its name as `label` and `playlist-choice-count`; adds the songs at its end |
| `playlist-choice-count` | `span` | `playlist-choice` | Number of songs of the playlist |
| `drag-handle` | `span`, or `button` in `artist-token` | `list-cell` with `data-column="handle"`, `artist-token` | Handle that drags an entry of a playlist to another place (mouse, pen and touch), with `icon` and a `label` for screen readers; the menu of the entry moves it with the keyboard; neither works while the `list` has the state `busy` |
| `wanted-mark` | `span` (`data-state`, `title`) | `list-cell` `title` of a wanted song in the list of a playlist, before the title `label` | Marks a song of the playlist the library has no file of yet (the row has the state `wanted`): an `icon` (slot `wanted-song`; slot `wanted-declined` when an admin marked the song as "will not be added") and a `label` that says so, also as tooltip; `data-state` is `wanted` or `declined` |
| `playlist-import` | `div` (`data-state`, `aria-busy`) | `dialog-body` of the `dialog` `playlist-import` | The import of playlists from a file; `data-state` is the step: `choose`, `reading`, `preview`, `importing` or `done`. Holds `form-note`s, `import-source`, `alert`s, `import-playlist-list` and `import-result-list` depending on the step |
| `import-source` | `div` (`role="group"`, `data-state`, `aria-labelledby`, `aria-busy`) | `playlist-import` | Where the playlist file comes from: a file dropped onto it or the `button` `choose-playlist-file`; with `icon` (slot `import-playlist`), the `label` `drop-hint` and a `progress` while the server reads the file |
| `import-playlist-list` | `ul` (`aria-label`) | `playlist-import` | The playlists of the file, one `import-playlist` each; with several playlists a `field` `import-all` (checkbox) before it |
| `import-playlist` | `li` (`data-state`) | `import-playlist-list` | One playlist of the file: with several playlists the `field` `import-playlist` (checkbox), the `field` `import-playlist-name`, `import-counts`, the `button` `toggle-import-songs` (`aria-expanded`) and, while it is open, `import-song-list` and the `button` `all-import-songs` |
| `import-counts` | `div` | `import-playlist` | How many songs the library has and how many become wanted songs: `badge`s `in-library`, `wanted` and `possible-match` (each with `icon` and `label`) |
| `import-song-list` | `ol` (`aria-label`) | `import-playlist` | The songs of a playlist of the file in their order (the first 50 until `all-import-songs`), one `import-song` each. It does not scroll on its own; the `dialog-body` scrolls |
| `import-song` | `li` (`data-state`) | `import-song-list` | One song of the file: `icon` (slot `review-done` for a song of the library, `wanted-song` for a wanted song) and the `label`s `title`, `artist`, `duration` and `state` (`data-field`) |
| `import-result-list` | `ul` (`aria-label`) | `playlist-import` | The playlists the import created, one `import-result` each |
| `import-result` | `li` | `import-result-list` | One created playlist: a `link` to it and a `label` with the number of songs found in the library and of wanted songs |
| `smart-templates` | `div` | `section` `templates` of the editor of a smart playlist | The built-in templates as `button`s (`data-item` `four-stars-and-more`, `never-played`, `recently-added`, `most-played`, `favorites`); the one applied last has the state `applied`. Only when a smart playlist is created |
| `smart-rules` | `ol` | `section` `rules` of the editor of a smart playlist | The rules as `smart-rule`s; the base makes it a size container (`wavemp-smart-rules`) and puts the values of a rule below field and condition when it is narrower than 36rem |
| `smart-rule` | `li` (`aria-label`, `data-kind`, `data-values`, `data-reference`) | `smart-rules` | One rule: the `field`s `rule-field` and `rule-operator`, `smart-rule-values` and the `button` `remove-rule`; `data-kind` is the kind of the field, `data-values` the values it needs, `data-reference` whether a rule that names an artist, album or genre is linked to it, see [Other attributes](#other-attributes). The `field` `rule-text` of an `unlinked` rule shows a `field-hint` |
| `smart-rule-values` | `div` (`data-values`) | `smart-rule` | The values of a rule as `field`s: `rule-text`, `rule-number` and, for a range, `rule-number-to`; empty for yes/no fields |
| `smart-summary` | `section` (`aria-label`) | `view` (`data-view="smart-playlist"`, after `detail-header`) | The rules of a smart playlist in words, with `smart-summary-intro`, `smart-summary-rules` and `smart-summary-order` |
| `smart-summary-intro` | `p` | `smart-summary` | Whether the songs meet all or any of the rules, or that all songs belong to it without rules |
| `smart-summary-rules` | `ul` | `smart-summary` | The rules as `smart-summary-rule`s |
| `smart-summary-rule` | `li` (`data-reference`) | `smart-summary-rules` | One rule in words as `label`, for example `Genre is "Rock"`; an `unlinked` rule adds a `smart-summary-note` |
| `smart-summary-note` | `span` | `smart-summary-rule` | Note that the artist, album or genre of the rule is not in the library: `icon` (slot `rule-unlinked`) and `label` |
| `smart-summary-order` | `p` | `smart-summary` | Sort order and limit of the songs in words |
| `btn-favorite` | `button` (`aria-pressed`) | `detail-actions`, `list-cell` with `data-column="favorite"`, `now-playing-actions` | Heart that marks a song, album or artist as favorite of the profile, with `icon` and `label`; in lists it is no tab stop (the menu of the song offers the same) |
| `btn-dislike` | `button` (`aria-pressed`) | `detail-actions` of a song (`data-item="dislike"`), `list-cell` with `data-column="favorite"` (after `btn-favorite`), `now-playing-actions` (after `btn-favorite`) | Thumbs down of a song for the profile, with `icon` and `label`: random selections (shuffle all, autoplay) never choose the song. Heart and thumbs down of a song exclude each other, so setting one turns the other `off`. In lists it is no tab stop; the base shows it, like the heart, only on hover, selection and focus while it is `off` where a pointer can hover |
| `rating` | `span` (`role="group"`) | `meta-value` of the `meta-item` `rating`, `list-cell` with `data-column="rating"`, `now-playing-actions` | Rating of a song with five `rating-star`s; `data-value` holds the stars (0 to 5), `--wmp-item-count` the number of stars and `--wmp-active-index` the index of the star of the rating (`-1` without one) |
| `rating-star` | `button` (`aria-pressed` for the star of the rating) | `rating` | One star with `icon` and `label`; a click rates the song with it, a click on the star of the rating removes it; in lists no tab stop |
| `scope-switch` | `div` | `view` (library) | Switch between the whole library and the "my music" of the profile: a `segmented-control` (`data-item="scope"`) with the `segment`s `all-music` and `my-music` |
| `segmented-control` | `div` (`role="radiogroup"`, `aria-label` or `aria-labelledby`) | `scope-switch`, `stage-actions`, `field`, any | Mutually exclusive options as one connected group of buttons: an `indicator` and one `segment` per option. One tab stop; the arrow keys, Home and End check another option. Its `data-item` names the choice (see [Other attributes](#other-attributes)); it carries the runtime variables of an active element (`--wmp-item-count`, `--wmp-active-index`, `--wmp-indicator-x`, `--wmp-indicator-y`, `--wmp-indicator-width` and `--wmp-indicator-height`), so a theme can move the `indicator` to the checked segment with CSS only, for example as a highlight that slides between the segments |
| `segment` | `button` (`role="radio"`, `aria-checked`, `data-variant="default"`) | `segmented-control` | One option with an optional `icon`, its `label` and an optional `badge` after it (for example the number of problems of a filter); `data-item` names the option. The base joins the segments to one bar and gives the checked one the active image of buttons (`--wmp-image-default-button-active`). In a `field` the segments shrink where the options do not fit side by side (for example on a phone) and their `label`s wrap to more lines, so the control never runs out of the field; a theme that lays something over the foot or top of a segment (such as a line on the `indicator`) keeps room for the lines with `padding-block` |
| `radio` | `section` (`aria-labelledby`, `aria-describedby`) | `view` (home) | The radio of the profile, first on the home page and shown by the base: `radio-personal` and, while the profile has radios of genres, moods or artists, `radio-stations`. States as `radio-personal` |
| `radio-personal` | `div` | `radio` | The personal radio: `radio-signal`, `radio-text` and the primary `button` `start-radio` (`stop-radio` while it plays, `aria-pressed`, with the `icon` `radio`), disabled while it starts. States: `idle`, `starting` (its first songs are being chosen, also on a remote while the device that plays chooses them), `playing`, `empty` (the library has no songs for it) and `error` (it could not start). The base draws it as a panel with `--wmp-radio-background`, `--wmp-radio-color` and `--wmp-radio-border-color` that wraps its button below the text where the line is short |
| `radio-signal` | `span` (`aria-hidden`) | `radio-personal` | Decorative signal of the radio: a round badge in the accent color of `--wmp-radio-signal-size` with four `radio-signal-bar`s |
| `radio-signal-bar` | `span` | `radio-signal` | One bar of the signal; while the radio plays, the base lets the bars rise and fall with `--wmp-radio-signal-duration` (not with reduced motion) |
| `radio-text` | `div` | `radio-personal` | `radio-title`, `radio-hint` and `radio-status` |
| `radio-title` | `h2` | `radio-text` | Name of the personal radio |
| `radio-hint` | `p` | `radio-text` | What the personal radio plays, in one sentence |
| `radio-status` | `p` (`role="status"`) | `radio-text` | The state of the personal radio as text: starting, on air, no songs or failed; empty while it is idle (the base then takes its room back) |
| `radio-stations` | `nav` (`aria-label`) | `radio` | The radios of genres, moods and artists the profile listens to most (of its last 2000 plays), then those with the most songs of the library, at most eight of each kind: one `radio-group` per kind that has radios. States `loading`, `ready` and `error` |
| `radio-group` | `section` (`aria-label`, `data-kind`) | `radio-stations` | The radios of one kind, `data-kind` `genre`, `mood` or `artist`: a `radio-group-title` and a `chip-list` whose `chip`s are buttons (`aria-pressed`, states as `radio-personal`) with the `icon` `radio` and the name as `label`; a `chip` starts its radio and stops it while it plays |
| `radio-group-title` | `h3` | `radio-group` | Name of the kind of radios |
| `shelf` | `section` | `view` (home) | One row of the home page with `shelf-header` and a `tile-list` of its first entries |
| `shelf-header` | `div` | `shelf` | `shelf-title` and `shelf-actions` |
| `shelf-title` | `h2` | `shelf-header` | Name of the row |
| `shelf-actions` | `div` | `shelf-header` | Actions of the row (`button` `play`) and a `link` to the whole list |
| `genre-chips` | `nav` (`aria-label`) | `view` (home) | The largest genres of the library (by their number of songs, at most twelve) as a row of chips before the `shelf`s, each a link to the page of its genre. Hidden by the base (`display: none`); a theme shows it with a `display` of its own, and only then the app loads the genres. States: `idle` (not shown yet), `loading`, `ready`, `empty` (the library has no genres) and `error` (the row stays empty). The base lays the `chip-list` out as one row that scrolls sideways, like the tiles of a `shelf` |
| `mood-chips` | `nav` (`aria-label`) | `view` (home) | The largest moods of the library (the mood tag of the songs, by their number of songs, at most twelve) as a second row of chips after `genre-chips`, each a link to the page of its mood. Hidden by the base (`display: none`) like `genre-chips`; a theme shows it with a `display` of its own, and only then the app loads the moods. While the library has no moods (`empty`) or they cannot be loaded (`error`) the row is `hidden`, whatever the theme sets. States as `genre-chips`. Right after a `genre-chips` in the state `ready`, the base moves the row up to the spacing of the chips (`--wmp-space-s`), so both rows form one group. It holds the same `chip-list`, `chip-item` and `chip`; a theme tells the rows apart by their parent, e.g. `[data-part='mood-chips'] [data-part='chip']` |
| `chip-list` | `ul` | `genre-chips`, `mood-chips`, `radio-group` | The chips; only while there are genres, moods or radios |
| `chip-item` | `li` | `chip-list` | One chip |
| `chip` | `a`; `button` in `radio-group` | `chip-item` | Link to the page of a genre or mood with its name as `label`, or in a `radio-group` the button of a radio (see there); on phones as high as a touch target |
| `queue` | `section` (`aria-labelledby`) | `view`, `queue-pane` | Queue on the Now Playing page: a `section-title`, the `button` `clear-queue`, the `queue-list` and, while autoplay goes on after the list, `autoplay`; missing while the queue is empty. On the desktop the base shows it beside the stage and lets it scroll; there it keeps the current entry in view. In the docked `queue-pane` the same, without `autoplay` |
| `queue-list` | `ol` (`start`) | `queue` | Entries of the queue in playing order: the last three played songs, the current one and all that follow; `start` is the position of the first shown entry in the whole queue |
| `queue-item` | `li` (`aria-current`) | `queue-list` | One entry with `queue-item-info`, `queue-item-duration` and `queue-item-actions` |
| `queue-item-info` | `button` | `queue-item` | `cover` of the song, title and artist of the entry; plays it |
| `queue-item-title` | `span` | `queue-item-info` | Title of the song |
| `queue-item-artist` | `span` | `queue-item-info` | Artist of the song |
| `queue-item-duration` | `span` | `queue-item` | Duration of the song |
| `queue-item-actions` | `div` (`role="group"`) | `queue-item` | Icon `button`s `move-up`, `move-down` and `remove` |
| `autoplay` | `section` (`aria-labelledby`, `aria-describedby`, `aria-busy` while songs are chosen, `data-mode`, `data-station`) | `queue` | Autoplay after the `queue-list`: the songs that play when the list has ended. A `section-title` (`h3`), the `button` `turn-off-autoplay` (with the `icon` `autoplay`), `autoplay-hint` and the `autoplay-list`, or `autoplay-status` while it has no songs; only there while autoplay is on for the profile, repeat is off and the queue has songs of a list. While a radio plays, the same section shows its next songs whatever the setting of autoplay (`data-mode="radio"`, `data-station` with the kind of the radio: `personal`, `genre`, `mood`, `artist`, `album` or `track`); its title names the radio and the `button` `stop-radio` (with the `icon` `radio`) takes the place of `turn-off-autoplay`. On a remote, the device that plays chooses the songs of its radio and of its autoplay: while it plays a radio, the section shows its title, `stop-radio`, `autoplay-hint`, then `autoplay-device` naming that device and the `autoplay-list` of the songs that device keeps waiting (state `ready`; choosing a song plays it there, `remove` removes it there), whatever autoplay does there; until that device has published waiting songs, `autoplay-status` names the device instead of `autoplay-device` and the list (state `remote`). Without a radio, a remote shows the section (with `turn-off-autoplay`) while autoplay of that device keeps songs waiting, the same way. Otherwise `data-mode="autoplay"` |
| `autoplay-hint` | `p` | `autoplay` | What autoplay does, in one sentence |
| `autoplay-device` | `p` | `autoplay` | On a remote, between `autoplay-hint` and the `autoplay-list`: the device that plays the radio or autoplay and picks its songs |
| `autoplay-list` | `ol` | `autoplay` | The waiting songs in the order they play |
| `autoplay-item` | `li` | `autoplay-list` | One song with `autoplay-item-info`, `autoplay-item-duration` and `autoplay-item-actions`; it has the context menu of a song |
| `autoplay-item-info` | `button` | `autoplay-item` | `cover` of the song, title and artist; plays the song at once and skips the songs before it |
| `autoplay-item-title` | `span` | `autoplay-item-info` | Title of the song |
| `autoplay-item-artist` | `span` | `autoplay-item-info` | Artist of the song |
| `autoplay-item-duration` | `span` | `autoplay-item` | Duration of the song |
| `autoplay-item-actions` | `div` (`role="group"`) | `autoplay-item` | The icon `button` `remove` and `btn-item-menu` |
| `autoplay-status` | `p` (`role="status"`) | `autoplay` | Instead of the `autoplay-list`: songs are being chosen, or no matching song is left |
| `queue-pane` | `aside` (`aria-label`) | `app` | The docked play queue beside the content, where the theme sets `--wmp-layout-queue-pane: docked` ([Layout options](#layout-options)); desktop only and never on Now Playing. In this order: the `segmented-control` `queue-pane-view` (`segment`s `queue` and `lyrics`, `queue` at first), `queue-pane-header`, then for `queue` the `queue` (an `empty-state` while the queue is empty) and for `lyrics` the `lyrics` of the current song (an `empty-state` for songs without lyrics), and `queue-pane-summary`. The `queue` and the `lyrics` stay in the pane while the other one is chosen, hidden with `hidden`; the lyrics only follow the music while they are shown |
| `queue-pane-header` | `div` | `queue-pane` | The current song: its `cover`, `queue-pane-title` and `queue-pane-subtitle`; while nothing is current (state `empty`) only a `queue-pane-title` saying so |
| `queue-pane-title` | `p` | `queue-pane-header` | Title of the current song |
| `queue-pane-subtitle` | `p` | `queue-pane-header` | Artists of the current song, each an `artist-link` |
| `queue-pane-summary` | `footer` | `queue-pane` | The number of songs in the queue and their total duration as `label`s (`data-field` `count` and `duration`); while the duration of a song is unknown, the duration is the sum of the known ones and says "at least" |
| `transport` | `section` | `app` | Transport bar; mini player and full-screen player on mobile |
| `artwork-backdrop` | `span` (`aria-hidden`) | `transport`, `view` (`now-playing`) | A copy of the cover of the current song for themes that lay it blurred behind the player: in `transport` (also the full-screen player on phones) and as the first child of the Now Playing page, only while a song is current; a `cover-image` while the song has a cover, empty otherwise (no placeholder). Hidden by the base (`display: none`); shown, the base lays it behind the other content over the whole of its positioned ancestor (`position: absolute`, `inset: 0`, `z-index: -1`): the `transport`, and on the Now Playing page the `view` or the `content`, whichever the theme positions; the theme gives that element a stacking context, for example `position: relative` and `isolation: isolate` and lets the `cover-image` cover it (`object-fit: cover`). The picture is small (192 pixels) and only loaded once the backdrop is shown, so blur it, for example with `filter: blur(48px) saturate(1.4)` on the `cover-image` and a `scale` that keeps the blurred edges outside |
| `seek` | `div` | `transport` | Progress bar with a `slider` |
| `swipe-grip` | `span` (`aria-hidden`) | `transport` | Grip at the top of the full-screen player (mobile) that shows it can be swiped down; the base hides it elsewhere and draws it as a short rounded bar in `currentColor` |
| `now-playing-mini` | `button` | `transport` | Cover and title of the current track; opens Now Playing (desktop) or the full-screen player (mobile); in the full-screen player it opens and closes `player-view-switch` (`aria-expanded`, `aria-controls`) |
| `player-media` | `span` | `now-playing-mini` | The `cover` of the current track and, in the full-screen player, the chosen view above it: `player-video` or `player-visualization`. On the bar the base gives it `display: contents`, so the `cover` stays a child of the layout of `now-playing-mini`; in the full-screen player (mobile) it takes the room the other rows leave as a size container, the `cover` is the largest square that fits there and the visualization lies on it in the same square. The video does not keep to the square: `video-ambient` and `player-video` fill the whole `player-media`, as wide as the player, and the `cover` fades out under them while the video is shown |
| `player-video` | `video` (muted, `aria-hidden`) | `player-media` | The music video of the current song in the full-screen player, following the music, while the profile chose the video view, the song has one and no casting device plays; the video moves here from the stage of Now Playing while the full-screen player is open. The base keeps it invisible until it is ready (state `video` of `player-media`), lays it over the whole `player-media`, shows its picture whole, undistorted and centered (`object-fit: contain`) with a transparent background and fades it in with `--wmp-stage-transition-duration`. A picture with another aspect ratio than the area leaves room above and below (or beside) it: the `video-ambient` fills it, and with the ambient light switched off the background of the player shows there |
| `player-visualization` | `span` (`aria-hidden`, `data-module`, `data-intensity`) | `player-media` | The visualization of the profile (same module, preset, color scheme, quality and intensity as on Now Playing) as a picture only, with a `visualization-canvas`; in the full-screen player while the profile chose the visualization and no casting device plays. Its states are those of `visualization`; meanwhile the `visualization` of the stage of Now Playing below the player does not draw |
| `player-view-switch` | `div` (`hidden` while closed) | `transport` | The view switch of the full-screen player (mobile): a `segmented-control` (`data-item="player-view"`) with the `segment`s `cover`, `video` and `visualization` (icons `view-cover`, `view-video` and `view-visualization`), the same choice as `stage-actions` of Now Playing. Tapping `now-playing-mini` opens and closes it; the base fades it in. `video` is disabled for songs without a video, `visualization` while casting; `cover` is checked while the lyrics are chosen |
| `now-playing-meta` | `span` | `now-playing-mini` | Title and artist |
| `now-playing-title` | `span` | `now-playing-meta` | Title of the current track, in a `marquee` |
| `now-playing-artist` | `span` | `now-playing-meta` | Artist of the current track, in a `marquee` |
| `marquee` | `span` | `now-playing-title`, `now-playing-artist`, `compact-player-title`, `compact-player-artist` | The text of its place, which never overflows it. A text too long for its place rests cut off for 3 seconds with its end fading out (`--wmp-marquee-fade-size`), scrolls slowly (30 pixels per second) by `--wmp-marquee-distance` in `--wmp-marquee-duration`, rests 2 seconds at its end with its start fading out and starts again from the beginning with a short fade; with `prefers-reduced-motion` it does not move and ends with an ellipsis. The phases are its states; the base moves it with `translate` |
| `cast-status` | `span` | `now-playing-meta` | The casting device that plays ("Playing on ..."), or the one that connects; only while casting |
| `remote-status` | `span` | `now-playing-meta` | The device of the profile that plays while this one is its remote ("Playing on ..."); only then |
| `streaming-source` | `span`, `p` (`data-source` in the transport bar) | `now-playing-meta` of the `transport` of a streaming service, `streaming-now` | Where the music plays: the streaming service and, if known, the device of the account ("Plays at Spotify on Kitchen") |
| `devices` | `div` | `mode-switch` | The devices of the profile: `btn-devices` and the `device-picker` it opens; after `cast`. On mobile in the full-screen player |
| `btn-devices` | `button` (`aria-haspopup="dialog"`, `aria-expanded`, `aria-controls`) | `devices` | Opens and closes `device-picker`, with the `icon` `devices`; its `label` is "Devices", or "Playing on ..." while another device plays |
| `device-picker` | `div` (`role="dialog"`, `popover`, `data-placement`) | `devices` | The devices of the profile in the top layer: `device-picker-title`, `device-list`, an `alert` while a command of this device was not accepted, the `device-hint`s and `remote-control-toggle`. Above `btn-devices` with the end edges aligned and at most as tall as the room above it (`data-placement="above"`), or below it when it does not fit above and the room below is larger, for example in a theme with the player at the top (`data-placement="below"`) (runtime variables `--wmp-menu-x`, `--wmp-menu-y` and `--wmp-menu-max-height`, width `--wmp-device-picker-width`), on phones a sheet along the bottom edge (`data-placement="sheet"`, at most `--wmp-sheet-max-height`). Light dismiss and Escape close it |
| `device-picker-title` | `h2` | `device-picker` | "Play on", the name of `device-picker` and `device-list` |
| `device-list` | `div` (`role="radiogroup"`) | `device-picker` | The open devices of the profile and this device, in the order of the server, with an `indicator` as first child (see [Active element of a group](#active-element-of-a-group)). Choosing a device hands playback over to it; the arrow keys only move the focus, Enter, Space or a click choose |
| `device-item` | `button` (`role="radio"`, `aria-checked`, `aria-disabled`) | `device-list` | One device: an `icon` of its kind (`device-desktop`, `device-phone`, `device-tablet`, `device-tv`, `device-watch` or `device-other`), its name as `label` and `device-meta`. Checked is the device that plays; devices that do not allow remote control carry `aria-disabled="true"` (greyed out, still focusable) |
| `device-meta` | `span` | `device-item`, `known-device-info` | What the device does: "Playing", "Paused", "This device", "Remote control off", "Ready to play" or "Not open"; on the settings page "Open now", "This device, open now" or when it was last active |
| `remote-control-toggle` | `button` (`role="switch"`, `aria-checked`, `aria-describedby`) | `device-picker` | "Allow remote control" of this device for the running page (never stored, off after a reload): the `icon` `remote-control`, `label` and `switch-track`. Turning it on also unlocks the audio of the browser, so other devices can start playback here |
| `switch-track` | `span` (`aria-hidden`) | `remote-control-toggle` | Track of the switch with its `switch-thumb`; the base moves the thumb to the end and fills the track with `--wmp-color-success` while the switch is on (`aria-checked="true"` of its parent) |
| `switch-thumb` | `span` | `switch-track` | Thumb of the switch |
| `device-hint` | `p` (`data-kind`) | `device-picker` | A hint in the picker: `remote-control` (what the switch allows, its description), `apple` (only on iPhone and iPad: keep WaveMP in the foreground), `offline` (no connection to the server) or `replaced` (another tab of this browser shows the devices) |
| `now-playing-actions` | `div` (`role="group"`) | `transport` | `btn-favorite`, `btn-dislike` and `rating` of the current song; empty (state `empty`) while nothing plays; on mobile only in the full-screen player. |
| `transport-message` | `p` (`role="status"`) | `transport` | Notice of the player, for example that a song was skipped; empty while there is none. The base shows it above the transport bar, outside the grid |
| `resume-notice` | `div` (`role="status"`) | `transport` | "Continue listening from" a device: the player took over the saved state of another device of the profile and waits paused at its position. An `icon` (`resume-device`), a `label` with the name of the device in `resume-device`, the `button`s `btn-resume` and `btn-dismiss-resume`; only there until it is dismissed, the player plays or another song becomes current. The base shows it above the transport bar, outside the grid, on mobile across the width above the mini player and not in the full-screen player; while it shows, `resume-notice-space` makes room for it at the end of `content` |
| `resume-device` | `span` | `label` of `resume-notice` | Name of the other device, for example "Firefox · Windows" |
| `btn-resume` | `button` (`data-variant="primary"`) | `resume-notice` | Plays the state that was taken over from the saved position, with the `icon` `play` |
| `btn-dismiss-resume` | `button` (`data-variant="icon"`) | `resume-notice` | Hides `resume-notice`, with the `icon` `close` |
| `resume-notice-space` | `div` (`aria-hidden="true"`) | `content` | Room at the end of the content while `resume-notice` shows, as high as the notice reaches above the top edge of `transport` (`--wmp-resume-notice-space`), so the last rows of the page can be scrolled clear of the notice. Always the last child of `content`; the base shows it on all screens, on mobile fixed. A desktop layout that does not show the notice over the end of the content can hide it |
| `transport-time` | `span` (`aria-hidden="true"`) | `transport` | Elapsed time and length of the current song as text, for a display in the transport bar (the `seek` slider tells them to assistive technology). Hidden by the base and on mobile; a theme shows it with `display` |
| `time-elapsed` | `span` | `transport-time`, `compact-player-time` | Elapsed time, for example `1:23` |
| `time-duration` | `span` | `transport-time`, `compact-player-time` | Length of the song, for example `3:45` |
| `transport-controls` | `div` (`role="group"`) | `transport` | Playback controls |
| `btn-shuffle` | `button` (`aria-pressed`) | `transport-controls` | Shuffle |
| `btn-repeat` | `button` (`aria-pressed`) | `transport-controls` | Repeat off, all or one |
| `btn-crossfade` | `button` (`aria-pressed`) | `transport-controls` | Turns the crossfade of the profile on and off (the length stays as set on the settings page); pressed while it is on; disabled while casting. Between `btn-repeat` and `btn-stop`; on mobile in the full-screen player |
| `btn-autoplay` | `button` (`aria-pressed`) | `transport-controls` | Turns autoplay of the profile on and off: similar songs play when the list has ended and repeat is off; pressed while it is on. Between `btn-crossfade` and `btn-stop`; on mobile in the full-screen player |
| `btn-stop` | `button` | `transport-controls` | Stop |
| `btn-prev` | `button` | `transport-controls`, `compact-player-controls` | Previous track |
| `btn-play` | `button` | `transport-controls`, `compact-player-controls` | Play and pause |
| `btn-next` | `button` | `transport-controls`, `compact-player-controls` | Next track |
| `btn-mute` | `button` (`aria-pressed`) | `transport-controls`, `compact-player-volume` | Mute |
| `volume` | `div` | `transport-controls`, `compact-player-volume` | Volume with a `slider` |
| `mode-switch` | `div` (`role="group"`) | `transport` | Buttons for player modes, the equalizer, the sleep timer and casting |
| `btn-compact` | `button` (`aria-pressed`) | `mode-switch` | Opens the mini player (`compact-player`) and closes it again; pressed while it is open. Hidden on mobile |
| `btn-equalizer` | `button` | `mode-switch` | Opens the equalizer (`data-view="equalizer"`); disabled while casting and while another device of the profile plays |
| `sleep-timer` | `div` | `mode-switch` | Sleep timer: `btn-sleep-timer`, `sleep-timer-remaining` and its menu (`context-menu`) |
| `btn-sleep-timer` | `button` (`aria-pressed`, `aria-haspopup="menu"`, `aria-expanded`) | `sleep-timer` | Opens the menu of the sleep timer; pressed while a timer runs; disabled while another device of the profile plays and no timer runs here |
| `sleep-timer-remaining` | `span` (`aria-hidden`) | `sleep-timer` | Remaining time of a timer with a duration, or the end the timer waits for; only while a timer runs |
| `cast` | `div` | `mode-switch` | Casting to Chromecast or AirPlay: `btn-cast` and, without HTTPS, `cast-hint`; missing in browsers that cannot cast (e.g. Firefox) |
| `btn-cast` | `button` | `cast` | Opens the device selection of the browser or the operating system, which also ends casting. Without HTTPS (Chromecast) it carries `aria-disabled="true"`, `aria-expanded` and `aria-describedby` and shows or hides `cast-hint` instead |
| `cast-hint` | `p` (`role="note"`) | `cast` | Why Chromecast is unavailable (it needs HTTPS); only without HTTPS. The base shows it above the button while it is open |
| `btn-collapse` | `button` | `transport` | Closes the full-screen player (mobile) |
| `btn-own-music` | `button` | `mode-switch` of the `transport` of a streaming service | "Back to my music": the transport bar shows the own player again; the service keeps playing or paused as it is (icon slot `own-music`) |
| `compact-player` | `section` (`aria-label`) | `body` of the floating window, or beside `app` | The mini player (compact mode), which controls the running playback; the music always plays in the window of the app. Where the browser has the Document Picture-in-Picture API (Chrome, Edge), it fills a floating window that stays above the other windows (`data-kind="window"`); this window gets the styles of the app and the attributes of the root element (theme, variant, language, cover color), so all rules of the theme apply there, and it is a viewport of its own. Other browsers show it in the window of the app (`data-kind="inline"`) while `app` is `hidden`; Escape and `btn-compact-close` return to the app. The base makes it a size container (`wavemp-compact-player`) with the colors `--wmp-compact-player-color` and `--wmp-compact-player-background`; it fills the floating window, and in the window of the app it is a card of `--wmp-compact-player-width` by `--wmp-compact-player-height` in the middle of the screen |
| `compact-player-panel` | `div` | `compact-player` | Grid of the mini player with the areas `media`, `info`, `seek`, `time`, `controls`, `volume`, `menu` (the `btn-item-menu` of the current song) and `close`; the base puts `media` above the other areas and, in a container wider than 1.25 times its height or lower than `16rem`, beside them (at most 40 % of the width). Below a height of `12rem` the base hides `compact-player-time` and the `volume` slider |
| `compact-player-media` | `div` | `compact-player-panel` | The `cover` of the current song and, while the mini player shows its video, `compact-player-video` above it. The base makes it a size container; the `cover` takes its shorter side |
| `compact-player-video` | `video` (muted) | `compact-player-media` | The music video of the current song, following the music, while the song has one, the profile chose the video view of Now Playing and no casting device plays; the video moves here from the stage of Now Playing while the mini player is open. The base keeps it invisible until it is ready (state `video` of `compact-player-media`), with the background `--wmp-stage-view-background` |
| `compact-player-info` | `div` | `compact-player-panel` | `compact-player-title` and `compact-player-artist` |
| `compact-player-title` | `span` | `compact-player-info` | Title of the current song, or that nothing plays, in a `marquee` |
| `compact-player-artist` | `span` | `compact-player-info` | Artist of the current song, in a `marquee`; empty while nothing plays |
| `compact-player-seek` | `div` | `compact-player-panel` | Progress bar with a `slider` |
| `compact-player-time` | `span` (`aria-hidden="true"`) | `compact-player-panel` | `time-elapsed` and `time-duration` below the progress bar |
| `compact-player-controls` | `div` (`role="group"`) | `compact-player-panel` | `btn-prev`, `btn-play` and `btn-next`, the same parts as in `transport-controls`: rules of the theme for these parts without `transport` in the selector apply here as well |
| `compact-player-volume` | `div` (`role="group"`) | `compact-player-panel` | `btn-mute` and `volume` |
| `btn-compact-close` | `button` | `compact-player-panel` | Closes the mini player and returns to the app (icon slot `expand-player`) |
| `equalizer` | `section` | `view` | The equalizer of the profile: `equalizer-controls`, an `alert` if the browser cannot apply it, and `equalizer-bands` |
| `equalizer-controls` | `div` (`role="group"`) | `equalizer` | `button` `power` (`aria-pressed`), the `field` `equalizer-preset` with a `select`, `button` `reset` |
| `equalizer-bands` | `div` (`role="group"`) | `equalizer` | The preamp, `equalizer-scale` and one `equalizer-band` per frequency, side by side; the mobile base scrolls them horizontally |
| `equalizer-band` | `div` | `equalizer-bands` | One band (`data-kind`): `equalizer-value`, a vertical `slider` and a `label` with the frequency or "Preamp" |
| `equalizer-value` | `span` (`aria-hidden`) | `equalizer-band` | Gain of the band in dB |
| `equalizer-scale` | `div` (`aria-hidden`) | `equalizer-bands` | Three `label`s with the highest gain, 0 dB and the lowest gain, from top to bottom |
| `bottom-nav` | `nav` | `app` | Main navigation at the bottom (mobile): an `indicator` and one `bottom-nav-item` per entry; tells the active entry with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `bottom-nav-item` | `a` (`aria-current`) | `bottom-nav` | Entry with `icon` and `label`; the mobile base lays out every entry the same way: the `icon` above the `label`, both centered and at the same height in all entries, the `label` in at most two centered lines. An entry whose label takes two lines makes all entries (and the `indicator` of the current one) taller instead of pushing its icon up. The top padding centers an entry with one line in `--wmp-bottom-nav-height`; the padding (by default `--wmp-space-s` on every side) keeps a highlight drawn inside the entry clear of icon and label. A shortened label (Now Playing shows "Playing") carries the full one as `title` and `aria-label` of the entry |
| `profile-select` | `main` | `body` (without `app`) | Profile selection, shown before a profile is selected; with `logo`, title, `profile-list` (or `pin-entry` while the PIN of a profile is entered) and, on the first start, a hint; its background is `--wmp-profile-select-background`, in the installed app below a fade from the color of the status bar (see [Status bar and header](#status-bar-and-header)) |
| `profile-select-title` | `h1` | `profile-select` | Title of the profile selection |
| `profile-select-hint` | `p` (`role="note"`) | `profile-select` | Hint on the first start, when only the built-in admin profile exists |
| `profile-list` | `ul` | `profile-select` | Profiles to select |
| `profile-item` | `li` | `profile-list` | One profile |
| `profile-tile` | `button` | `profile-item` | Selects the profile; `avatar` and `label` (name) |
| `avatar` | `span` (`aria-hidden`) | `profile-tile`, any | The picture of the profile (`avatar-image`), or its initials (`avatar-initials`) on the color of the profile (`--wmp-profile-color`) while it has no picture, while the picture loads and if it cannot be loaded |
| `avatar-initials` | `span` | `avatar` | Initials of the profile |
| `avatar-image` | `img` (`alt=""`) | `avatar` | Square picture of the profile (uploaded or built-in), loaded in the size the avatar is shown in; the base lets it cover the avatar |
| `profile-lock` | `span` (`role="img"`, `aria-label`) | `profile-tile` | Lock symbol of a profile with a PIN, with `icon` (slot `profile-lock`) |
| `pin-entry` | `form` (`aria-labelledby`) | `profile-select` | PIN entry for a profile with a PIN, shown instead of `profile-list`: `avatar`, `pin-entry-title`, an `alert` after a wrong PIN or during a lockout, `pin-pad` and `pin-entry-actions` |
| `pin-entry-title` | `h2` | `pin-entry` | Asks for the PIN of the profile |
| `pin-entry-actions` | `div` | `pin-entry` | The `button` `back` to the profiles |
| `pin-pad` | `div` | `pin-entry` | Digit pad: `pin-field`, `pin-dots` and `pin-keys`; digits typed on a keyboard also count |
| `pin-field` | `input` (`type="password"`, `inputmode="none"`) | `pin-pad` | The entered PIN; takes the focus and the keys of a keyboard. The base hides it visually and shows `pin-dots` instead |
| `pin-dots` | `span` (`aria-hidden`, `data-count`) | `pin-pad` | One `pin-dot` per entered digit |
| `pin-dot` | `span` | `pin-dots` | One entered digit |
| `pin-keys` | `div` (`role="group"`) | `pin-pad` | The twelve `pin-key`s in the order of a phone keypad: `1` to `9`, `delete`, `0`, `submit` |
| `pin-key` | `button` (`data-key`) | `pin-keys` | One key with a `label` (the digit, or a visually hidden text for `delete` and `submit`); `delete` and `submit` also carry an `icon` (slots `pin-delete` and `pin-submit`). `submit` is the submit button of `pin-entry` and disabled until 4 digits are entered, `delete` while nothing is entered |
| `profile-summary` | `div` | `view` | The current profile on the settings page: `avatar` and `label` with the name |
| `theme-picker` | `div` (`role="radiogroup"`, `aria-labelledby`) | `field` (`data-field="theme"`) | The themes on the settings page as tiles with a preview: an `indicator` and one `theme-option` per theme. One tab stop; the arrow keys, Home and End choose another theme, which shows at once. It carries the runtime variables of an active element |
| `theme-option` | `button` (`role="radio"`, `aria-checked`) | `theme-picker` | One theme: `theme-preview`, `label` (the name of the theme) and `theme-variants`; `data-item` is the id of the theme, `data-variants` its variants |
| `theme-preview` | `span` | `theme-option`, `theme-item` | Frame of the preview picture; `data-kind` is the variant it shows (the one the profile would see) |
| `theme-preview-image` | `img` (`alt=""`) | `theme-preview` | Preview picture: `/themes/<id>/preview-<variant>.webp` for shipped themes, the preview of the manifest for uploaded themes; missing while the picture cannot be loaded |
| `theme-variants` | `span` | `theme-option`, `theme-meta` | The variants of the theme as text, for example "Light and dark" |
| `avatar-editor` | `div` (`data-state`) | `dialog-body` of the `dialog` `avatar` | Changes the picture of a profile: the current `avatar`, a `segmented-control` `avatar-mode` (`segment`s `preset` and `upload`), an `alert` on errors, then `avatar-presets`, or `avatar-crop` (or a `form-note`) and an `image-source` with the `button` `choose-file` |
| `avatar-presets` | `div` (`role="radiogroup"`, `aria-label`) | `avatar-editor` | Choice of a built-in picture: an `indicator` and one `avatar-preset` per picture; tells the chosen picture with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `avatar-preset` | `button` (`role="radio"`, `aria-checked`, `data-item`) | `avatar-presets` | One built-in picture (`data-item` is its id, for example `bubble`) with `avatar-preset-image` and a visually hidden `label` |
| `avatar-preset-image` | `img` (`alt=""`) | `avatar-preset` | The built-in picture; missing while it loads |
| `avatar-crop` | `div` (`data-state`) | `avatar-editor`, `online-section` `upload` and `crop` of the `dialog` `artist-picture` | Cropping of an own picture before the upload: `avatar-crop-frame`, a `form-note`, `avatar-crop-preview` and the `field` `zoom` with a `slider`. Carries `--wmp-crop-scale`, `--wmp-crop-x` and `--wmp-crop-y` |
| `avatar-crop-frame` | `div` (`role="group"`, `tabindex`) | `avatar-crop` | Square frame with the visible part of the picture; dragging it or the arrow keys move the picture |
| `avatar-crop-image` | `img` (`alt=""`) | `avatar-crop-frame`, `avatar-crop-preview` | The chosen picture, placed behind the frame with the runtime variables of `avatar-crop` |
| `avatar-crop-preview` | `div` (`role="img"`, `aria-label`) | `avatar-crop` | Small preview of the square that is uploaded |
| `view-actions` | `div` | `view` | Actions of a page, for example "Add profile" |
| `user-list` | `ul` | `view` | Profiles on the admin page |
| `user-item` | `li` | `user-list` | One profile with `avatar`, `user-info` and `user-actions` |
| `user-info` | `div` | `user-item` | Name and details of the profile |
| `user-name` | `span` | `user-info` | Name of the profile |
| `user-meta` | `span` | `user-info` | Role and built-in state as `badge` with a visible `label`, and the creation date as `label` |
| `user-actions` | `div` | `user-item` | Buttons to edit and delete the profile (`data-item` `edit`, `avatar`, `reset-pin` and `delete`) |
| `source-list` | `ul` | `section` | Media folders of the library on the library page of the administration |
| `source-item` | `li` | `source-list` | One media folder with `source-info` and `source-actions` |
| `source-info` | `div` | `source-item` | Name, path and details of the media folder |
| `source-name` | `span` | `source-info` | Name of the media folder |
| `source-path` | `span` | `source-info` | Path of the folder in the container |
| `source-meta` | `span` | `source-info` | State badges with a visible `label` (`active` or `inactive`, `unavailable`, `watched`, `media-path`) and the number of songs and files as `label` |
| `source-actions` | `div` | `source-item` | Buttons to switch the media folder on or off (`data-item="toggle"`, a `button` with a visible `label`), to edit it (`edit`) and to remove it (`delete`) |
| `library-actions` | `div` (`aria-busy` while songs are drawn) | `view` (library, section `songs`) | Actions of a section of the library after `scope-switch` and `source-filter`: the `button` `shuffle-all` (`data-item`, icon slot `shuffle-play`), which plays songs drawn at random for the profile, and an `alert` when no song could be drawn. Not shown while the songs are searched |
| `source-filter` | `div` | `view` (library) | Filter of the songs, recently added songs, albums and artists by media folder, after `scope-switch`; a `field` with a `select` of all media folders. Only shown while the library has more than one media folder |
| `admin-nav` | `nav` | `view` | Navigation between the pages of the administration (library, files, review, wanted songs, jobs, cache, transcoding, backups, themes, profiles; the page of the files of a song belongs to files): an `indicator` and one `admin-nav-item` per page; tells the current page with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `admin-nav-item` | `a` (`aria-current`) | `admin-nav` | Page of the administration with `icon` and `label` |
| `section` | `section` (`aria-labelledby`) | `view` | Part of a page with a `section-title` |
| `section-title` | `h2`; `h3` in `autoplay` | `section`, `queue`, `autoplay` | Title of the section, of the queue or of autoplay |
| `scan-status` | `div` | `section` | State of the library scan: `badge` with a visible `label`, while running the phase as `label`, a `progress` and its value as `label`, and the button that starts a scan |
| `progress` | `div` (`role="progressbar"`) | `scan-status`, any | Progress bar; the share done is `--wmp-progress-value` |
| `progress-track` | `div` | `progress` | Background of the bar |
| `progress-fill` | `div` | `progress-track` | Done part of the bar |
| `stat-list` | `dl` | `section`, `backup-status`, `trash-status`, `import-folder-status`, `library-check-status` | Statistics of a scan, the areas of the cache, the state of the backups, the versions on the settings page or what Subsonic apps need to sign in |
| `stat-item` | `div` | `stat-list` | One statistic: `label` (`dt`) and `stat-value` |
| `stat-value` | `dd` | `stat-item` | Number of the statistic, or the version on the settings page |
| `run-list` | `ul` | `section` | Earlier runs, for example the history of scans |
| `run-item` | `li` | `run-list` | One run with a status `badge` with a visible `label`, its time as `label` and `run-meta` |
| `run-meta` | `span`, or `div` above the statistics | `run-item`, `section` | Details of a run as `label`s: trigger, duration, changes, error; above the statistics also the status `badge` |
| `issue-list` | `ul` | `disclosure` | Files with problems |
| `issue-item` | `li` | `issue-list` | One file with `issue-path` and the problem as `label`; for a media folder the scan skipped `issue-source` without `issue-path` |
| `issue-path` | `span` | `issue-item` | Path of the file relative to its media folder |
| `issue-source` | `span` | `issue-item` | Name of the media folder, before `issue-path`: for a skipped media folder, and for every entry while the problems lie in several media folders |
| `disclosure` | `details` | `section`, any | Content that opens on demand |
| `disclosure-summary` | `summary` | `disclosure` | Always visible line of a `disclosure` with `label` and optionally `field-hint` |
| `job-list` | `ul` | `view` | Background jobs |
| `job-item` | `li` | `job-list` | One job with `job-info` and `job-actions` |
| `job-info` | `div` | `job-item` | Name, details and the error of the last run as `label` |
| `job-name` | `span` | `job-info` | Name of the job |
| `job-meta` | `span` | `job-info` | Status `badge` of the last run with a visible `label`, and last run, next run and schedule as `label`s |
| `job-actions` | `div` | `job-item` | Button that runs the job now; for the job `song-analysis` also the `button` `renew` (`data-item`), which analyzes all songs again |
| `cache-usage` | `div` | `section` | Used space of the cache: a `meter`, the used space and the limit as `label`, a `stat-list` with the areas and the number of files, a hint as `label` and the button that clears the cache |
| `lyrics-lookups` | `div` (`data-state`, `aria-busy`) | `section` `lyrics-lookups` | Stored results of the online lyrics lookup that found no lyrics, on the library page of the administration: while loading a `label`, then a `stat-list` (the `stat-item`s `not-found`, `instrumental` and `wait`, the wait before such songs are looked up again), a `form-note`, an `alert` after forgetting and `view-actions` with the `button` `forget-lyrics-lookups`. State `loading`, `has-results` or `empty` (nothing to forget, the button is disabled) |
| `transcoding-status` | `div` | `section` | Status of the transcoding: an `alert` while nothing can be transcoded, a `stat-list` (the `stat-item` `hardware` with a `badge` of the state of the hardware acceleration, then `ffmpeg`, `cache`, `running-jobs`, `encoder` and, if known, `device`), why the hardware is not used and a hint, each as `label` |
| `transcode-list` | `ul` (`aria-label`) | `section` | Running transcodes; an `empty-state` instead while none runs |
| `transcode-item` | `li` | `transcode-list` | One running transcode with `transcode-info` and `transcode-actions` |
| `transcode-info` | `div` | `transcode-item` | `transcode-title`, `transcode-meta` and a `progress` of its parts |
| `transcode-title` | `span` | `transcode-info` | Title and artist of the song |
| `transcode-meta` | `span` | `transcode-info` | A `badge` of the media (audio or video), the encoder and the parts done as `label`s, a `badge` of the speed (`data-field="speed"`, for example "2.4× real time", once the first part is done) and the start time as `label` |
| `transcode-actions` | `div` | `transcode-item` | Button `cancel` that stops the transcode |
| `meter` | `div` (`role="meter"`) | `cache-usage`, any | Level within a range, for example the used space of the cache; the share is `--wmp-meter-value`. It uses the variables of `progress` |
| `meter-track` | `div` | `meter` | Background of the meter |
| `meter-fill` | `div` | `meter-track` | Filled part of the meter |
| `backup-status` | `div` | `section` | State of the database backups: a `stat-list` (the `stat-item` `status` with a `badge` of the last run, then `last-run`, `next-run`, `schedule`, `backups` and `size`), the error of the last run and a hint as `label`, and the button that exports the database now |
| `backup-list` | `ul` (`aria-label`) | `section` | Exports of the database, newest first; an `empty-state` instead while there is none |
| `backup-item` | `li` (`data-kind`) | `backup-list` | One export with `backup-info` and `backup-actions` |
| `backup-info` | `div` | `backup-item` | `backup-name` and `backup-meta` |
| `backup-name` | `span` | `backup-info` | File name of the export |
| `backup-meta` | `span` | `backup-info` | A `badge` of what created the export, its time and its size as `label`s |
| `backup-actions` | `div` | `backup-item` | Button that deletes the export |
| `trash-status` | `div` | `section` | State of the trash of the media folders: a `stat-list` (the `stat-item`s `files`, `size` and `retention`, the days a file is kept), a hint as `label` and the `button` `empty-trash` |
| `trash-list` | `ul` (`aria-label`, `aria-busy` while it loads again) | `section` | Files in the trash, newest first, by path or largest first as the `segmented-control` `trash-sort` chooses; an `empty-state` instead while the trash is empty, a `load-more` after it while there are more |
| `trash-item` | `li` (`data-kind`) | `trash-list` | One file in the trash with `trash-info` and `trash-actions` |
| `trash-info` | `div` | `trash-item` | `trash-name`, `trash-path` and `trash-meta` |
| `trash-name` | `span` | `trash-info` | File name |
| `trash-path` | `span` | `trash-info` | Folder of the file in its media folder (`/` for the top folder) |
| `trash-meta` | `span` | `trash-info` | A `badge` of why the file went into the trash, then as `label`s its media folder (`data-item="source"`), when it was moved (`trashed-at`), when it is deleted for good (`expires-at`) and its size (`size`) |
| `trash-actions` | `div` | `trash-item` | The `button`s `restore-file` and `delete-file` |
| `deletion-status` | `p` (`aria-live`) | `dialog-body` of the `dialog` `delete-track` | Shown while the server checks what the deletion of a song or of files of it removes |
| `deletion-text` | `p` | `dialog-body` of the `dialog` `delete-track` | What the deletion does: the song leaves the library, or the files go and the song keeps the others; with `data-item="data"` the text before `deletion-data` |
| `deletion-files` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `delete-track` | The files that go into the trash, sorted by path |
| `deletion-file` | `li` (`data-state`) | `deletion-files` | One file with `file-path` and `file-meta` (a `badge` of its kind and its size as `label` `size`) |
| `deletion-total` | `p` | `dialog-body` of the `dialog` `delete-track` | Number and total size of the files |
| `deletion-data` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `delete-track` | Only when the song leaves the library: the data of all profiles that goes with it, one `deletion-data-item` per kind |
| `deletion-data-item` | `li` (`data-item`) | `deletion-data` | The number of `plays`, `ratings`, `playlist-entries` or `favorites` of the song; kinds without any are left out |
| `deletion-hint` | `p` | `dialog-body` of the `dialog` `delete-track` | That the files can be restored from the trash |
| `cleanup-status` | `p` (`aria-live`) | `dialog-body` of the `dialog` `library-cleanup` or `cleanup-files` | Shown while the server looks at the folders or loads the files of a category; in `cleanup-files` also when a category has no files left |
| `cleanup-text` | `p` | `dialog-body` of the `dialog` `library-cleanup` | What the current step does: choosing the categories, confirming them or what was removed |
| `cleanup-total` | `p` | `dialog-body` of the `dialog` `library-cleanup` | Number and size of the files of all categories and when the folders were looked at |
| `cleanup-categories` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `library-cleanup` | Every category of the clean-up in the order of the server, one `cleanup-category` each |
| `cleanup-category` | `li` (`data-item`, `data-state`, `data-empty`) | `cleanup-categories` | One category (`data-item` `unused-pictures`, `unused-lyrics`, `replaced-picture-copies`, `replaced-lyrics-copies`, `online-covers-without-owner`, `empty-folders`, `leftovers`, `cache`, `unknown-files`, or `other` for a category of a newer server), state `selected` while it is selected, `data-empty="true"` without files; `cleanup-category-header` and, while expanded, `cleanup-files` |
| `cleanup-category-header` | `div` | `cleanup-category` | The `field` (checkbox) of the category with its name and help text, `cleanup-category-meta` and the `button` `toggle-files` (`aria-expanded`, state `expanded`) |
| `cleanup-category-meta` | `span` | `cleanup-category-header` | Number and size of the files as `label` `amount` and how they go as `label` `removals` |
| `cleanup-files` | `div` (`aria-busy` while it loads) | `cleanup-category` | The files of an expanded category: `cleanup-file-list`, `cleanup-status`, an `alert` with the `button` `retry-files` after an error and the `button` `more-files` while there are more |
| `cleanup-file-list` | `ul` | `cleanup-files` | The files loaded so far, one `cleanup-file` each |
| `cleanup-file` | `li` (`data-kind`) | `cleanup-file-list` | One file or empty folder (`data-kind` `trash`, `delete` or `clear`) with `file-path` and `file-meta`: a `badge` of how it goes and as `label`s its media folder (`source`), its last change (`modified-at`) and its size (`size`) |
| `cleanup-summary` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `library-cleanup` | The selected categories before they are removed, one `cleanup-summary-item` each |
| `cleanup-summary-item` | `li` (`data-item`) | `cleanup-summary` | One selected category: the `label`s `category`, `amount` and `removals` |
| `cleanup-hint` | `p` | `dialog-body` of the `dialog` `library-cleanup` | That files of the media folders go into the trash, files of the data folder are deleted and the cache is cleared |
| `cleanup-results` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `library-cleanup` | What the removal did, one `cleanup-result` per selected category |
| `cleanup-result` | `li` (`data-item`, `data-state`) | `cleanup-results` | One category (state `done`, or `partial` when files stayed): the `label`s `category`, `amount` and, when files stayed, `failed` |
| `merge-status` | `p` (`aria-live`) | `dialog-body` of the `dialog` `merge-tracks` | Shown while the server works out what merging the songs does |
| `merge-text` | `p` | `dialog-body` of the `dialog` `merge-tracks` | What the merge does: how many songs become one, which song stays and the kind of merge; with `data-item="data"` the text before `merge-data` |
| `merge-songs` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `merge-tracks` | The songs of the merge, the song that stays first, one `merge-song` each |
| `merge-song` | `li` (`data-state`) | `merge-songs` | One song: its title and artist as `label`s (`data-item` `title` and `artist`) and a `badge` `stays` or `merged` |
| `merge-files` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `merge-tracks` | Every file of the songs with what the merge does with it, one `merge-file` each |
| `merge-file` | `li` (`data-state`, `data-kind`) | `merge-files` | One file with `file-path`, `merge-file-target` if it gets a new name, and `file-meta` (a `badge` of its kind and one of what happens to it) |
| `merge-file-target` | `span` | `merge-file` | The path the file gets: the folder and base name of the song that stays with its own extension |
| `merge-data` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `merge-tracks` | The data of all profiles that moves to the song that stays, one `merge-data-item` per kind |
| `merge-data-item` | `li` (`data-item`) | `merge-data` | The number of `plays`, `ratings`, `playlist-entries` or `favorites` that move; kinds without any are left out |
| `merge-hint` | `p` | `dialog-body` of the `dialog` `merge-tracks` | That files the merge does not keep can be restored from the trash, or that no file is deleted |
| `split-status` | `p` (`aria-live`) | `dialog-body` of the `dialog` `split-track` | Shown while the server lists the files of the song |
| `split-text` | `p` | `dialog-body` of the `dialog` `split-track` | What a split does |
| `split-files` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `split-track` | Every file of the song, one `split-file` each |
| `split-file` | `li` (`data-state`, `data-kind`) | `split-files` | One file: a checkbox `field` with its path as `label`, `split-file-target` while it is chosen, and `file-meta` (a `badge` of its kind and its size as `label` `size`) |
| `split-file-target` | `span` | `split-file` | The path the chosen file gets with the new base name |
| `split-hint` | `p` | `dialog-body` of the `dialog` `split-track` | That the data of the profiles stays with the song and the new song reads its metadata from its files |
| `duplicate-list` | `ul` (`aria-label`) | `section` `duplicates` or `distinctions` on the page of a song of the review inbox | The possible duplicates of the song, or the songs marked as "not the same song", one `duplicate-item` each |
| `duplicate-item` | `li` (`data-state`) | `duplicate-list` | One song with `duplicate-info` and `duplicate-actions` |
| `duplicate-info` | `span` | `duplicate-item` | The `link` `duplicate-track` to the song, for a duplicate its folder and base name as `file-path`, and `file-meta` (a `badge` of the kind of merge or of why the songs are marked, then artist, album, length and media as `label`s, for a marked song also when it was marked as `label` `marked-at`) |
| `duplicate-actions` | `span` | `duplicate-item` | For a duplicate the `button`s `merge-tracks` and `mark-distinct`, for a marked song the `button` `unmark-distinct` |
| `import-folder-status` | `div` (`data-state`) | `section` | State of the watched import folder: `disabled`, `missing` (not mounted), `not-writable` or `watching`. A `stat-list` (the `stat-item` `state` with a `badge` of the same token, then `path`, `detection`, whether the file system reports new files or they are found when polling, `waiting`, `failed`, the files in `_failed`, and `last-check`), a hint what to do in the state as `label` (`data-item="hint"`) and the `button` `check-import-folder` |
| `media-import-drop` | `div` (`role="group"`, `data-state`, `aria-labelledby`, `aria-busy` while uploads run) | `section` `upload` of the page `media-import` | Where audio and video files for the import come from: files dropped onto it or the `button` `choose-files`; `icon` (slot `import-files`), the `label` `drop-hint` and the `view-actions` with the button |
| `media-import-refusals` | `ul` (`aria-label`) | `section` `upload` | Files the server did not take before their upload, newest first, one `media-import-refusal` each |
| `media-import-refusal` | `li` | `media-import-refusals` | An `alert` naming the file and why it was not taken, and the `button` `dismiss` (icon slot `close`) |
| `media-import-list` | `ul` (`aria-label`, `aria-busy` while it loads again) | `section` `imports` | The imports, newest first; an `empty-state` instead while there is none, a `load-more` after it while there are more |
| `media-import-item` | `li` (`data-kind`, `data-origin` `upload` or `folder`, `data-state`) | `media-import-list` | One import with `media-import-info` and `media-import-actions` |
| `media-import-info` | `div` | `media-import-item` | `media-import-name`, `media-import-path`, `media-import-meta` and, while the file is uploaded or processed, a `progress` (indeterminate while the server processes it) |
| `media-import-name` | `span` | `media-import-info` | Name of the uploaded file |
| `media-import-path` | `span` | `media-import-info` | Path of the file in its media folder, once the server placed it |
| `media-import-meta` | `span` | `media-import-info` | A `badge` of the status, then as `label`s the step of a running import (`data-item="stage"`), for a file of the import folder its path there (`origin`), why it was rejected or failed (`error`), where it went in `_failed` (`failed-path`), that its upload stopped in this browser (`stopped`), the `badge` `duplicate` for a possible duplicate, the match found online (`lookup`), its size (`size`) and when it started (`created-at`) |
| `media-import-actions` | `div` | `media-import-item` | The `link` `open-track` to the song of an imported file and the `button` `remove-import` (cancels an upload, removes a finished import from the list; disabled while the server processes it) |
| `theme-list` | `ul` (`aria-label`) | `section` | Uploaded themes on the theme page of the administration; an `empty-state` instead while there is none |
| `theme-item` | `li` (`data-item`, `data-variants`) | `theme-list` | One uploaded theme with `theme-preview`, `theme-info`, `theme-actions` and, while it is outdated or blocked, `theme-problems`; `data-item` is its id, `data-variants` its variants; state `busy` while it is replaced or deleted, `outdated` while it no longer passes the checks of the server, `blocked` while it breaks a security rule of the server and is no longer served |
| `theme-info` | `div` | `theme-item` | `theme-name` and `theme-meta` |
| `theme-name` | `span` | `theme-info` | Name of the theme |
| `theme-meta` | `span` | `theme-info` | A `badge` `outdated` or `blocked` with a visible `label` while the theme is outdated or blocked, then author, version, `theme-variants`, size and installation date of the theme as `label`s |
| `theme-actions` | `div` | `theme-item` | Buttons `replace` (upload a new version) and `delete` |
| `theme-problems` | `div` | `theme-item` | Why an outdated or blocked theme no longer passes the checks of the server: a `form-note` and `theme-errors`; state `outdated` or `blocked` like its `theme-item`; the base gives it a row of its own below `theme-info` and `theme-actions` |
| `theme-errors` | `ul` (`aria-label`) | `section`, `theme-problems` | Why an uploaded theme package was rejected or an installed theme is outdated, one `theme-error` per problem |
| `theme-error` | `li` (`data-item`) | `theme-errors` | One problem; `data-item` is its code, for example `css.external_url` (see [Uploaded themes](#uploaded-themes)) |
| `theme-error-location` | `span` | `theme-error` | File and line of the problem; missing for problems of the package as a whole |
| `theme-error-message` | `span` | `theme-error` | Message of the problem |
| `scrobble-list` | `ul` (`aria-label`, `aria-busy` while it loads) | `section` | Scrobbling services of the profile on the settings page (Last.fm, ListenBrainz) |
| `scrobble-item` | `li` (`data-item`) | `scrobble-list` | One service with `scrobble-info`, a `form-note` while the service needs attention, and `scrobble-actions` |
| `scrobble-info` | `div` | `scrobble-item` | `scrobble-name` and `scrobble-meta` |
| `scrobble-name` | `span` | `scrobble-info` | Name of the service |
| `scrobble-meta` | `span` | `scrobble-info` | A `badge` of the state of the connection, then the account, the time of the last sent song and the number of songs waiting to be sent as `label`s |
| `scrobble-actions` | `div` | `scrobble-item` | Buttons that connect, test and disconnect the service |
| `service-list` | `ul` (`aria-label`) | `section` `services` of `data-view="admin-services"`, `section` `streaming` of the settings | The external services whose keys the server keeps (fanart.tv, Last.fm, Apple Music) or the profile keeps (its Spotify app), one `service-item` each |
| `service-item` | `li` (`data-item`, `aria-busy` while it saves, tests or removes) | `service-list` | One service with `service-info`, `service-summary`, `service-limits` (only services with limits), a `form-note` `state-hint`, the `disclosure` `guide`, a `form` `service-key` and, after an action, an `alert` `result` |
| `service-info` | `div` | `service-item` | `service-name` and `service-meta` |
| `service-name` | `h3` | `service-info` | Name of the service |
| `service-meta` | `span` | `service-info` | A `badge` of the state of the keys, then as `label`s where they come from (`data-field="source"`, only when environment variables set them) and when they were tested (`data-field="tested-at"`) |
| `service-summary` | `div` | `service-item`, `scrobble-item` | What the service enables (`form-note` `enables`) and what happens without it (`form-note` `without`) |
| `service-actions` | `div` | `form` of `service-item` | The `button`s `save`, `test` and `remove` |
| `guide-steps` | `ol` | `disclosure` `guide` of `service-item` and `scrobble-item` | The steps of the guide of a service in their order, one `guide-step` each |
| `guide-step` | `li` (`data-index`, from 1) | `guide-steps` | The text of the step as `label`, optionally a `link` to the official page of the service (opens in a new tab, `data-item`) and a `guide-value` |
| `guide-value` | `span` (`data-field`, `data-state`) | `guide-step` | A value of this server to enter at the service: its `label`, `guide-value-text`, the `button` `copy` and after copying a `field-hint` |
| `guide-value-text` | `code` | `guide-value` | The value itself, for example the callback address of Last.fm |
| `service-limits` | `ul` | `service-item` | The limits of a service that its guide has to name, one `service-limit` each, for example Spotify Premium and the 5 users of a Spotify app in development mode; only services with limits |
| `service-limit` | `li` | `service-limits` | One limit as text |
| `streaming-connection` | `div` (`data-item`) | `service-item` `spotify` of the settings, `section` `streaming` of the settings | The connection of the profile to its account at a streaming service: for `spotify` in its `service-item` (the `service-meta` with a `badge` and the `label`s `account` and `connected-at`, `form-note`s, `service-actions` with the `button`s `connect`, `test-connection` and `disconnect`, the `form-note` `revoke` with the `link` `spotify-apps`, an `alert` `connection-result`), for `apple-music` whether the server offers it (`service-name`, `service-meta`, `form-note`s and the `link` `open-apple-music`) |
| `streaming-notice` | `p` (`data-source`) | `view` `streaming` | That the page remote-controls the account at the service and its music is not part of the library |
| `streaming-panel` | `div` (`data-item`) | `view` `streaming` | The content of one service (`spotify` or `apple-music`): an `empty-state` while it is not connected or signed in, otherwise `streaming-remote` and the `section` `streaming-library` |
| `streaming-remote` | `section` (`aria-labelledby`) | `streaming-panel` | The remote control of the service: a `cover` with the artwork of the service, `streaming-now`, `streaming-seek`, `streaming-controls`, `streaming-volume` (only when the device can change its volume), the `field` `streaming-device` (Spotify: the devices of the account) or a `form-note`, and the `link` `open-external` to the song at the service |
| `streaming-now` | `div` | `streaming-remote` | `streaming-title`, `streaming-artist` and `streaming-source` |
| `streaming-title` | `h2` | `streaming-now` | Title of the song that plays at the service, or that nothing plays |
| `streaming-artist` | `p` | `streaming-now` | Artists of the song; only with a song |
| `streaming-seek` | `div` | `streaming-remote` | A `slider` for the position and `transport-time` with `time-elapsed` and `time-duration` |
| `streaming-controls` | `div` (`role="group"`) | `streaming-remote` | The `button`s `previous`, `play` (`data-state` of the playback) and `next` |
| `streaming-volume` | `div` | `streaming-remote` | A `slider` for the volume of the device |
| `streaming-detail` | `div` | `section` `streaming-library` | Head of an opened playlist or album: the `button`s `back` and `play-all` and its name as `section-title` |
| `streaming-list` | `ul` (`aria-label`, `aria-busy` while a page loads) | `section` `streaming-library` | Playlists, albums or songs of the account at the service, one `streaming-item` each; after it an `empty-state` when there are none and `load-more` while the service has more |
| `streaming-item` | `li` (`data-kind`, `aria-current`, `aria-disabled`) | `streaming-list` | One entry: a `cover` with the picture of the service, `streaming-item-info`, `streaming-item-duration` (songs) and the `button` `play` |
| `streaming-item-info` | `button` (playlists and albums, opens their songs) or `div` (songs) | `streaming-item` | `streaming-item-title` and `streaming-item-meta` |
| `streaming-item-title` | `span` | `streaming-item-info` | Name of the playlist, album or song |
| `streaming-item-meta` | `span` | `streaming-item-info` | Owner, artists, year, album or number of songs as one text |
| `streaming-item-duration` | `span` | `streaming-item` | Length of a song |
| `known-devices` | `ul` (`aria-label`) | `section` `devices` | The devices of the profile on the settings page, open ones first; a `form-note` instead while they load (`aria-busy="true"`) or while there are none |
| `known-device` | `li` (`data-state`) | `known-devices` | One device: an `icon` of its kind, `known-device-info` and, for a device that is not open, `known-device-actions` |
| `known-device-info` | `div` | `known-device` | A `form` (`data-item="rename-device"`) with the `field` `device-name`, saved on Enter and when it is left (empty brings back the name the device reports), and `device-meta` |
| `known-device-actions` | `div` (`role="group"`, `aria-label`) | `known-device` | The `button` `forget-device`, which asks in the `dialog` `forget-device` (`button` `confirm-forget-device`) |
| `device-themes` | `div` (`role="group"`, `aria-labelledby`, `data-state`) | `section` `appearance` of the settings page, after the `field` `theme-appearance` | The devices of the profile that show a theme of their own instead of the theme of the profile, shown only while there are some (or they cannot be loaded): `device-themes-title`, a `form-note`, `alert`s for errors and results and the `device-theme-list`. The base makes it a size container `wavemp-device-themes` and puts the `button` below the name of the device below `30rem` |
| `device-themes-title` | `h3` | `device-themes` | Title of the devices with a theme of their own |
| `device-theme-list` | `ul` (`aria-labelledby`) | `device-themes` | The devices with a theme of their own, in the order of the server |
| `device-theme-item` | `li` (`data-state`) | `device-theme-list` | One device: an `icon` of its kind, `device-theme-info` and the `button` `reset-device-theme` ("Use the theme of the profile") |
| `device-theme-info` | `span` | `device-theme-item` | The name of the device as `label` and its theme with the appearance (for themes with two variants) as `device-meta`, for this device starting with "This device" |
| `file-selection-filters` | `div` | `section` | Search, filter and sort order of the file selection: a `search` and the `segmented-control`s `file-filter` and `file-sort` |
| `file-selection-list` | `ul` (`aria-label`, `aria-busy` while it loads again) | `section` | Songs of the file selection; an `empty-state` instead while none matches |
| `file-selection-item` | `li` | `file-selection-list` | One song with `file-selection-info` |
| `file-selection-info` | `div` | `file-selection-item` | `file-selection-title`, artist and album as `label`, `file-path` and `file-meta` |
| `file-selection-title` | `a` | `file-selection-info` | Title of the song; opens the page where its files are selected |
| `file-choices` | `div` (`role="radiogroup"`, `aria-labelledby`) | `section` | The files a song can use in one category (`data-item` `audio`, `video` or `cover`): an `indicator` and one `file-choice` per option. One tab stop; the arrow keys, Home and End move the focus, Space and Enter select (every selection is saved at once). It carries the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `file-choice` | `button` (`role="radio"`, `aria-checked`) | `file-choices` | One option with `file-path` and `file-meta`; `data-item` is `automatic` (the file of the highest quality), `file` or `missing` (a selected file that is gone) |
| `online-search` | `div` (`data-owner`, `data-state`, `aria-busy`) | `dialog-body` of the `dialog` `online-search` or `lyrics-search` | The online search for album info of a song or album (admins only), a size container `wavemp-online-search`: while searching a `progress`; then `alert`s for an error, the `online-section`s `matches` and `compare` and the `form-note` `online-source` with the note on the sources; after applying one `alert` per result. The base widens the `dialog` `online-search` to 46rem. With `data-owner="lyrics"` the search of lyrics on LRCLIB for a song: the `online-search-form`, while searching a `progress`, then an `alert` for an error or no results, the `online-section` `matches` with the `online-matches` `lyrics` (and the `form-note` `other-version` while the selected track is another version) and the `form-note` `lyrics-source`; after choosing an `alert`. The base widens the `dialog` `lyrics-search` to 46rem as well |
| `online-search-form` | `form` (`aria-label`) | `online-search` | The search terms of the search of lyrics: the `field`s `title` and `artist` (`data-field`), the `button` `search` and the `form-note` `artist-hint`. The base puts the fields and the button in a row with the note below, and below 30rem of the `online-search` one below the other |
| `online-section` | `section` (`data-item`) | `online-search`, `artist-picture-editor` | `matches` (the matches) or `compare` (the comparison of the selected match), each with an `online-section-title`; in `artist-picture-editor` `sources`, `upload`, `online-picture`, `matches`, `candidates` and `crop` |
| `online-section-title` | `h3` | `online-section` | Heading of the section |
| `online-matches` | `div` (`role="radiogroup"`, `aria-labelledby`, `aria-disabled`, `data-item`) | `online-section` `matches` | The matches, the best first: an `indicator` and one `online-match` each; in the search of lyrics with `data-item="lyrics"`, whose `online-match`es have no `online-match-agreement`. One tab stop; the arrow keys, Home and End select. It carries the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `online-match` | `button` (`role="radio"`, `aria-checked`, `data-state`) | `online-matches` | One match with `online-match-title`, `online-match-artist`, for a song `online-match-album`, `online-match-release` and `online-match-agreement`; the agreement is the runtime variable `--wmp-agreement` |
| `online-match-title` | `span` | `online-match` | Title of the song or name of the album the match suggests |
| `online-match-artist` | `span` | `online-match` | Artist of the song or album artist; missing if the match knows none |
| `online-match-album` | `span` | `online-match` | Album of the song, or a text for a song without album |
| `online-match-release` | `span` | `online-match` | The release with one `online-match-detail` per known detail |
| `online-match-detail` | `span` (`data-field`, `data-state`) | `online-match-release` | `year`, `country`, `format` (for example CD) or `tracks` (number of songs); in the search of lyrics `duration`, `synchronized` (state `synchronized` or `static`: whether the lyrics have times) and `other-version` (only for a track of another duration, of which only the plain lyrics are kept) |
| `online-match-agreement` | `span` | `online-match` | Agreement with the song or album: a `meter` and the percentage as `label` (hidden from screen readers, the `meter` names it) |
| `online-compare` | `table` | `online-section` `compare` | Current and suggested values side by side: the header row `online-compare-head` and one `online-compare-row` per field and for the cover. Below a width of 30rem of `online-search` the rows are grids: the field spans the row, the current and suggested values share the line below |
| `online-compare-head` | `tr` | `online-compare` | Column headers: field, now, suggested |
| `online-compare-row` | `tr` (`data-field`, `data-state`, `data-active`) | `online-compare` | One field (`data-field` as in the metadata editor: `title`, `artist`, `album`, `album-artist`, `year`, `number`, `disc`, `genre`) or the cover (`cover`); `data-active="true"` while it is chosen to be applied |
| `online-compare-field` | `th` | `online-compare-row` | The `field` with the checkbox that chooses the field or the cover |
| `online-compare-current` | `td` | `online-compare-row` | The current value as `label` (a text for an empty value), for the cover the current `cover` |
| `online-compare-suggested` | `td` | `online-compare-row` | The suggested value as `label`, for the cover the `cover` from the Cover Art Archive, a `progress` while it loads or a `label` without one |
| `artist-picture-editor` | `div` (`data-state`, `aria-busy`) | `dialog-body` of the `dialog` `artist-picture` | Changes the picture of an artist (admins): the `online-section` `sources` with `picture-sources`, the `segmented-control` `artist-picture-mode` (`segment`s `upload` and `online`), `alert`s for errors and results, then for `upload` the `online-section` `upload` (`avatar-crop` of the chosen picture, or the uploaded `cover` with a `form-note`, and an `image-source` whose `view-actions` hold the `button`s `choose-file` and `remove-uploaded`), for `online` the `online-section` `online-picture` (the stored online `cover` and its `artist-credit`), the `form-note` `online-privacy`, the `online-section`s `matches`, `candidates` and `crop` (each with `data-state` and an `online-section-title`; `crop` holds the `avatar-crop` of the preview or, without it, the `form-note` `preview-failure` and, unless the service has no usable picture, `view-actions` with the `button` `retry-preview`) and `view-actions` with the `button`s `find-online`, `change-match` and `remove-online`. The `dialog-footer` holds `upload` or `take-over` |
| `picture-sources` | `ol` | `online-section` `sources` | The sources of the picture in the order in which they win, one `picture-source` each |
| `picture-source` | `li` (`data-source`, `data-state`, `aria-current`) | `picture-sources` | One source (`data-source` `local`, `uploaded`, `online` or `albums`) with `picture-source-name` and `picture-source-state`; `aria-current="true"` on the one viewers see |
| `picture-source-name` | `span` | `picture-source` | Name of the source |
| `picture-source-state` | `span` | `picture-source` | Its state as text, for example which source hides a stored picture |
| `artist-match-list` | `div` (`role="radiogroup"`, `aria-labelledby`, `aria-disabled`) | `online-section` `matches` | Artists of MusicBrainz with the name of the artist, the best first: an `indicator` and one `artist-match` each. One tab stop; the arrow keys, Home and End select. It carries the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `artist-match` | `button` (`role="radio"`, `aria-checked`, `data-state`) | `artist-match-list` | One artist with `artist-match-name`, `artist-match-details` and, for the one chosen last time, a `badge` `remembered` |
| `artist-match-name` | `span` | `artist-match` | Name of the artist on MusicBrainz |
| `artist-match-details` | `span` | `artist-match` | What tells artists of the same name apart, one `label` each: description, kind, country, years |
| `picture-candidate-list` | `div` (`role="radiogroup"`, `aria-labelledby`, `aria-disabled`) | `online-section` `candidates`, `picture-search` | Pictures of the artist, or releases with a front cover for an album or song, found online: an `indicator` and one `picture-candidate` each, like `artist-match-list` |
| `picture-candidate` | `button` (`role="radio"`, `aria-checked`, `data-state`, `data-provider`) | `picture-candidate-list` | One picture: its preview as `cover`, `picture-candidate-provider`, `picture-candidate-author`, `picture-candidate-license` and `picture-candidate-size`, all as text |
| `picture-candidate-provider` | `span` | `picture-candidate` | Service the picture comes from |
| `picture-candidate-author` | `span` | `picture-candidate` | Author of the picture; missing if the service names none |
| `picture-candidate-license` | `span` | `picture-candidate` | License of the picture; missing if the service names none |
| `picture-candidate-size` | `span` | `picture-candidate` | Width and height of the picture in pixels |
| `picture-candidate-title` | `span` | `picture-candidate` | Title of a release found by the picture search of an album or song |
| `picture-candidate-artist` | `span` | `picture-candidate` | Artist of the release; missing if it names none |
| `picture-candidate-detail` | `span` | `picture-candidate` | Year, country and format of the release, as far as known |
| `picture-candidate-note` | `span` | `picture-candidate` | Says that the release has no front cover; such a release cannot be chosen |
| `artist-alias-editor` | `div` (`data-state`, `aria-busy`) | `dialog-body` of the `dialog` `artist-aliases` | The aliases of an artist (admins), other names the search finds it by: the `form-note` `artist-aliases-hint`, `alert`s for an error or a result, a `progress` while loading, then the `alias-list` or the `form-note` `no-aliases`, the `form` `add-alias` (the `field` `alias-name` and the `button` `add-alias`), `view-actions` with the `button` `import-aliases` and the `form-note` `artist-aliases-privacy`. `data-state` is `loading`, `ready` or `error`, while a change runs `add`, `remove` or `import`. The `dialog-footer` holds the `button` that closes it |
| `alias-list` | `ul` (`aria-label`) | `artist-alias-editor` | The aliases sorted by name, one `alias` each |
| `alias` | `li` (`data-source`) | `alias-list` | One alias with `alias-name`, `alias-source` and the `button` `remove-alias` (`data-variant="icon"`, icon `alias-remove`) |
| `alias-name` | `span` | `alias` | The alias as it was added |
| `alias-source` | `span` | `alias` | Where the alias comes from, as text |
| `review-filters` | `div` | `section` | Search, filter and sort order of the review inbox: a `search` and the `segmented-control`s `review-filter` and `review-sort` |
| `review-bulk` | `div` (`role="group"`) | `section` | Bulk actions of the review inbox: a `field` with a `checkbox` that selects all loaded unreviewed songs, the `button` `selection-mode` (`aria-pressed`, icon slot `review-select`; a tap on a song then selects it instead of opening it, for phones), the number of selected songs as `label` (`data-field="selected-count"`), the `button` `edit-selected` (`aria-pressed` while the editor of several songs is open) and the `button` `mark-selected-reviewed` |
| `library-check-status` | `idle`, `queued` or `running` |
| `library-issue-item` | `problem` or `hint` (videos without audio, songs without video and names that may stand for several artists are hints only) |
| `empty-state` in `data-view="admin-checks"` | `clean` when the last check found no problems, `unchecked` before the first check, `filtered` when no problem matches the filter or search |
| `review-workspace` | `div` (`data-state`) | `section` | `review-list` and, while it is open, the editor of several songs (the `section` `review-batch`); the base puts them side by side from 64rem on while the editor is open and keeps the editor in sight |
| `review-list` | `ul` (`aria-label`, `aria-busy` while it loads again, `data-state`) | `review-workspace` | Songs of the review inbox, one `review-item` each. A click on a song outside its links and checkbox selects it alone, with Ctrl or Cmd adds or removes it, with Shift selects the songs from the last one chosen |
| `review-item` | `li` | `review-list` | One song: `review-select`, its `cover` and `review-info` |
| `review-select` | `label` | `review-item` | The area around the `checkbox` of the song (disabled once the song is reviewed, then with the state `disabled`); a tap on it selects the song |
| `review-info` | `div` | `review-item` | `review-title`, artist and album as `label` (`data-field="context"`), `file-path` (folder and base name of the files) and `review-meta` |
| `review-title` | `a` | `review-info` | Title of the song; opens it in the metadata editor of the review inbox |
| `review-meta` | `span` | `review-info` | A `badge` `reviewed` for songs reviewed since the list was loaded, when the song was added as `label` (`data-field="first-seen-at"`) and `review-tags` |
| `review-tags` | `span` | `review-meta`, `detail-info` | Hint which tags the file of a song lacks: `icon` (slot `tags-missing`), a `label` and one `badge` `missing-tag` per field (`data-field` `title`, `artist`, `album`, `year`, `number` or `genre`, like the fields of the metadata editor); missing while the tags are complete |
| `review-actions` | `div` (`role="group"`) | `view` | Actions of a song of the review inbox: the `button`s `save-and-review` (submits the metadata editor), `mark-reviewed`, `skip` and, where the admin may delete songs, `delete-song` |
| `review-nav` | `nav` | `view` | Previous and next song of the review inbox: the `button`s `previous` and `next` and the position as `label` (`data-field="position"`) |
| `review-batch-tracks` | `ol` (`aria-labelledby`) | `section` `review-batch` | The selected songs in the order they were selected, one `review-batch-track` each |
| `review-batch-track` | `li` (`data-state`) | `review-batch-tracks` | One selected song: its track number as `label` (`data-field="number"`; the number it gets in the order of the selection while "Number in selection order" is on, missing for a song without one), its title as `label` (`data-field="title"`), a `badge` `no-audio` or `not-writable` for a song whose tags cannot be written, and `btn-item-menu` with the menu of the song |
| `review-batch-summary` | `div` (`role="status"`, `data-state`) | `section` `review-batch` | What saving would change, as the server computes it: a `form-note` `none` while nothing changes, otherwise the `form-note` `total` (songs that change of all selected) and `review-batch-changes` |
| `review-batch-changes` | `ul` | `review-batch-summary` | One `review-batch-change` per changed field |
| `review-batch-change` | `li` (`data-field`) | `review-batch-changes` | A field and the number of songs it changes in; `data-field` is `artist`, `album`, `album-artist`, `year`, `number`, `disc`, `genre`, `mood` or `cover` |
| `review-batch-actions` | `div` (`role="group"`) | `section` `review-batch` | The `button`s `close-batch`, `discard-batch`, `save-batch` (icon slot `review-save`) and `save-batch-and-next` (`data-variant="primary"`, icon slot `review-done`) |
| `protected-file-list` | `ul` (`aria-label`, `aria-busy` while it loads again) | `section` `protected-files` | Copy-protected (DRM) audio and video files of the media folders, which no song plays, by media folder and path; the `section` `protected-files` of the review inbox (above the `section` `review`, with an `h2` as `section-title`, the `form-note` `protected-files` and a `load-more` while there are more) is only there while there are such files, or with an `alert` when they could not be loaded |
| `protected-file` | `li` (`data-kind`) | `protected-file-list` | One protected file with `protected-file-info` and, when it belongs to a song (which plays another file), `protected-file-actions` |
| `protected-file-info` | `div` | `protected-file` | `protected-file-name`, `protected-file-path` and `protected-file-meta` |
| `protected-file-name` | `span` | `protected-file-info` | File name |
| `protected-file-path` | `span` | `protected-file-info` | Folder of the file in its media folder (`/` for the top folder) |
| `protected-file-meta` | `span` | `protected-file-info` | The `badge` `protected` (with `icon`, slot `protected-file`, and `label`: protected, not playable), then as `label`s the kind (`data-item="kind"`), artist and title of its tags (`tags`, only with tags), its media folder (`source`), when the scan found it (`first-seen-at`) and its size (`size`) |
| `protected-file-actions` | `div` | `protected-file` | The `link` `open-song-files` to the page of the files of its song |
| `wanted-filters` | `div` | `section` `wanted` | Search, filter and sort order of the wanted songs: a `search` and the `segmented-control`s `wanted-state` and `wanted-sort` |
| `wanted-list` | `ul` (`aria-label`, `aria-busy` while it loads again) | `section` `wanted` | The wanted songs, one `wanted-item` each |
| `wanted-item` | `li` (`data-state`) | `wanted-list` | One wanted song: `wanted-info`, `wanted-wishes`, `wanted-actions` and, with possible matches, `wanted-matches` |
| `wanted-info` | `div` | `wanted-item` | `wanted-title`, the `label` `context` (artist and album as the playlists name them) and `wanted-meta` |
| `wanted-title` | `span` | `wanted-info` | Title of the wanted song |
| `wanted-meta` | `span` | `wanted-info` | The `badge`s `declined` and `possible-match` (with `icon`) and the `label`s `duration` and `created-at` (since when the song is wanted) |
| `wanted-wishes` | `ul` (`aria-label`) | `wanted-item` | Who wants the song: one `wanted-wish` per profile |
| `wanted-wish` | `li` | `wanted-wishes` | One profile: the `label`s `profile` (its name) and `playlists` (the playlists that hold the song) |
| `wanted-actions` | `div` | `wanted-item` | The `button` `decline-wanted` ("Will not be added") or, for a declined song, `restore-wanted` ("Wanted again") |
| `wanted-matches` | `ul` (`aria-label`) | `wanted-item` | Songs of the library that may be the wanted song under other tags, one `wanted-match` each |
| `wanted-match` | `li` | `wanted-matches` | One possible match: `wanted-compare` and `wanted-match-actions` |
| `wanted-compare` | `table` | `wanted-match` | The wanted song beside the song of the library: `wanted-compare-caption`, a header row and one `wanted-compare-row` per field; the cells carry `data-side` (`field`, `wanted` or `library`) |
| `wanted-compare-caption` | `caption` | `wanted-compare` | Says that this is a possible match and how similar it is |
| `wanted-compare-row` | `tr` (`data-field`, `data-state`) | `wanted-compare` | One field (`data-field` `title`, `artist`, `album` or `duration`): the name of the field as `label` with the `label` `comparison` (same, different or unknown) in its `th`, then the value of the playlists and that of the library |
| `wanted-match-actions` | `div` | `wanted-match` | The `button`s `confirm-match` and `dismiss-match` and the `link` `edit-metadata` (with `icon` and `label`) to the metadata editor of the song of the library |
| `library-check-status` | `div` | `section` | State of the library check: a `stat-list` (while a check waits or runs the `stat-item` `status` with a `badge` `queued` or `running`, then `checked-at`, `tracks`, `problems` and `hints`), the error of the last run (`label` `data-item="error"`) and a hint as `label`, and the `button` `run-check` that checks the library now |
| `library-issue-filters` | `div` | `section` | Filter, search and sort order of the problems: the `segmented-control` `issue-type` (one `segment` per kind of problem and `all`, each with a `badge` holding the number), a `search` and the `segmented-control` `issue-sort` |
| `library-issue-list` | `ul` (`aria-label`, `aria-busy` while it loads again) | `section` | Problems of the library check; an `empty-state` instead while none matches |
| `library-issue-item` | `li` | `library-issue-list` | One problem: `library-issue-info` and `library-issue-actions`; `data-item` is the kind of problem (`unreadable-file`, `missing-tags`, `unknown-album`, `missing-cover`, `possible-duplicate`, `video-without-audio`, `audio-without-video`, `possible-multiple-artists` and `organize-conflict`) |
| `library-issue-info` | `div` | `library-issue-item` | `library-issue-meta`, `library-issue-title`, artist and album as `label`, `file-path` (the folder and base name of the files of the song, or the path of an unreadable file) and `library-issue-detail` |
| `library-issue-meta` | `span` | `library-issue-info` | The kind of problem as `badge` and the length of the song as `label` (`data-field="duration"`) |
| `library-issue-title` | `a` | `library-issue-info` | Title of the song; opens the page of the song |
| `library-issue-detail` | `p` | `library-issue-info` | What is wrong as `label` (the missing tags, why a file is unreadable, ...); for a possible duplicate also the `link` `related-track` to the other song, its `file-path` and its length as `label` (`data-field="related-duration"`) |
| `artist-split` | `p` (`data-state`) | `library-issue-info` of the hint `possible-multiple-artists` | The suggested artists of a name that may stand for several artists: a `label` and `artist-split-names`, followed by an `alert` after an answer; `data-state` is `saving`, `split` or `keep` after an answer, `failed` or `not-writable` when it could not be written |
| `artist-split-names` | `span` | `artist-split` | The suggested artists as `artist-name`s with `artist-separator`s |
| `library-issue-actions` | `div` (`role="group"`, `aria-label`) | `library-issue-item` | Where the problem is fixed: for the hint `possible-multiple-artists` of a song with an audio file first the `button`s `split-artists` (primary) and `keep-artist` (`data-item`), which write the answer into the file at once; then the `link`s `open-organize` (the organize page, for the problem `organize-conflict`), `edit-metadata` (the metadata editor of the song), `search-online` (its online search) and `show-files` (the page of its files); songs without an audio file only have `show-files`, unreadable files without a song no actions |
| `organize-availability` | `div` (`data-state`) | `view` `admin-organize` | Whether the media folders can be organized: a `alert` with the reason when they cannot (states in [States](#states)) |
| `organize-progress` | `div` (`data-state`, `data-kind`) | `view` | An organize operation that computes its preview or moves files: its status as `label` (`data-field="status"`), a `progress`, the count as `label` (`data-field="count"`) and `view-actions` with the `button` `stop` (icon `organize-stop`); `data-kind` is `OwnAlbum`, `Library`, `Undo` or `Automatic` |
| `organize-log` | `ul` (`aria-label`, `aria-busy`) | `section` `organize-log` | The log of the organization, newest first, one `organize-entry` each; an `empty-state` instead while it is empty |
| `organize-entry` | `li` (`data-state`, `data-kind`) | `organize-log` | One preview, run, automatic move or undo: an `icon` of its kind (`own-album`, `admin-organize`, `organize-automatic` or `organize-undo`), `organize-entry-info` and `organize-entry-actions`; `data-kind` is `own-album`, `library`, `automatic` or `undo` |
| `auto-organize` | `div` (`data-state` `on`, `off` or `unknown`) | `section` `auto-organize-queue` of `view` `admin-organize` | The queue of automatic organizing: the `form-note` `auto-organize-setting` (same `data-state`) with a `label` and a `link` to the setting, `auto-organize-queue` or an `empty-state` (`data-item="auto-organize-queue"`), an `alert` when it cannot be loaded or cleared, and `view-actions` with the `button`s `more` and `clear-auto-organize-queue` (icon `clear-queue`) |
| `auto-organize-queue` | `ul` (`aria-label`, `aria-busy`) | `auto-organize` | The songs waiting to follow the layout template, the next due first, one `auto-organize-entry` each |
| `auto-organize-entry` | `li` (`data-state`, `data-trigger`) | `auto-organize-queue` | One waiting song: the `icon` `organize-automatic` and `auto-organize-entry-info`; `data-state` is why it waits (`disabled`, `delay`, `ready`, `playing`, `streaming`, `transcoding`, `busy`, `media-read-only`, `media-unavailable`, `template-invalid`), `data-trigger` the change that queued it (`metadata-edit`, `cover`, `own-album`, `online-metadata`, `review`) |
| `auto-organize-entry-info` | `div` | `auto-organize-entry` | `auto-organize-entry-title`, `auto-organize-entry-meta` and `auto-organize-entry-location` |
| `auto-organize-entry-title` | `span` | `auto-organize-entry-info` | A `link` to the song with its title and its artist as `label` (`data-field="artist"`) |
| `auto-organize-entry-meta` | `span` | `auto-organize-entry-info` | Why the song waits as `badge` (tokens `wait` and the value of `data-state`), the change as `label` (`data-field="trigger"`) and its time as `label` (`data-field="changed-at"`) |
| `auto-organize-entry-location` | `span` | `auto-organize-entry-info` | Where the files lie now: the media folder (`label`, `data-field="source"`) and the folder and base name (`label`, `data-field="path"`) |
| `organize-entry-info` | `div` | `organize-entry` | `organize-entry-title`, `organize-entry-meta` and, for a run that ended without success, the reason as `label` (`data-field="error"`) |
| `organize-entry-title` | `span` | `organize-entry-info` | What was organized, e.g. the name of the own album |
| `organize-entry-meta` | `span` | `organize-entry-info` | The status as `badge` (tokens `status` and the status), the `badge` `undone`, and as `label`s when it was created (`data-field="created-at"`) and the numbers of songs, moved songs and conflicts (`data-field` `songs`, `done`, `conflicts`) |
| `organize-entry-actions` | `div` (`role="group"`, `aria-label`) | `organize-entry` | The `button`s `open-preview` (a preview that can still be applied), `show-changes` and `undo` |
| `organize-panel` | `div` (`data-state` `preview` or `changes`) | `dialog-body` of the `dialog` `organize-preview` | What an organize operation changes: `organize-summary`, a `form-note`, the `segmented-control` `organize-filter` (`segment`s `all`, `conflicts` and `warnings`, each with a `badge` with the tokens `count`, `all`, `conflict` or `warning` and `empty`), `organize-items` and in a preview with conflicts the `field` `skip-conflicts` |
| `organize-summary` | `p` (`data-state`) | `organize-panel` | The numbers of songs, conflicts and warnings as `label`s (`data-field` `songs`, `conflicts`, `warnings`) |
| `organize-items` | `ol` (`aria-label`, `aria-busy`) | `organize-panel` | The manifest of an organize operation: one `organize-item` per song, cover or folder in the order they run. In a `dialog` with `data-scroll="list"` it is the only part that scrolls; `organize-panel` shrinks with it, so its other parts (summary, filter, `skip-conflicts`) stay in sight |
| `organize-item` | `li` (`data-state`, `data-kind`) | `organize-items` | One song (`data-kind` `Track`), cover of an own album (`AlbumCover`) or the other files of a folder (`FolderFiles`): `organize-item-header`, `path-route`, `organize-tags` and `organize-problem`s |
| `organize-item-header` | `div` | `organize-item` | `organize-item-title`, the artist as `label` (`data-field="artist"`), one `badge` per extension of the files that move together (tokens `file` and the extension) and in the changes of a run the status of the item as `badge` (tokens `status` and the status) |
| `organize-item-title` | `span` | `organize-item-header` | Title of the song, or the name of the cover or folder |
| `organize-tags` | `ul` (`aria-label`) | `organize-item` | The tags written into the audio file, one `organize-tag` each |
| `organize-tag` | `li` (`data-field`) | `organize-tags` | One tag (`data-field` `Album`, `AlbumArtist`, `TrackNumber`, `TrackCount`, `DiscNumber`, `Year` or `Genre`): its name and its new value as `label`s (`data-field` `name` and `value`) |
| `organize-problem` | `p` (`data-state` `conflict` or `warning`, `data-item`) | `organize-item` | The conflict of an item (icon `organize-conflict`) or one of its warnings (icon `organize-warning`, `data-item` the code of the warning) with its text as `label` |
| `path-route` | `div` (`data-state`) | `organize-item`, `template-preview-item` | Where a file goes: `path-from` and `path-to` |
| `path-from` | `p` | `path-route` | The path now: a `label` (hidden by the base) and the `path-segment`s with `path-separator`s between them |
| `path-to` | `p` | `path-route` | The new path: the `icon` `path-arrow` (only when there is an old path), a `label` (hidden by the base) and the `path-segment`s with `path-separator`s between them |
| `path-segment` | `span` (`data-state`, `data-kind`) | `path-from`, `path-to`, `form-note` `layout-template` | One folder (`data-kind="folder"`) or the file name (`file`) of a path, `root` for the media folder itself; on the organize page also the layout template as text (`template`) |
| `path-separator` | `span` (`aria-hidden`) | `path-from`, `path-to` | Between two `path-segment`s, with the `icon` `path-separator` |
| `template-field` | `div` (`data-state`) | `form` `organizing-settings` | The editor of the layout template: `template-presets`, the `field` `layout-template` and `template-tokens` |
| `template-presets` | `div` | `template-field` | A `label` and the `segmented-control` `template-preset` with the `segment`s `folders`, `flat` and `custom` (an active element with `indicator`) |
| `template-tokens` | `div` (`role="group"`, `aria-label`) | `template-field` | One `template-token` per placeholder |
| `template-token` | `button` (`data-item`) | `template-tokens` | Inserts a placeholder at the cursor: its name and the placeholder as `label`s (`data-field` `name` and `token`); `data-item` is `albumArtist`, `artist`, `album`, `year`, `discNumber`, `trackNumber`, `title` or `genre` |
| `template-preview` | `div` (`data-state`, `aria-busy`) | `form` `organizing-settings` | The live preview of the layout template: a `form-note` and `template-preview-list` |
| `template-preview-list` | `ul` (`aria-label`) | `template-preview` | One `template-preview-item` per song |
| `template-preview-item` | `li` (`data-state`) | `template-preview-list` | Where the template puts one song: a `path-route` without `path-from`, and for a path that is too long a `label` (`data-field="too-long"`) |
| `own-album-list` | `ul` (`aria-label`) | `section` `own-albums` | The own albums, one `own-album-item` each |
| `own-album-item` | `li` (`data-state`) | `own-album-list` | One own album: its `cover` (`data-kind="own-album"`, without picture the `icon` `own-album`) and `own-album-info` |
| `own-album-info` | `span` | `own-album-item` | `own-album-title`, the album artist as `label` (`data-field="album-artist"`) and `own-album-meta` |
| `own-album-title` | `a` | `own-album-info` | Name of the album; opens its editor |
| `own-album-meta` | `span` | `own-album-info` | Whether it was applied as `badge` (`draft`, `applied` or `changed`), the number of songs and the year as `label`s (`data-field` `songs`, `year`) |
| `own-album-choices` | `ul` (`aria-label`) | `dialog-body` of the `dialog` `add-to-own-album` | The own albums to add songs to, one `own-album-choice` each. In a `dialog` with `data-scroll="list"` it is the only part that scrolls |
| `own-album-choice` | `button` (`data-state`) | `own-album-choices` | One own album: its `cover`, the name and the number of songs as `label`s (`data-field` `title`, `songs`) |
| `cover-drop` | `div` (`data-state`, `aria-disabled`, `aria-busy`, focusable) | `detail-header` of `data-view="admin-own-album"` | The cover of an own album and where a picture is dropped or pasted: its `cover`, a `label` (`data-field="drop-hint"`), `view-actions` with the `button`s `choose-cover` and `remove-cover`, an `image-url`, while an address loads a `progress` and after a failed load an `alert` |
| `image-source` | `div` (`role="group"`, `data-state`, `aria-labelledby`, `aria-disabled`, `aria-busy`, focusable) | `avatar-editor`, `online-section` `upload` of the `dialog` `artist-picture`, the `dialog` `playlist-cover`, `section` `cover-source` | Where a new picture comes from: a file dropped onto it, a picture dragged from another browser tab (the server loads its address), picture data or an address pasted while it has the focus. Holds an optional preview (for example `cover-source`), the `icon` `image-drop`, a `label` (`data-field="drop-hint"`), `view-actions` with the `button` `choose-file` (and further buttons of its owner), an `image-url`, while an address loads a `progress` and after a failed load an `alert` |
| `image-url` | `div` | `image-source`, `cover-drop` | The address of a picture to load: the `field` `image-url` (`data-item`, type `url`) and the `button` `load-image` (icon slot `load-image`). The base sets them side by side |
| `cover-source` | `figure` (`data-state`) | `image-source` of the `section` `cover-source` | The picture chosen as the new picture of an album or song until it is set: a chosen file as `cover`, and a `label` that names the choice (a file, a release found online or the embedded cover to keep) |
| `cover-current-list` | `div` | `section` `cover-source` | The current picture: `cover-current` and, for a song whose own cover the picture of its album hides, `cover-own` |
| `cover-current` | `figure` (`data-shown`, `data-own` for songs) | `cover-current-list` | What the album or song shows now, as `cover` with a `label` as caption |
| `cover-own` | `figure` | `cover-current-list` | The own cover of a song (its picture file or the cover embedded in its file) while the picture of its album hides it, as `cover` with a `label` |
| `picture-search` | `div` (`role="group"`, `data-owner`, `data-state`, `aria-labelledby`, `aria-busy`) | `section` `cover-source` | The online picture search of an album or song: an `online-section-title`, the `form-note` `picture-search-privacy`, `view-actions` with the `button` `search-pictures`, while it searches a `progress`, an `alert` for an empty result or a failure (with the `link` `picture-search-settings` while the online search is off), and the releases found as `picture-candidate-list` |
| `picture-versions` | `section` (`data-state`, `aria-labelledby`, `aria-busy`) | the `section` `cover-source` of the editor of a song or album, the `online-section` `upload` of the `dialog` `artist-picture` | The pictures the admin replaced in the music folder (cover of the album or song, picture of the artist), shown only when there are some: `picture-versions-title`, the `form-note` `picture-versions-hint`, `alert`s for errors and results, the `picture-version-list` and, while more are kept, the `button` `more-picture-versions` |
| `picture-versions-title` | `h3` | `picture-versions` | Title of the replaced pictures |
| `picture-version-list` | `ul` | `picture-versions` | The replaced pictures, the newest first |
| `picture-version` | `li` (`data-state`, `aria-current`) | `picture-version-list` | One replaced picture: its preview as `cover` (the placeholder while it loads), `picture-version-info`, then the `button` `restore-picture` or, for the picture shown now, `picture-version-state` |
| `picture-version-info` | `span` | `picture-version` | `picture-version-date` and `picture-version-details` |
| `picture-version-date` | `span` | `picture-version-info` | Date and time at which the picture was replaced |
| `picture-version-details` | `span` | `picture-version-info` | File name and size of the picture |
| `picture-version-state` | `span` | `picture-version` | Says that this picture is shown now again |
| `lyrics-versions` | `section` (`data-state`, `aria-labelledby`, `aria-busy`) | the `form` of the lyrics on the page of a song (admins), after its `view-actions` | The lyrics the admin replaced (by choosing lyrics in the search, uploading own lyrics or restoring one, and lyrics the server stored itself because the folder of the song cannot be written, also by downloading them again), shown only when there are some: `lyrics-versions-title`, the `form-note` `lyrics-versions-hint`, `alert`s for errors and results, the `lyrics-version-list` and, while more are kept, the `button` `more-lyrics-versions` |
| `lyrics-versions-title` | `h3` | `lyrics-versions` | Title of the replaced lyrics |
| `lyrics-version-list` | `ul` | `lyrics-versions` | The replaced lyrics, the newest first |
| `lyrics-version` | `li` (`data-state`, `data-type`, `data-origin`, `aria-current`) | `lyrics-version-list` | One replaced version of the lyrics: `lyrics-version-info`, `lyrics-version-preview` (when it has lines with text), then the `button` `restore-lyrics` or, for the lyrics in use now, `lyrics-version-state`; `data-type` is `LineSynchronized`, `WordSynchronized` or `Static`; `data-origin` is `File` for a lyrics file of the music folder or `Database` for lyrics the server stored itself |
| `lyrics-version-info` | `span` | `lyrics-version` | `lyrics-version-date` and `lyrics-version-details` |
| `lyrics-version-date` | `span` | `lyrics-version-info` | Date and time at which the lyrics were replaced |
| `lyrics-version-details` | `span` | `lyrics-version-info` | File name (or, for `data-origin="Database"`, that the server stored them), size and how the lyrics follow the music |
| `lyrics-version-preview` | `blockquote` | `lyrics-version` | The first lines with text of the lyrics (at most three), without times, each a `lyrics-version-line` |
| `lyrics-version-line` | `span` | `lyrics-version-preview` | One line of the preview |
| `lyrics-version-state` | `span` | `lyrics-version` | Says that these lyrics are in use now again |
| `own-album-tracks` | `ol` (`aria-label`, `aria-disabled`) | `section` `own-album-tracks` | The songs of an own album in their order, one `own-album-track` each; the rows can be dragged by their `drag-handle` |
| `own-album-track` | `li` (`data-state`) | `own-album-tracks` | One song: `drag-handle`, `own-album-track-number`, `own-album-track-info` and `own-album-track-actions`; Alt with Arrow up or down moves it |
| `own-album-track-number` | `span` | `own-album-track` | Its position, the track number it gets |
| `own-album-track-info` | `span` | `own-album-track` | Title and artist with album as `label`s (`data-field` `title`, `context`) |
| `own-album-track-actions` | `span` (`role="group"`, `aria-label`) | `own-album-track` | The icon `button`s `move-up`, `move-down` and `remove` |
| `track-picker-list` | `ul` (`aria-label`, `aria-busy`) | `dialog-body` of the `dialog` `track-picker` | Songs found to add to an own album, one `track-picker-item` each. In a `dialog` with `data-scroll="list"` it is the only part that scrolls; the search field above it stays in sight |
| `track-picker-item` | `label` (`data-state`) | `track-picker-list` | One song: a `checkbox`, the title, the artist with album and, when it cannot be added, the reason as `label`s (`data-field` `title`, `context`, `reason`) |
| `button` | `button` | any | Generic button, see `data-variant` in [States](#states) |
| `icon` | `span` (`aria-hidden`) | any | Icon wrapper with the slot in `data-icon`, see [Icons](#icons) |
| `icon-glyph` | `span` | `icon` | Masked shape of the icon |
| `label` | `span` | any | Text of a button, entry or area |
| `indicator` | `span` (`aria-hidden`), in `tree` a `li` (`role="none"`, `aria-hidden`) | `tab`, `tabs`, `bottom-nav`, `admin-nav`, `tree`, `color-picker`, `segmented-control`, `file-choices`, `online-matches`, `artist-match-list`, `picture-candidate-list`, `group-grid` | In a `tab` the small arrow of the active tab (with the icon `tab-indicator`). As first child of a group with one active element an empty decorative layer that the base hides and lays over the active element, for themes that show it, for example as a line or a highlight that slides between the entries; see [Active element of a group](#active-element-of-a-group) |
| `slider` | `div` | `seek`, `volume`, `equalizer-band`, any | Slider with `slider-track` and `slider-thumb`; horizontal, or vertical (`data-orientation="vertical"`, from the bottom to the top) in the equalizer |
| `slider-track` | `div` | `slider` | Track of the slider |
| `slider-fill` | `div` | `slider-track` | Filled part of the track |
| `slider-thumb` | `div` (`role="slider"`) | `slider` | Knob, focusable |
| `field` | `label`, or `div` around a `color-picker`, a `segmented-control` or `artist-tokens` | `form`, any | Text field or selection with `label`, `input`, `select`, `color-picker`, `segmented-control` or `artist-tokens` (few fixed options, for example the ReplayGain mode, the role of a profile and the hardware acceleration), and optionally `field-hint` and `field-error`; with `data-variant="checkbox"` a `checkbox` before its `label` |
| `checkbox` | `input type="checkbox"` (`:checked`) | `field`, `review-select` | Checkbox of a field with `data-variant="checkbox"`; in `review-select` without a visible label, named by `aria-label` |
| `form` | `form` | `view`, `dialog-body` | Form with fields |
| `field-row` | `div` | `form` | Short fields side by side, for example year, track and disc number in the metadata editor |
| `form-note` | `p` | `form` | Note of a form, for example the file the metadata editor writes |
| `select` | `select` (`aria-invalid`) | `field` | Selection list |
| `field-hint` | `span` | `field` | Help text of the field |
| `field-error` | `span` | `field` | Error message of the field |
| `color-picker` | `div` (`role="radiogroup"`) | `field` | Selection of a color: an `indicator` and one `color-swatch` per color; tells the selected swatch with the runtime variables of an active element, see [Active element of a group](#active-element-of-a-group) |
| `color-swatch` | `button` (`role="radio"`, `aria-checked`) | `color-picker` | One color (`--wmp-swatch-color`) with a visually hidden `label` |
| `dialog` | `dialog` (`data-scroll`) | any | Modal dialog: `dialog-header`, `dialog-body` and optionally `dialog-footer`. The base centers it in the safe area of the screen, at least 1rem inside it and never wider or taller (`100dvh`). The dialog itself never scrolls, so its header and footer always stay in sight; `data-scroll` says what scrolls when its content is taller: `body` (the `dialog-body`) or `list` (only the long list in the body: `organize-items`, `playlist-choices`, `own-album-choices` or `track-picker-list`). With `list` the base keeps the parts around the list in sight; on screens lower than 36rem (a phone held sideways) the body scrolls as a whole instead and the list grows with its items, so there is never a scroll area inside another one. Such a list is padded by `--wmp-space-xs` (taken back by a negative margin), so focus rings at its edges are not cut off |
| `dialog-header` | `div` | `dialog` | Title bar of the dialog |
| `dialog-title` | `h2` | `dialog-header` | Title of the dialog |
| `btn-close` | `button` | `dialog-header`, `group-overview-header` | Closes the dialog |
| `dialog-body` | `div` | `dialog` | Content of the dialog, the containing block of its positioned parts. In a `dialog` with `data-scroll="list"` the base lays its parts out in a column with a gap |
| `dialog-footer` | `div` | `dialog` | Buttons of the dialog |
| `shortcut-overview` | `div` | `dialog-body` of the `dialog` `shortcuts` | Overview of the keyboard shortcuts (key ? or the entry `shortcuts` of the profile menu): one `shortcut-group` per group. The base lays the groups out side by side where two of them fit and in one column on a phone; the `dialog` `shortcuts` is 46rem wide |
| `shortcut-group` | `section` (`aria-labelledby`, `data-item`) | `shortcut-overview` | Shortcuts of one group (`data-item` `playback`, `volume`, `view` or `general`) with `shortcut-group-title` and `shortcut-list` |
| `shortcut-group-title` | `h3` | `shortcut-group` | Name of the group |
| `shortcut-list` | `dl` | `shortcut-group` | The shortcuts of the group |
| `shortcut-item` | `div` (`data-item`) | `shortcut-list` | One shortcut: `shortcut-description` and `shortcut-keys`; `data-item` is its id, for example `play-pause`, `seek-backward`, `seek-forward`, `video-seek-backward`, `video-seek-forward`, `previous`, `next`, `shuffle`, `repeat`, `volume-up`, `volume-down`, `mute`, `fullscreen`, `search` or `shortcuts` |
| `shortcut-description` | `dt` | `shortcut-item` | What the shortcut does |
| `shortcut-keys` | `dd` | `shortcut-item` | The key combinations of the shortcut, one `shortcut-combo` each |
| `shortcut-combo` | `kbd` | `shortcut-keys` | One key combination: its `shortcut-key`s with a `shortcut-key-separator` between them |
| `shortcut-key` | `kbd` (`data-key`) | `shortcut-combo` | One key, drawn as a key cap with `--wmp-key-color`, `--wmp-key-background`, `--wmp-key-border-color` and `--wmp-key-size`; `data-key` names it: `mod` (Ctrl, Command on Apple devices), `space`, `arrowleft`, `arrowright`, `arrowup`, `arrowdown` or the character, for example `m` or `?` |
| `shortcut-key-separator` | `span` (`aria-hidden`) | `shortcut-combo` | The + between two keys |
| `shortcut-hint` | `p` | `dialog-body` of the `dialog` `shortcuts` | Note below the overview: the shortcuts rest while a field has the focus or a dialog or menu is open |
| `context-menu` | `div` (`role="menu"`, `popover`) | any (the presets of the visualization: `stage`); a submenu (`data-kind="submenu"`) lies in its `context-menu` | Context menu, shown in the top layer. The app has one context menu for songs, albums, artists, playlists and smart playlists; it opens with a right click, a long press, `btn-item-menu` and the menu key or Shift+F10. `data-target` names what it belongs to (`song`, `album`, `artist`, `playlist`, `smart-playlist`). A song has the same menu wherever it is shown, with the same base entries in the same order and the entries of its place in a group of their own at the end; `data-place` names that place (see [Other attributes](#other-attributes)). The menu of the current song in the floating window of the mini player opens in that window An entry with a submenu (for example `rate`) opens a nested `context-menu` with `data-kind="submenu"` beside itself. Typing letters moves to the next entry whose label starts with them. A menu of choices that a button opens can also open above the button or as a sheet at the bottom of the screen (`data-placement`); it then scrolls when it is taller than its room |
| `menu-item` | `button` (`role="menuitem"`, or `role="menuitemradio"` with `aria-checked` in choices such as the sort options; with a submenu `aria-haspopup="menu"`, `aria-expanded` and `aria-controls`) | `context-menu` | Entry with `icon` and `label`; `data-group` names its group (see [Other attributes](#other-attributes)); disabled entries (`:disabled`) stay in the menu, greyed out. They can become enabled in place while the menu is open, when the state behind them changes (for example the entries of a playlist once a change is saved), so both looks need the same size |
| `menu-separator` | `hr` | `context-menu` | Separator between entries |
| `submenu-indicator` | `span` (`aria-hidden`) | `menu-item` with a submenu | Arrow at the end of the entry with the `icon` `submenu` |
| `btn-item-menu` | `button` (`aria-haspopup="menu"`, `data-variant="icon"`) | `tile-item` (after `tile`), `list-cell` with `data-column="favorite"` (after `btn-favorite`), `queue-item-actions`, `autoplay-item-actions`, `stage-actions`, `now-playing-actions` (after `rating`), `compact-player-panel` (before `btn-compact-close`), `own-album-track-actions`, `review-item` (after `review-info`), `file-selection-item` (after `file-selection-info`), `library-issue-item` (at its end), `wanted-match-actions`, `stats-table-cell` with `data-column="title"`, `recap-slide` (after `recap-figure-label`, the top song) and `recap-ranking-item` (at its end) | "More options": opens the context menu of the song, album, artist or playlist below itself, with the `icon` `item-menu` and a `label`. In lists it is no tab stop (the keyboard opens the menu of the row). On touch screens the base always shows it; where a pointer can hover, it shows it (`visibility`) only while its element is hovered, holds the focus or is selected, and keeps its room meanwhile, so nothing moves. In `now-playing-actions` the base shows it on touch screens only (the full-screen player of phones), so the transport bar of the desktop keeps its room for the controls; there the right click and the menu key on `now-playing-mini` open the menu. The base puts it in the upper corner of a `tile-item` on the surface of the menu |
| `alert` | `div` (`role="alert"` for errors, otherwise `role="status"`) | any | Message with `icon` and `label` |
| `recap-nav` | `nav` | `view` (recap pages) | Navigation between the recap (`recap`), the statistics (`statistics`) and the shared recaps (`shared-recaps`): an `indicator` and one `recap-nav-item` per page; tells themes the current page with the runtime variables of an active element, like `admin-nav` |
| `recap-nav-item` | `a` (`aria-current="page"` for the current page, `data-item`) | `recap-nav` | One page with `icon` and `label`; state `active` for the current page |
| `recap-period` | `div` | `view` `recap` and `statistics` | Choice of the period: the `segmented-control` `recap-period` and, for a custom period, a `field-row` `custom-period` with the date fields `from` and `to` |
| `recap-layout` | `div` | `view` `recap` and `shared-recap` | The story (`recap-stage`) and the `recap-panel`; the base puts the panel beside the story on the desktop and below it on a phone |
| `recap-stage` | `div` | `recap-layout` | Holds the `recap-story`, centered |
| `recap-panel` | `div` | `recap-layout` | The `section`s `recap-design` (the `field` with the `segmented-control` `recap-design`) and `recap-share` (`recap-export`, on the own recap also the `checkbox` `share-with-profiles`) |
| `recap-story` | `section` (`aria-roledescription="carousel"`, `tabindex="0"`, `data-recap-design`, `data-decoration`) | `recap-stage` | The recap as a story in the format 9:16 and a size container (`wavemp-recap`): `recap-backdrop`, `recap-progress`, `recap-slides` and `recap-controls`. States `playing`, `paused` and, while the statistics load, `loading` (then only with `recap-backdrop`). Its colors are the recap variables of its design, see [Recap and statistics](#recap-and-statistics); the arrow keys, the space bar, a tap (left third back, elsewhere on), a swipe and holding it (pauses) control it |
| `recap-backdrop` | `span` (`aria-hidden`) | `recap-story` | Decoration behind the content, after `data-decoration` of the story: `glow` (soft lights), `glass` (a pane of glass) or `bands` (diagonal bands) |
| `recap-progress` | `ol` (`aria-hidden`) | `recap-story` | One `recap-progress-segment` per section |
| `recap-progress-segment` | `li` | `recap-progress` | A section: states `done`, `active` and `upcoming`; the share of its time that has run is `--wmp-progress-value` (0 to 1) |
| `recap-progress-fill` | `span` | `recap-progress-segment` | The part of the segment that has run |
| `recap-slides` | `div` (`aria-live`) | `recap-story` | Area of the shown section; taps and swipes on it go back and on |
| `recap-slide` | `article` (`aria-roledescription="slide"`, `data-kind`) | `recap-slides` | One section: `recap-cover`, `recap-slide-title`, `recap-figure`, `recap-figure-label`, `recap-ranking`, `chart`, `recap-facts` and `recap-caption`, each only where the section has it. `data-kind` is `intro`, `listening-time`, `top-track`, `top-tracks`, `top-artists`, `top-albums`, `top-genres`, `timeline`, `hours`, `new-artists`, `summary` or `empty` (no plays). Without `prefers-reduced-motion: reduce` the base lets its parts rise into place one after the other and the bars of its `chart` grow |
| `recap-cover` | `div` | `recap-slide` (`top-track` and `summary`) | Large `cover` of the song or artist of the section |
| `recap-slide-title` | `h2` | `recap-slide` | Title of the section |
| `recap-figure` | `p` | `recap-slide` | The large number or name of the section, for example the minutes of music, the favorite hour or the title of the song number one |
| `recap-figure-label` | `p` | `recap-slide` | Line below the figure, for example "minutes of music" or the artist of the song |
| `recap-ranking` | `ol` | `recap-slide` | Up to five entries of a ranking |
| `recap-ranking-item` | `li` (`data-rank`, 1 to 5) | `recap-ranking` | An entry: `recap-rank`, a `cover`, `recap-ranking-info` and `recap-ranking-value` |
| `recap-rank` | `span` | `recap-ranking-item` | Place of the entry |
| `recap-ranking-info` | `span` | `recap-ranking-item` | `recap-ranking-title` and `recap-ranking-subtitle` |
| `recap-ranking-title` | `span` | `recap-ranking-info` | Name of the song, artist, album or genre |
| `recap-ranking-subtitle` | `span` | `recap-ranking-info` | Second line, for example the artist or the number of songs |
| `recap-ranking-value` | `span` | `recap-ranking-item` | Number of plays |
| `recap-facts` | `dl` | `recap-slide` (`listening-time`, `summary`) | Numbers of the section, one `recap-fact` each |
| `recap-fact` | `div` (`data-item`) | `recap-facts` | A number: `label` (`dt`) and `recap-fact-value` (`dd`); `data-item` is `plays`, `tracks`, `active-days`, `minutes`, `artists`, `top-artist`, `top-track` or `top-genre` |
| `recap-fact-value` | `dd` | `recap-fact` | The value |
| `recap-caption` | `p` | `recap-slide` | Sentence at the end of the section, for example the days of the period or the busiest day |
| `recap-controls` | `div` | `recap-story` | `btn-recap-previous`, `btn-recap-pause` and `btn-recap-next`; the base gives them the colors of the design, so they stay readable on the story |
| `btn-recap-previous` | `button` (`data-variant="icon"`) | `recap-controls` | Previous section, icon slot `recap-previous`; disabled on the first section |
| `btn-recap-pause` | `button` (`data-variant="icon"`) | `recap-controls` | Pauses and plays the story (states `playing` and `paused`, icon slots `pause` and `play`) |
| `btn-recap-next` | `button` (`data-variant="icon"`) | `recap-controls` | Next section, icon slot `recap-next`; disabled on the last section |
| `recap-export` | `div` (`aria-busy`) | `section` `recap-share` | Pictures and video of the recap: the `field` with the `segmented-control` `recap-picture-format` (`story`, `square`), `view-actions` with the `button`s `save-picture`, `save-video` and, while the video is recorded, `cancel-video`, a `progress` while the video is recorded or converted, the `form-note` `video-unsupported` and an `alert` |
| `recap-share-list` | `ul` | `section` `received` and `own` of `data-view="shared-recaps"` | Shared recaps, one `recap-share-item` each |
| `recap-share-item` | `li` (`data-item` with the id) | `recap-share-list` | A shared recap: state `received` (of another profile) or `own` |
| `recap-share-info` | `span` | `recap-share-item` | `recap-share-title` and `recap-share-meta` |
| `recap-share-title` | `a` | `recap-share-info` | Profile and period (received) or period (own); opens the recap |
| `recap-share-meta` | `span` | `recap-share-info` | Days of the recap and when it was shared, one `label` each |
| `recap-share-actions` | `span` | `recap-share-item` with the state `own` | The `button` `stop-sharing` |
| `chart` | `div` (`data-count`) | `section` `timeline` and `hours` of `data-view="statistics"`, `recap-slide` | Bar chart of one series; `data-count` is the number of bars. In a `recap-slide` it takes the colors of the design |
| `chart-bars` | `ol` (`aria-label`) | `chart` | The bars on a common baseline |
| `chart-bar` | `li` (`aria-label` with label and value; `tabindex="0"` on the statistics page) | `chart-bars` | A bar: `chart-bar-fill`, on the statistics page `chart-tooltip`, and `chart-bar-label`; its share of the highest bar is `--wmp-bar-value`; state `peak` for the highest |
| `chart-bar-fill` | `span` | `chart-bar` | The visible bar, `--wmp-bar-value` times the height of the chart |
| `chart-bar-label` | `span` | `chart-bar` | Label below the axis (day, month, year or hour); state `shown` for the labelled bars (about six per chart), otherwise `hidden` |
| `chart-tooltip` | `span` | `chart-bar` | Label and value of the bar; the base shows it while the bar is hovered or focused |
| `stats-table-scroll` | `div` | `section` of a ranking of `data-view="statistics"` | Scrolls a wide `stats-table` sideways |
| `stats-table` | `table` (`aria-labelledby`) | `stats-table-scroll` | A ranking of the statistics |
| `stats-table-row` | `tr` | `stats-table` | A row; state `header` for the row of the headings |
| `stats-table-heading` | `th` (`data-column`) | `stats-table-row` | Heading of a column; state `numeric` for numbers |
| `stats-table-cell` | `td` (`data-column`) | `stats-table-row` | A cell; state `numeric` for numbers; in the column `title` a `link` to the song, artist, album or genre |

The internal component overview (`/dev/components`) uses its own parts starting with `dev-`. They are not part of the theme API.

## States

### data-state

`data-state` holds space-separated tokens; check single tokens with `[data-state~='token']`.

| Part | Tokens |
|---|---|
| `transport` | `idle`, `playing` or `paused`; additionally `loading` while a song loads or waits for data, and `expanded` while the full-screen player is open (mobile). In the full-screen player additionally `view-switch` while `player-view-switch` is open, and while it is swiped down `dragging` (it follows the finger), `settling` (it snaps back) or `dismissing` (it leaves the screen and then closes). Additionally `remote` while another device of the profile plays and this one is its remote: the controls act on that device. Additionally `plain-audio` while this browser plays on the plain path: in the background (iPhone and iPad), or in the foreground while the system keeps the audio processing of the page interrupted (for example during a call or after the full screen of a video) or while the browser starts it late or its audio device failed. The equalizer, the crossfade and the visualization rest until the page is back in the foreground, after an interruption until the next tap, after a late start or a failed audio device until the audio processing runs |
| `player-media` | the shown view: `cover`, `video` or `visualization`; additionally `loading` while the chosen video loads |
| `player-view-switch` | `open` or `closed` |
| `marquee` | `fit` when the text fits its place; otherwise `overflow`, alone while it does not move (reduced motion: ellipsis), else with its phase: `waiting` (rests at its start), `scrolling` or `end` (rests at its end) |
| `transport-message` | `empty` without a notice, otherwise its kind: `unsupported` (the browser cannot play the song and the server cannot transcode it), `unavailable` (it could not be loaded) or `failed` (it failed to play) |
| `transport-time` | `empty` without a current song |
| `genre-chips` | `idle` until the theme shows it, `loading`, `ready`, `empty` (no genres) or `error` |
| `mood-chips` | `idle` until the theme shows it, `loading`, `ready`, `empty` (no moods, `hidden`) or `error` (`hidden`) |
| `radio`, `radio-personal` | The state of the personal radio: `idle`, `starting` (its first songs are being chosen), `playing`, `empty` (no songs for it) or `error` (it could not start) |
| `radio-stations` | `loading`, `ready` or `error` |
| `chip` in `radio-group` | The state of its radio, as `radio-personal` |
| `compact-player` | `idle`, `playing` or `paused`; additionally `loading` while a song loads or waits for data, and `video` while it shows the video of the song |
| `compact-player-media` | `video` while the video of the song is shown, otherwise `cover` |
| `compact-player-info` | `empty` while nothing plays |
| `compact-player-seek` | `disabled` while nothing plays |
| `compact-player-time` | `empty` without a current song |
| `btn-compact` | `on` while the mini player is open, otherwise `off` |
| `theme-preview` | `missing` while the preview picture of the theme cannot be loaded |
| `btn-play` | `idle`, `playing` or `paused` |
| `btn-shuffle` | `on` or `off` |
| `btn-repeat` | `off`, `all` or `one` |
| `btn-crossfade` | `on` or `off` |
| `btn-autoplay` | `on` or `off` |
| `btn-mute` | `muted` or `unmuted` |
| `btn-equalizer` | `on` or `off`: whether the equalizer of the profile is on |
| `sleep-timer` | `off`, `duration`, `end-of-track` or `end-of-queue`; additionally `fading` while the music fades out before the stop |
| `btn-sleep-timer` | `on` while a timer runs, otherwise `off` |
| `cast` | the technique `chromecast` or `airplay`; `available` or `insecure` (Chromecast without HTTPS); `disconnected`, `connecting` or `connected`; additionally `no-devices` while the browser finds no device, and `hint` while `cast-hint` is open |
| `btn-cast` | `disconnected`, `connecting` or `connected` |
| `cast-hint` | `open` or `closed` |
| `devices` | `local` or `remote` (this device controls the device of the profile that plays); `offline`, `connecting` or `connected` (the connection to the server); additionally `open` while `device-picker` is open |
| `btn-devices` | `local` or `remote` |
| `device-picker` | `open` or `closed` |
| `device-item` | `active` (the device that plays) with `playing`, `paused` or `idle`; `current` (this device); `allowed` or `blocked` (whether playback can move there); `online` or `offline` |
| `remote-control-toggle` | `on` or `off` |
| `known-device` | `current` (this device); `online` or `offline`; `renamed` (the profile gave it a name); `busy` while a change is saved |
| `device-themes` | `loading`, `ready` or `error` (the list cannot be loaded) |
| `device-theme-item` | `current` (this device); `busy` while its theme is reset |
| `equalizer` | `on` or `off` |
| `button` `power` of `equalizer-controls` | `on` or `off`: whether the equalizer of the profile is on |
| `seek` | `disabled` while nothing plays |
| `volume` | `muted` |
| `slider` | `disabled`, `dragging` |
| `app` | `sidebar-collapsed` while the `sidebar` is collapsed to its icons (desktop), so a theme can change other areas with it, for example hide the `label` of the `logo` in the `header` |
| `sidebar`, `sidebar-backdrop` | `open` or `closed` (drawer on mobile) |
| `sidebar` | additionally `collapsed` (desktop, only the icons) or `expanded` |
| `tab`, `bottom-nav-item`, `breadcrumb-item`, `tree-item` | `active` for the current page |
| `tree-item` | additionally `expanded` or `collapsed` for nodes with children |
| `list` | `placeholder` while the list shows placeholder content (component overview); `busy` while a change of a playlist is being saved (until the last one is done; its `drag-handle`s do not drag then and the base shows them with the progress cursor); `has-video` while one of its songs has a video: the base then lays out the `list-column` and the `list-cell`s `title` as a grid of two columns, `--wmp-list-badge-width` for the video `badge` and the rest for the `label`, so the titles of all rows stay in line; `ungrouped` while it is a plain list (view `view-list` of the [Layout options](#layout-options), or a sort order the server does not group, for example by length): one `list-group` without heading and details, and on the desktop no column for `list-group-info`; `no-group-info` while it has groups but none of them shows `list-group-info` (songs by title, genre or year): on the desktop no column for `list-group-info` either; `zoomed-out` while the `group-overview` of the list is open (see [Motion](#motion)) |
| `tile-groups` | `zoomed-out` while the `group-overview` of the tiles is open |
| `list-row` | `selected`; `has-video` for songs with a video, additionally `video-only` for songs with a video only (no audio); `playing` for the current song of the player; in the list of a playlist `wanted` for a song the library has no file of yet (it is not played and play and shuffle skip it), additionally `declined` when an admin marked it as "will not be added" |
| `list-subtitle` | `other-artist` when the list names no artist for the song otherwise: in a compilation, in a plain list (state `ungrouped` of `list`), in playlists and the other lists without groups, and for songs whose artist is not the artist of their album |
| `btn-favorite` | `on` for a favorite, otherwise `off` |
| `btn-dislike` | `on` for a song with the thumbs down, otherwise `off` |
| `rating` | `rated` or `unrated` |
| `rating-star` | `on` up to the rating, otherwise `off` |
| `now-playing-actions` | `empty` while nothing plays |
| `stage` | the shown view: `cover`, `video`, `visualization` or `lyrics` |
| `stage-view` | `active` for the shown view; `loading` for the video view while the video loads or moves to the position of the music (the base keeps it invisible but rendered); `failed` for the video view while its video cannot be played |
| `visualization` | `idle` (not shown yet), `loading` (the module loads), `waiting` (waits for the music), `running` (draws), `paused` (hidden, nothing is drawn), `unsupported` (the browser cannot show it) or `failed`; additionally `fullscreen` while it is shown in full screen |
| `visualization-controls` | `loading` until the presets of the module are loaded, then `ready`; additionally `has-color-schemes` while the module offers color schemes |
| `btn-preset-picker` | `open` while the list of presets is open, otherwise `closed` |
| `btn-color-scheme-picker` | `open` while the list of color schemes is open, otherwise `closed` |
| `btn-auto-change` | `on` while the preset changes automatically, otherwise `off` |
| `video-stage` | `fullscreen` while it is shown in full screen |
| `video-seek` | `active` while a series of jumps runs, otherwise `idle`; additionally `limit` while the series reaches the start or the end of the song |
| `video-diagnostics` | `stutter` while the video stutters, otherwise `smooth` |
| `video-ambient` | `off` (switched off by the profile), `waiting` (the video has no picture yet), `running` (draws the playing video), `paused` (keeps the last picture: the video is paused, the video view is hidden, the stage is out of the viewport or the page is in the background) or `static` (reduced motion: one color without animation) |
| `video-ambient-canvas` | `current` for the canvas with the newest picture, `previous` for the other one; none before the first picture of a video |
| `lyrics` | `synchronized` (the lyrics follow the music) or `static` |
| `lyrics-line`, `lyrics-word` | `past`, `active` or `upcoming` against the position of the music (synchronized lyrics only) |
| `queue-item` | `current` for the current song, `played` for the songs before it; additionally `autoplay` for songs autoplay added after the list |
| `queue-pane-header` | `empty` while nothing is current |
| `autoplay` | `loading` while the first songs are chosen, `ready` with songs (on a remote also with the waiting songs of the radio or autoplay of the device that plays), `empty` when no matching song is left, `remote` on a remote while the device that plays has not published waiting songs of its radio or autoplay yet |
| `autoplay-item` | `video-only` for songs that only have a music video |
| `placeholder-notice`, `cover` | `placeholder` |
| `now-playing-mini` | `empty` while nothing plays |
| `server-status` | `checking`, `healthy`, `degraded`, `unhealthy` or `unreachable` |
| `btn-review-inbox` | `pending` while songs are unreviewed, `empty` without (or before the number is loaded); additionally `active` on the pages of the review inbox |
| `search` | `empty` or `filled` |
| `context-menu` | `open` or `closed` |
| `badge` | the kind of hint, for example `has-video`, for songs with a video only additionally `video-only`; in `file-meta` `audio`, `video`, `image`, `lyrics`, `primary`, `lossless`, `writable` or `issue`, in a `file-choice` also `active` (the file the song uses), `best` (the file of the highest quality) and `missing`, in a `file-choice` of a merge `proposed` (the file WaveMP proposes to keep); in `merge-song` `stays` or `merged`; in the `file-meta` of `merge-file` also `keep`, `move` or `trash`; in the `file-meta` of `duplicate-info` `audio-and-video`, `same-kind`, `split` or `dismissed`; in `file-selection-info` the state `selected` or `missing` together with the category `audio` or `video`; in `user-meta` `admin` or `user`, `import-files` (the admin allowed the profile to import files), `built-in` and `pin` (the profile has a PIN; with `icon`, slot `has-pin`); in `scan-status` `idle`, `queued` or `running`; in `run-item`, `run-meta` and `job-meta` the status of the run: `queued`, `running`, `succeeded`, `failed`, `canceled` or `interrupted` (a job that has not run yet has no `badge`); in `transcode-meta` `audio` or `video`, and `slow` or `fast` for its speed (slower than real time or not); in `stat-value` (hardware acceleration) `detecting`, `active`, `unavailable`, `disabled` or `failed`; in `backup-meta` what created the export: `schedule`, `manual` or `migration`; in `trash-meta` why the file went into the trash: `deleted`, `merged`, `cleaned-up`, `replaced` or `unknown` (a file the trash found without a record, for example after a database was restored); in the `stat-value` of the `stat-item` `status` of `backup-status` the status of the last run like in `job-meta` (without a run there is no `stat-item` `status`); in `btn-review-inbox` `unreviewed`; in `review-meta` `reviewed`, `possible-match` (an `a` to the possible matches on the page of the wanted songs, with `icon`, slot `possible-match`), `song-segment-unsure` or `song-segment-mismatch` (with `icon`, slot `song-segment-notice`: the analysis is not sure where the song lies in its files, or its video does not match the audio file); in `library-issue-meta` the kind of problem (`unreadable-file`, `missing-tags`, `unknown-album`, `missing-cover`, `possible-duplicate`, `video-without-audio` and `audio-without-video`) and its severity `problem` or `hint`; in a `segment` of `issue-type` `count`, the severity of the kind (`problem`, `hint`, or `all` for the segment `all`) and `empty` without problems; in the `stat-value` of `library-check-status` `queued` or `running`; in `review-tags` `missing-tag`; in `theme-meta` `outdated` or `blocked`; in `import-counts` `in-library`, `wanted` and `possible-match`; in `wanted-meta` `declined` and `possible-match`; in `scrobble-meta` the state of the connection like in `scrobble-item`: `connected`, `not-connected`, `authorization-failed` or `unavailable`, in `media-import-meta` the status of an import (`uploading`, `queued`, `processing`, `imported`, `rejected` or `failed`) and `duplicate` for a possible duplicate; in `protected-file-meta` `protected` |
| `transcode-item` | `audio` or `video`; additionally `slow` while it runs slower than real time |
| `profile-select` | `loading`, `ready` or `error` (the profiles could not be loaded) |
| `pin-entry` | `busy` while the PIN is checked, `error` after a wrong PIN or during a lockout |
| `pin-pad` | `disabled` while the PIN is checked |
| `view` with `data-view="settings-pin"` | `loading`, `error`, `on` (the profile has a PIN), `off` (no PIN) or `managed` (the PIN comes from `ADMIN_PIN` and cannot be changed) |
| `avatar` | `image` while it shows a picture; no state while it shows the initials |
| `avatar-editor` | `preset` or `upload`: the checked kind of picture |
| `avatar-crop` | `dragging` while the picture is dragged |
| `profile-tile` | `built-in` for the built-in admin profile, additionally `secondary` as soon as other profiles exist; `current` for the profile of the current session; `protected` for a profile with a PIN |
| `alert` | `error`, `success` or `info` |
| `field` | `invalid` while the field has an error; a `field` with `artist-tokens` also `disabled` and `full` |
| `smart-rule` | `invalid` while a value of the rule has an error |
| `button` in `smart-templates` | `applied` for the template applied last |
| `user-item` | `built-in` for the built-in admin profile |
| `source-item` | `active` or `inactive` (scanned and watched or not), plus `unavailable` while the folder is missing, `watched` while the file watcher follows it and `media-path` while it comes from `MEDIA_PATH`; the same tokens mark the `badge`s in `source-meta` |
| `admin-nav-item` | `active` for the current page |
| `scan-status`, `job-item`, `backup-status` | `idle`, `queued` or `running` |
| `backup-item` | `busy` while the export is deleted |
| `trash-status` | `empty` without files in the trash, otherwise `filled` |
| `trash-item` | `busy` while the file is restored or deleted |
| `media-import-drop` | `idle`, `dragging` while files are dragged over it, `busy` while uploads run |
| `media-import-item` | The status of the import like its `badge`: `uploading`, `queued`, `processing`, `imported`, `rejected` or `failed`; additionally `stopped` when its upload stopped in this browser and `busy` while it is removed |
| `theme-item` | `busy` while the theme is replaced or deleted; `outdated` while it no longer passes the checks of the server, `blocked` while it breaks one of their security rules (see [Checks after an update](#checks-after-an-update)) |
| `theme-problems` | `outdated` or `blocked`, like its `theme-item` |
| `scrobble-item` | `connected`, `not-connected`, `authorization-failed` (the service no longer accepts the access) or `unavailable` (Last.fm without API account on the server); additionally `busy` while the service is connected, tested or disconnected |
| `service-item` | `not-set` (no keys), `not-tested` (keys saved but not tested since), `working` (the service accepted the keys at the last test) or `failed`, then additionally why: `rejected` (the service refused the keys), `unavailable` (the service could not be reached) or `unreadable` (the stored keys cannot be decrypted any more); additionally `busy` while the keys are saved, tested or removed. The `badge` in `service-meta` and the `form-note` `state-hint` carry the same tokens without `busy` |
| `streaming-connection` | `spotify`: `not-configured` (no Spotify app), `not-connected`, `connected` or `authorization-failed` (Spotify no longer accepts the connection), additionally `busy` while it is connected, tested or disconnected; `apple-music`: `available` or `unavailable` (no MusicKit key on the server). The `badge` carries the same tokens without `busy` |
| `streaming-panel` | `spotify`: like `streaming-connection`; `apple-music`: `loading`, `unavailable` (MusicKit could not be loaded), `signed-out` or `signed-in` |
| `streaming-remote` | The playback at the service: `playing`, `paused` or `idle` (nothing plays) |
| `streaming-item` | `current` for the song that plays at the service, `unavailable` for a song the service cannot play (also `aria-disabled="true"`) |
| `view` with `data-view="streaming"` | `idle`, `loading`, `ready` or `error` (the streaming services of the profile could not be loaded) |
| `view` with `data-view="settings-streaming-spotify"` | `connecting` while the answer of Spotify is handed to the server, `failed` if that did not work |
| `guide-value` | `copied` after the value was copied, `failed` when the browser did not allow copying |
| `view` with `data-view="settings-scrobbling-lastfm"` | `connecting` while the token of Last.fm is handed to the server, `failed` if that did not work |
| `run-item` | `queued`, `running`, `succeeded`, `failed`, `canceled` or `interrupted` |
| `progress` | `indeterminate` while the share done is unknown |
| `load-more` | `loading` while the next page loads |
| `load-previous` | `loading` while the previous page loads |
| `group-overview` | `loading` while the groups of the list are loaded (the `group-grid` holds only its `indicator`), `ready` with the groups, `error` when they could not be loaded (an `empty-state` with a button to try again takes the place of the grid) |
| `group-tile` | `current` for the group the overview was opened from: the group of the clicked heading, or the group at the top of the content area |
| `letter` | `current` for the initial letter of the current group |
| `file-item` | `audio`, `video`, `image` or `lyrics`; additionally `primary` for the file the song plays |
| `deletion-file` | `audio`, `video`, `image` or `lyrics`: the kind of the file |
| `dialog` `merge-tracks` | `audio-and-video` when an audio file and a video become one song, `same-kind` for duplicates of the same kind, `loading` while the server is asked |
| `merge-song` | `stays` for the song that stays, `merged` for the songs merged into it |
| `merge-file` | `keep` (the file stays where it is), `move` (it gets the name of the song that stays) or `trash` (it goes into the trash); `data-kind` is `audio`, `video`, `image` or `lyrics` |
| `dialog` `split-track` | `loading`, `ready`, `invalid` (the choice or the name cannot be split, the reason in an `alert` or at the `field`) or `error` |
| `split-file` | `moves` for a chosen file, `stays` for the others; `data-kind` is `audio`, `video`, `image` or `lyrics` |
| `duplicate-item` | for a duplicate the kind of merge, `audio-and-video` or `same-kind`; for a marked song why, `split` or `dismissed`; additionally `busy` while it is marked or unmarked |
| `dialog` `delete-track` | `deletes-song` when the song leaves the library (deleted as a whole, or the files would leave it without an audio and a video file), `keeps-song` when only the files go |
| `file-selection-item` | `selected` if a category uses a file the admin selected, `missing` if a selected file is gone, `choices` if a category has more than one file |
| `file-choice` | `checked` for the selected option, `active` for the file the song uses, `best` for the file of the highest quality, `missing` for a selected file that is gone; in the `dialog` `merge-tracks` `proposed` for the file WaveMP proposes to keep (the checked option has `aria-checked="true"`) |
| `online-search` | `loading`, `ready`, `applying`, `applied`, `disabled` (the online search is switched off), `unavailable` (MusicBrainz cannot be reached), `notFound` or `error`; in the search of lyrics also `rateLimited` (LRCLIB refuses requests for a while), `disabled` meaning the download of lyrics is switched off |
| `online-match` | `selected` for the selected match |
| `artist-picture-editor` | `upload` or `online`: the checked source in `artist-picture-mode` |
| `picture-source` | `active` (the picture viewers see), `available` (stored or possible, but hidden by a source before it) or `missing` |
| `artist-alias-editor` | `loading`, `ready` or `error` (the aliases), `add`, `remove` or `import` while a change runs |
| `artist-match` | `selected` for the chosen artist, additionally `remembered` for the artist chosen in an earlier lookup |
| `picture-candidate` | `selected` for the chosen picture; in `picture-search` also `loading` while its preview loads, `missing` for a release without a front cover and `error` when its preview could not be loaded |
| `online-section` in `artist-picture-editor` | `matches` and `candidates`: `loading`, `ready`, `unavailable` (the services cannot be reached), `rateLimited` (a service limits the requests for a while) or `error`; `matches` also `disabled` (the lookup is switched off); `crop`: `loading`, `ready`, `unavailable` (the service of the picture cannot be reached), `rateLimited` (it limits the requests for a while), `noPicture` (it has no usable picture any more) or `error` (the preview cannot be shown) |
| `online-compare-row` | for a field `missing` (the song or album has no value, the match has one), `different`, `same` or `unknown` (the match knows no value); for the cover `none`, `loading`, `ready`, `missing` (the release has no cover) or `error` |
| `review-item` | `unreviewed` or `reviewed` (reviewed since the list was loaded); additionally `selected` for a song selected for the bulk actions, `edited` for a song the editor of several songs wrote since the list was loaded (its `review-meta` then holds the `badge` `edited`), `missing-tags` if its file lacks tags and `possible-match` if it may be a wanted song of a playlist (its `review-meta` then holds the `badge` `possible-match` as a link to the wanted songs) |
| `wanted-mark` | `wanted`, or `declined` when an admin marked the song as "will not be added" |
| `playlist-import` | `choose`, `reading` (the server reads the file), `preview`, `importing` or `done` |
| `import-source` | `idle`, `dragging` while a file is dragged over it, `reading` while the server reads the file |
| `import-playlist` | `included` or `excluded` (not chosen for the import) |
| `import-song` | `in-library` (the library has the song) or `wanted` (it becomes a wanted song), additionally `possible-match` when the library may have it under other tags |
| `wanted-item` | `wanted` or `declined` ("will not be added"); additionally `possible-match` with possible matches and `busy` while a change of the song runs |
| `wanted-compare-row` | `same`, `different` or `unknown` (one side has no value); names are compared without case, accents and punctuation, durations with a tolerance of 3 seconds |
| `organize-availability` | `loading`, `error`, `available`, or why nothing can be organized: `read-only` (the media folder cannot be written), `missing`, `inactive`, `busy` (files are being moved) or `unavailable` (no media folder) |
| `organize-progress` | the status of the operation: `planning`, `queued` or `running`; additionally `stopping` after Stop was pressed |
| `organize-entry` | the status of the operation: `planning`, `previewed`, `queued`, `running`, `completed`, `stopped` (an item failed), `canceled`, `failed`, `interrupted` or `expired`; additionally `undone` once it was undone |
| `organize-summary` | `clean` or `conflicts`; additionally `warnings` |
| `organize-item` | the status of the item: `pending`, `conflict`, `running`, `done`, `skipped`, `failed` or `rolled-back`; additionally `conflict` for an item with a conflict and `warning` for an item with warnings |
| `path-route` | `move`, `create` (no old path, e.g. a cover written from the server or a template preview), `remove` (no new path: an undo removes a file the operation wrote) or `unchanged` |
| `path-segment` | `same` (the folder or name stays), `changed` (it differs from the other path at the same depth) or `new` (a folder deeper than the old path, or every segment without an old path) |
| `template-field` | the checked preset: `folders`, `flat` or `custom` |
| `template-preview` | `tracks` (songs of the library) or `samples` (example songs, the library has none) |
| `template-preview-item` | `track` or `sample`; additionally `too-long` |
| `own-album-item` | `draft` (never applied), `applied` or `changed` (changed since it was applied) |
| `own-album-choice` | `busy` while the songs are added to it |
| `cover-drop` | `empty` or `filled`; additionally `dragging` while a file or picture is dragged over it and `loading` while the picture of an address loads |
| `image-source` | `idle`, `dragging` while a file or picture is dragged over it, `loading` while the picture of an address loads |
| `cover-source` | `chosen-file`, `chosen-release` or `chosen-embedded` |
| `picture-search` | `idle`, `loading`, `ready`, `empty`, `disabled` (the online search is off), `unavailable`, `rate-limited`, `not-found` or `error` |
| `picture-versions` | `idle`, `loading`, `ready` or `error` (the list cannot be loaded) |
| `picture-version` | `kept`, `current` (shown now again) or `restoring` while it is restored |
| `lyrics-versions` | `idle`, `loading`, `ready` or `error` (the list cannot be loaded) |
| `lyrics-version` | `kept`, `current` (in use now again) or `restoring` while it is restored |
| `own-album-track` | `no-audio` for a song without audio file |
| `track-picker-item` | `selected` or `disabled` (no audio file, or already in the album) |
| `review-select` | `disabled` while its checkbox is disabled (the song is reviewed) |
| `review-bulk` | `selected` while songs are selected, otherwise `empty` |
| `review-list` | `selecting` in the selection mode |
| `review-workspace` | `editing` while the editor of several songs is open, otherwise `browsing` |
| `review-batch-track` | `editable` or `not-editable` (no audio file or not writable); additionally `changed` or `unchanged` (whether saving would change the song) |
| `review-batch-summary` | `changes` while saving would change songs, otherwise `empty` |
| `empty-state` in `data-view="admin-review-track"` | `finished` when no unreviewed song follows in the list |
| `playlist-cover` | `rotating` while its tiles change: it has more than four song covers, is in view and the page is shown |
| `playlist-cover-tile` | `changing` while a new song cover enters the tile |
| `playlist-cover-slide` | `active` for the song cover that is shown, `loading` for a new one whose picture loads (invisible), `entering` while the new one slides or fades in |
| `song-segment`, `song-segment-status` | `pending` (not analyzed yet), `corrected` (an admin set start or end), `whole-file` (the whole file is the song), `sure`, `unsure` (the analysis is not sure; also shown in the review inbox), `mismatch` (the video does not match the audio file), `no-sound` (the file has no sound) or `failed` |
| `playlist-choice` | `busy` while the songs are being added to this playlist |

### Active element of a group

Every group in which one entry is the active one gives the theme the same means to highlight it, also with an animation in CSS only:

| Group | Active entry |
|---|---|
| `tabs`, `bottom-nav` | `tab` or `bottom-nav-item` of the current page |
| `admin-nav` | `admin-nav-item` of the current page |
| `tree` | `tree-item` of the current page (among the visible items) |
| `color-picker` | selected `color-swatch` |
| `avatar-presets` | chosen `avatar-preset` |
| `segmented-control` | checked `segment` |
| `theme-picker` | checked `theme-option` |
| `file-choices` | checked `file-choice` |
| `online-matches` | selected `online-match` |
| `artist-match-list` | chosen `artist-match` |
| `picture-candidate-list` | chosen `picture-candidate` |
| `device-list` | `device-item` of the device that plays |
| `group-grid` | current `group-tile` (`aria-current="true"` and `data-state="current"`) |

- The state is an attribute of the entry: `aria-current="page"` and `data-state="active"`, or `aria-checked="true"` (in `group-grid` `aria-current="true"` and `data-state="current"`).
- The group has an `indicator` as its first child: empty, `aria-hidden`, hidden by the base (`display: none`) and laid over the active entry (`position: absolute` in the group, `left: var(--wmp-indicator-x)`, `top: var(--wmp-indicator-y)`, `inline-size: var(--wmp-indicator-width)`, `block-size: var(--wmp-indicator-height)`; in a `segmented-control` the whole height). A theme shows it and decides its shape, for example a line below the entry or a sliding pane of glass behind it. The group is a containing block (`position: relative`).
- The group carries the runtime variables `--wmp-item-count`, `--wmp-active-index`, `--wmp-indicator-x`, `--wmp-indicator-y`, `--wmp-indicator-width` and `--wmp-indicator-height` (see [Runtime variables](#runtime-variables)). The app measures the box again when the active entry changes and when the group or its entries change their size. Without an active entry (`--wmp-active-index: -1`) the box has no size.
- Two things follow from the measuring, and all shipped themes handle them in CSS only. An indicator without an active entry is a box without size, so it should paint nothing outside its box: no outer `box-shadow`, `outline` or `border` (a glow can be a `filter: drop-shadow()`, which follows painted content and draws nothing for an empty box). And the variables are set for the first time after the page is drawn and again after it is rebuilt, so an indicator with an unconditional `transition` slides in from the corner of the group. Let it move only while the person works with the group (`:hover`, `:focus-within`, `:active`), as the base does with the durations of [Motion](#motion) and as in the example below; a click or an arrow key still animates it, and the screenshots of the regression stay stable.
- Some groups wrap their entries onto further rows when they do not fit side by side, for example `admin-nav` and `recap-nav` on a phone, `color-picker` and `avatar-presets`. Place the `indicator` with `--wmp-indicator-y` and `--wmp-indicator-height`, not against an edge of the group: a line at the foot of the active entry is `inset-block-start: calc(var(--wmp-indicator-y) + var(--wmp-indicator-height) - <thickness>)`. A line at the foot of the whole group (`inset-block-end: 0`) lies below the last row and therefore under another entry whenever the active one is on an earlier row.
- `rating` carries `--wmp-item-count` and `--wmp-active-index` only, `playlist-cover` only `--wmp-item-count` (the number of its song covers).

Example of a line that slides below the active entry, also from row to row in a group that wraps:

```css
[data-part='admin-nav'] > [data-part='indicator'] {
    display: block;
    inset-block-start: calc(var(--wmp-indicator-y) + var(--wmp-indicator-height) - 3px);
    block-size: 3px;
    border-radius: 3px;
    background: linear-gradient(90deg, #8fd2ff, #ffffff);
}

[data-part='admin-nav']:is(:hover, :focus-within, :active) > [data-part='indicator'] {
    transition:
        left var(--wmp-motion-duration-slow) var(--wmp-motion-easing-standard),
        top var(--wmp-motion-duration-slow) var(--wmp-motion-easing-standard),
        inline-size var(--wmp-motion-duration-slow) var(--wmp-motion-easing-standard);
}
```

### ARIA attributes and native states

| Attribute or state | Parts |
|---|---|
| `aria-current="page"` | `tab`, `bottom-nav-item`, `breadcrumb-link`, `tree-item`, `admin-nav-item` |
| `aria-current="true"` | `profile-tile` of the current profile, `queue-item` of the current song, `picture-source` viewers see, `group-tile` of the current group |
| `aria-busy="true"` | `profile-select` while a profile is being selected; `autoplay` while its songs are chosen; `view` while its content loads; `load-more` while the next page loads; `load-previous` while the previous page loads; `group-overview` while the groups load |
| `aria-expanded` | `tree-item`, `btn-menu`, `btn-devices`, `btn-sidebar-toggle`, `btn-profile`, `btn-sleep-timer`, `btn-preset-picker`, `btn-color-scheme-picker`, `now-playing-mini` (mobile: the full-screen player on the bar, `player-view-switch` in the full-screen player), `btn-cast` (without HTTPS), `menu-item` with a submenu (`true` while it is open), `btn-group-jump` (`true` while its `group-overview` is open) |
| `aria-invalid="true"` | `input`, `select` and `segmented-control` of a field with an error |
| `aria-haspopup="dialog"` | `btn-group-jump`, `btn-devices` |
| `aria-checked` | `color-swatch`, `segment`, `device-item` (the device that plays), `remote-control-toggle` (`role="switch"`); `menu-item` with `role="menuitemradio"`, for example the chosen sort key and direction |
| `aria-selected` | `list-row`; lists of songs allow several selected rows (`aria-multiselectable="true"` on `list`): Ctrl or Cmd with a click adds or removes a row, Shift with a click or an arrow key selects a range, Ctrl+A selects all; every selected row also has the state `selected` and the context menu applies to all of them |
| `aria-pressed` | `btn-shuffle`, `btn-repeat`, `btn-crossfade`, `btn-autoplay`, `btn-auto-change`, `btn-mute`, `btn-favorite`, `btn-dislike`, `rating-star`, `btn-sleep-timer`, the `button` `power` of `equalizer-controls` and other toggle buttons |
| `aria-disabled="true"` | `tree-item`, `slider-thumb`, `device-item` of a device that does not allow remote control (it stays focusable), `btn-cast` without HTTPS (it stays focusable to show `cast-hint`); `segmented-control` and its `segment`s while the whole group is disabled, for example the ReplayGain mode while casting (the segments stay focusable; a single option that cannot be chosen is a disabled `button` instead) |
| `aria-valuemin`, `aria-valuemax`, `aria-valuenow`, `aria-valuetext` | `slider-thumb`, `progress` (`aria-valuenow` from 0 to 100, missing while indeterminate), `meter` (`aria-valuenow` from 0 to 100) |
| `:disabled` | buttons and inputs |
| `:checked` | `checkbox` |
| `[open]` | `dialog`, `disclosure`, `group-overview` |
| `:popover-open` | `context-menu`, `device-picker` |

The base links states to graphics: buttons use the variables `--wmp-image-<variant>-button`, `-hover`, `-active` and `-disabled` for `:hover`, `:active` and `[aria-pressed='true']`, and `:disabled`. A theme can therefore change all button states by setting variables only.

### Other attributes

| Attribute | Parts | Values |
|---|---|---|
| `data-variant` | `button` and all `btn-*` parts | `default`, `primary`, `icon`, `round` |
| `data-variant` | `field` | `checkbox`, `multiline` (a `field` with a `textarea`) |
| `data-variant` | `input` | `multiline` (a `textarea`) |
| `data-icon` | `icon` | Icon slot, see [Icons](#icons) |
| `data-scroll` | `dialog` | What scrolls when the content is taller than the dialog: `body` (the `dialog-body`) or `list` (only the long list in it), see `dialog` |
| `data-target` | `context-menu` | What the menu belongs to: `song`, `album`, `artist`, `playlist` or `smart-playlist`; missing on other menus (for example the sort options) |
| `data-place` | `context-menu` | Where the menu of a song opened: `list` (a list of songs: the library, an album, artist, genre or mood, search, favorites, recently played, a smart playlist), `tile` (a tile, for example a row of the home page), `playlist` (the page of a playlist of the profile), `queue`, `autoplay` (autoplay and a radio), `now-playing`, `transport` (the transport bar, and on phones the mini player and the full-screen player), `compact-player` (the mini player of the desktop), `recap`, `statistics`, `own-album`, `library-check`, `review`, `wanted` (a possible match of a wanted song) or `files` (the file selection); missing for other targets |
| `data-group` | `menu-item` (top level) | Group of the entry; a `menu-separator` lies between two groups. In the menu of a song `lead` (`play`), `queue`, `add`, `go`, `opinion`, `radio` and `admin` (the base entries), then the group of the place: `queue-entry`, `autoplay`, `playlist`, `own-album`, `now-playing-view` (the views) and `now-playing` (`fullscreen`, `edit-song-segments`) |
| `data-mode` | `autoplay` | `autoplay`, or `radio` while a radio plays |
| `data-station` | `autoplay` | Kind of the playing radio: `personal`, `genre`, `mood`, `artist`, `album` or `track`; missing for autoplay |
| `data-kind` | `radio-group` | `genre`, `mood` or `artist` |
| `data-theme` | root element | Id of the shown theme, for example `midnight` or `clear-glass` |
| `data-theme-variant` | root element | Shown variant of the theme: `light` or `dark` (see [Variants](#variants)) |
| `data-full-player` | root element | `open` while the full-screen player is open (below 64rem the status bar then continues the top of the player, see [Status bar and header](#status-bar-and-header)); missing otherwise |
| `data-variants` | `theme-option` | Variants of the theme, separated by spaces: `light`, `dark` or `light dark` |
| `data-kind` | `theme-preview` | Variant the preview shows: `light` or `dark` |
| `data-kind` | `song-segment` | The file: `audio` or `video` |
| `data-kind` | `list-group` | What the songs of a group of a library list have in common, after its sort order: `album`, `artist` (songs of one artist; also the songs without album of an artist in the order by album), `genre`, `year`, `letter` (the first letter or digit of the title, or `#`) or `unknown` (songs without album, artist, genre or year); missing in the groups of other lists, for example the discs of an album page |
| `data-kind` | `tile-group` | What the tiles of the group have in common: `artist` (album artist), `letter` (the first letter or digit of the name, or `#`), `year` or `unknown` (albums without album artist or year) |
| `data-kind` | `group-tile` | What the group of the tile is: `album` (songs of one album, with its cover and artist), `artist` (albums of one album artist, songs of one artist), `genre` (songs of one genre), `letter` (a letter, a digit or `#`), `year` (albums or songs of one year), `disc` (a disc of an album) or `unknown` (songs without album and artist, artist, genre or year; albums without album artist or year) |
| `data-item` | `letter` | The letter of the groups as the server gives it: the first letter or digit of the sort key in capitals (for example `A`, `Ö` folded to `O`, `7`, `Ж`), or `#` for names without any letter or digit |
| `data-position` | `list-group`, `tile-group` | Position of the first entry of the group in the whole list, counted from 0, also while only a part of a long list is loaded |
| `data-item` | `theme-option` | Id of the theme |
| `data-field` | `field` (appearance in the settings) | `theme-scope` (the `segmented-control` `theme-scope` with the `segment`s `profile`, "All devices", and `device`, "This device": whether the `theme-picker` and `theme-appearance` change the theme of the profile or only the theme of this device), `theme` (the `theme-picker`), `theme-appearance` (the `segmented-control` `theme-appearance` with the `segment`s `system`, `light` and `dark`; disabled for themes with one variant); the `section` around them has `data-item="appearance"` |
| `data-orientation` | `slider` | `horizontal`, `vertical`; also as `aria-orientation` on `slider-thumb` |
| `data-orientation` | `video-stage` | Orientation of the picture of the video as it is shown (rotation applied): `landscape`, `portrait` or `square`; missing while the video has not loaded its size |
| `data-view` | `view` | `library`, `library-search`, `library-album`, `library-artist`, `library-genre`, `library-mood`, `library-year`, `library-track`, `home`, `now-playing`, `playlists`, `playlist`, `recently-played`, `smart-playlist`, `smart-playlist-edit` (state `create` or `edit`), `settings`, `equalizer`, `settings-pin`, `settings-scrobbling-lastfm`, `settings-streaming-spotify`, `streaming`, `admin-library`, `admin-jobs`, `admin-cache`, `admin-services` (states `loading`, `ready`, `error`), `admin-transcoding`, `admin-backups`, `admin-trash`, `admin-import-folder`, `media-import`, `admin-themes`, `admin-users`, `admin-files`, `admin-track-files`, `admin-organize`, `admin-own-album` (state `create` or `edit`), `admin-review`, `admin-review-track`, `admin-wanted`, `admin-checks`, `recap`, `statistics`, `shared-recaps`, `shared-recap`, `not-found`; the recap pages also carry the state of their statistics (`idle`, `loading`, `ready`, `error`, `invalid`; on `shared-recap` `loading`, `ready`, `not-found`, `error`) |
| `data-kind` | `tile` | `album`, `artist`, `track`, `genre`, `year`, `playlist`, `smart-playlist`, `recently-played` |
| `data-kind` | `cover` | `artist` for the picture of an artist (its own picture or the icon), see `cover` |
| `data-source` | `picture-source` | `local` (picture `artist.jpg` in the artist folder), `uploaded` or `online` (both only where the media folder cannot be written) |
| `data-source` | `alias` | `admin` (added by an admin) or `musicbrainz` (taken from MusicBrainz) |
| `data-source` | `transport`, `streaming-source`, `streaming-notice`, `view` `streaming` | The streaming service the element shows: `spotify` or `apple-music`. A `transport` with `data-source` (and the state `streaming`) is the bar of a streaming service; it takes the place of the bar of the own player, which stays in the page with `hidden` while a service is shown |
| `data-kind` | `streaming-item` | `playlist`, `album` or `track` |
| `data-provider` | `artist-credit`, `picture-candidate` | Service of the picture: `Wikimedia` or `FanartTv`; `cover-art-archive` for the releases of `picture-search` |
| `data-kind` | `smart-rule` | Kind of the field of the rule: `text` (artist, album, genre), `number` (year, rating, play count), `duration`, `days` (last played, date added) or `flag` (favorite, audio file, music video) |
| `data-reference` | `smart-rule`, `smart-summary-rule` | Rules with "is" or "is not" of artist, album or genre: `linked` (the rule names the entry by id and follows a new spelling of its name) or `unlinked` (no single entry of the library has the name, so the rule compares the name as text); missing for other rules and, in the editor, for rules whose field or text changed before saving |
| `data-values` | `smart-rule`, `smart-rule-values` | Values the condition of the rule needs: `text`, `number`, `range` (from and to) or `none` |
| `data-values` | `field` of the editor of several songs | `different` while the selected songs have different values for the field; the field is then empty with the placeholder "Different values" and stays as it is in each song unless it is changed |
| `data-changed` | `field` of the editor of several songs | `true` once the admin changed the field (or turned on "Number in selection order"); only these fields are written |
| `data-item` | `section`, `form-note` and `button` of the editor of several songs | The `section`s `review-batch` (the editor, in `review-workspace`) and `batch-cover` (an `image-source` for a cover of all selected songs); the `form-note`s `batch-count` and `batch-hint`; the `section-title` `batch-tracks`; the `button`s `discard-cover`, `close-batch`, `discard-batch`, `save-batch` and `save-batch-and-next`; in `review-bulk` the `button`s `selection-mode` and `edit-selected`; the `menu-item` `edit-together` in the menu of several selected songs of the review inbox. The `field`s are `artist`, `album`, `album-artist`, `year`, `disc`, `number` (checkbox "Number in selection order"), `genre` and `mood` |
| `data-kind` | `form` | `smart-playlist` for the editor of a smart playlist; the base widens it to 56rem |
| `data-field` | `field` (editor of a smart playlist) | `name`, `sort`, `direction` (segmented control), `limited` (checkbox) and `limit`; per rule `rule-field`, `rule-operator`, `rule-text`, `rule-number` and `rule-number-to` |
| `data-item` | `section`, `segmented-control` and `button` of the editor of a smart playlist | The `section`s `templates`, `rules` and `order`; the `segmented-control`s `match` (`segment`s `All`, `Any`) and `direction` (`Asc`, `Desc`); the `button`s of `smart-templates`, `remove-rule` in `smart-rule`, `add-rule`, `cancel` and `save` in `view-actions` |
| `data-kind` | `stage-view` | `cover`, `video`, `visualization`, `lyrics` |
| `data-kind` | `compact-player` | `window` (the floating window) or `inline` (in the window of the app) |
| `data-placement` | `device-picker` | `above` (above `btn-devices`), `below` (below it, when the room above is too small) or `sheet` (phones) |
| `data-kind` | `device-hint` | `remote-control`, `apple`, `offline` or `replaced`, see `device-hint` |
| `data-item` | `section`, `form`, `button` and `dialog` of the devices (settings) | The `section` `devices`, the `form` `rename-device` of every `known-device`, the `button`s `forget-device` and `confirm-forget-device`, the `dialog` `forget-device`; in the `section` `appearance` the `button` `reset-device-theme` of every `device-theme-item` |
| `data-item` | `section` of the settings and `button` of the `video-diagnostics` | The `section` `developer` with the settings of the device for developers; the `button` `copy-video-diagnostics` (states `copied` and `failed` after copying) |
| `data-field` | `field` (devices in the settings) | `device-name` |
| `data-kind` | `context-menu` | `submenu` for the submenu of an entry, `visualization-presets` for the presets of the visualization, `visualization-color-schemes` for its color schemes |
| `data-placement` | `context-menu` | Where it opens: `point` (a context menu at the pointer or the element, the default), `above` (a menu of choices above the button that opens it, at least as wide as the button, at most as tall as the room above it and `--wmp-menu-list-max-height`) or `sheet` (on phones a sheet along the bottom edge of the screen, at most `--wmp-sheet-max-height` tall, over a `::backdrop` in `--wmp-backdrop-color`) |
| `data-words` | `lyrics` | `true` for synchronized lyrics with word timestamps |
| `data-index` | `lyrics-line` | Index of the line, starting at 0 |
| `data-index` | `playlist-cover-tile` | Position of the tile in the grid: `0` top start, `1` top end, `2` bottom start, `3` bottom end |
| `data-from` | `playlist-cover-slide` | Edge a new song cover enters its tile from: `start`, `end` (following the writing direction), `top` or `bottom`; missing on the slides shown from the start |
| `data-empty` | `lyrics-line` | `true` for a line without text, a part without singing |
| `data-kind` | `backup-item` | What created the export: `schedule` (the daily backup), `manual` or `migration` (before an update of the database) |
| `data-kind` | `trash-item` | Why the file went into the trash, like its `badge`: `deleted`, `merged`, `cleaned-up`, `replaced` or `unknown` |
| `data-kind` | `media-import-item` | The kind of the file: `audio` or `video` |
| `data-kind` | `protected-file` | The kind of the file: `audio` or `video` |
| `data-module` | `visualization` | The module that draws: `milkdrop`, `aforce` or `blackcap` |
| `data-intensity` | `visualization`, `player-visualization` | How strongly the visualization moves and reacts: `normal`, or `reduced` while the profile chose the reduced intensity or the device asks for reduced motion (`prefers-reduced-motion`); reduced also limits brightness changes further and slows Milkdrop down |
| `data-quality` | `visualization` | The quality level it draws with while it draws or pauses: `low`, `medium` or `high` (the level of the profile, or with the quality Auto the level the frame rate of the device allows); missing before it draws |
| `data-kind` | `equalizer-band` | `preamp` or `band` |
| `data-frequency` | `equalizer-band` with `data-kind="band"` | Center frequency of the band in Hz, `31`, `62`, `125`, `250`, `500`, `1000`, `2000`, `4000`, `8000`, `16000` |
| `data-section` | `view` (library) | `recently-added`, `favorites`, `artists`, `albums`, `songs`, `genres`, `years` |
| `data-value` | `rating` | Stars of the rating, `0` (none) to `5` |
| `data-column` | `list-column`, `list-cell` | `number`, `title`, `duration`, `artist`, `rating`, `favorite`; in playlists also `handle` (first column, only where entries can be moved), `album` and `detail` (in "Recently played" the time of the last play, in the favorites the time the song was marked) |
| `data-count` | `playlist-cover` | Number of song covers (1 to 12) |
| `data-count` | `pin-dots` | Number of entered digits (0 to 8) |
| `data-count` | `video-seek` | Clicks, taps or keys of the series that runs (from 1); missing while none runs |
| `data-kind` | `video-seek` | Direction of the last series: `backward` (left half) or `forward` (right half); missing before the first one |
| `data-item` | `dialog`, `segmented-control`, `button` and `avatar-preset` of the avatar dialog | `avatar` (the `dialog`), `avatar-mode` (the `segmented-control` with the `segment`s `preset` and `upload`), the `button`s `choose-file`, `remove-avatar` and `save-avatar`, the id of an `avatar-preset` (`bubble`, `leaf`, `drop`, `sun`, `wave`, `cloud`, `star`, `fish`); on the settings page the `section` `avatar` with the `button` `change-avatar` (admins) or the `form-note` `avatar-admin-only`, in `user-actions` the `button`s `edit`, `avatar` and `delete` |
| `data-field` | `form-note` (settings) | `avatar-status`: whether the profile shows a picture |
| `data-field` | `field` (avatar dialog) | `zoom` |
| `data-key` | `pin-key` | `0` to `9`, `delete`, `submit` |
| `data-key` | `shortcut-key` | The key: `mod` (Ctrl, Command on Apple devices), `alt`, `shift`, `space`, `arrowleft`, `arrowright`, `arrowup`, `arrowdown` or the character in lower case, for example `m` or `?` |
| `data-item` | `dialog`, `shortcut-group`, `shortcut-item` | `shortcuts` (the `dialog` of the overview of the keyboard shortcuts), the group of a `shortcut-group`, the id of a `shortcut-item` |
| `data-field` | `meta-item` | `album`, `artist`, `album-artist` (on the page of a song whose album artists differ from its artists), `genre`, `mood` (on the page of a song with a mood), `year`, `tracks`, `albums`, `duration`, `number`, `disc`, `media`, `rating`, `kind` (on the page of a smart playlist), `wanted` (on the page of a playlist with wanted songs: their number); on the page of the files of a song also `track` (link to the song); on the page of a song of the review inbox `artist`, `album`, `review-status` (unreviewed, or when and by whom it was reviewed) and `track`; in the editor of an own album `status` (draft, applied or changed) and `removed` (songs that left the album since it was applied) |
| `data-field` | `field` (metadata editor) | `title`, `artist` (the `artist-tokens` of the artists), `album`, `album-artist` (the `artist-tokens` of the album artists), `year`, `number`, `disc`, `genre`, `mood` |
| `data-field` | `field` (settings) | `language`, `replay-gain` (segmented control), `equalizer` (checkbox), `crossfade`, `crossfade-albums` (checkbox), `autoplay` and `autoplay-video-only` (checkboxes), `video-ambient` (checkbox), `video-seek` (segmented control with the `segment`s `5`, `10` and `15`), `sleep-timer-fade`, `visualization-auto-change`, `visualization-quality` and `visualization-intensity` (segmented controls), `visualization-milkdrop-speed`, `video-diagnostics` (checkbox of the `section` `developer`, a setting of the device) |
| `data-field` | `diagnostics-value` | `delivery`, `drift`, `rate`, `action`, `seeks`, `seek-latency`, `ready-state`, `buffered`, `dropped-frames`, `stutter` |
| `data-delivery` | `video-diagnostics` | How the video is delivered: `file` (direct play, also a remuxed file) or `hls` (transcoded) |
| `data-kind` | `diagnostics-event` | `seek`, `rate`, `waiting`, `stalled`, `stutter-start`, `stutter-end`, `error` |
| `data-field` | `field` (administration) | `role` and `can-import-files` (checkbox) in the dialog of a profile, `hardware-acceleration` on the transcoding page (segmented controls), `backup-time` and `backup-retention` on the backup page, `trash-retention` on the trash page |
| `data-item` | `segmented-control` | The choice: `scope` (`segment`s `all-music`, `my-music`), `stage-view` (`cover`, `video`, `visualization`, `lyrics`), `player-view` (`cover`, `video`, `visualization`), `queue-pane-view` (`queue`, `lyrics`; in the docked `queue-pane`), `replay-gain` (`off`, `track`, `album`), `role` (`user`, `admin`), `hardware-acceleration` (`auto`, `off`), `visualization-module` (`milkdrop`, `aforce`, `blackcap`), `visualization-quality` (`auto`, `low`, `medium`, `high`), `visualization-intensity` (`normal`, `reduced`), `file-filter` (`all`, `choices`, `several-audio`, `several-video`, `selected`, `missing`), `file-sort` (`path`, `title`, `file-count`), `review-filter` (`all`, `missing-tags`, `complete-tags`, `possible-duplicates`), `review-sort` (`first-seen-at`, `artist`, `album`, `title`), `issue-type` (`all`, `unreadable-file`, `missing-tags`, `unknown-album`, `missing-cover`, `possible-duplicate`, `video-without-audio` and `audio-without-video`), `issue-sort` (`path`, `artist`, `title`, `detected-at`), `recap-period` (`last-month`, `last-three-months`, `last-year`, `current-year`, `all-time`, `custom`), `recap-design` (`aurora`, `frost`, `prism`), `recap-picture-format` (`story`, `square`) |
| `data-item` | `segment` | The option, see `segmented-control` |
| `data-field` | `field` (equalizer) | `equalizer-preset` |
| `data-field` | `label` in `queue-pane-summary` | `count` (number of songs in the queue), `duration` (their total duration) |
| `data-field` | `stat-item` (settings) | `app-version` (version of the web app), `server-version` (version of the service) |
| `data-field` | `field` (song segments of a song) | `song-start` and `song-end` (seconds of the file) in a `song-segment` |
| `data-field` | `field` (library settings) | `download-lyrics` (checkbox), `subsonic-downloads` (checkbox: Subsonic apps may download the original files) |
| `data-field` | `field` (online search in the library settings) | `online-metadata-enabled` (checkbox), `musicbrainz-url`, `cover-art-archive-url`, `musicbrainz-interval` |
| `data-owner` | `online-search` | `track`, `album` or `lyrics` |
| `data-owner` | `picture-search`, `section` `cover-source` | `track` or `album` |
| `data-shown` | `cover-current` | What a song shows: `album` (the picture of its album), `own` (its own cover) or `none` (the placeholder); missing for albums |
| `data-own` | `cover-current` | Where the own cover of a song comes from: `file` (its picture file `Song.jpg`), `data-folder` (kept by WaveMP where the media folder cannot be written), `embedded` (inside its audio or video file) or `none`; missing for albums |
| `data-item` | `section`, `form-note` and `button` of the picture of an album or song | The `section` `cover-source` in the editor of a song or album and on the page of a song of the review inbox; the `form-note`s `cover-source-hint`, `cover-own-source` (where the shown own cover of a song comes from), `storage` (state `data-folder`) and `picture-search-privacy`; the `button`s `keep-embedded` (keeps the embedded cover of a song as its picture file), `discard-cover`, `save-cover` and `search-pictures` (icon slot `search-online`); the `link` `picture-search-settings` |
| `data-item` | `dialog`, `button`, `link`, `form-note`, `form` and `section` of the online search | `online-search` (the `dialog`), `search-online` (the `button` in `detail-actions` of a song or album for admins, icon slot `search-online`), `apply` and `search-again` (`button`s), `online-settings` (the `link` to the library settings), `online-source` (the `form-note` on the sources), `online-metadata-settings` (the `form`) and `online-metadata` (the `section` on the library page of the administration) |
| `data-item` | `dialog`, `button`, `link`, `form-note`, `form`, `field` and `section` of the artist pictures | `artist-picture` (the `dialog`, and the `button` in `detail-actions` of an artist for admins that opens it, icon slot `change-cover`), `artist-picture-mode` (the `segmented-control` with the `segment`s `upload` and `online`), the `button`s `choose-file`, `remove-uploaded`, `find-online`, `change-match`, `remove-online`, `retry-preview`, `save-upload` and `take-over`, `artist-picture-settings` (the `link` to the library settings in the dialog and the `form` on the library page of the administration), `online-privacy` (the `form-note` on what the lookup sends), `preview-failure` (the `form-note` of the `online-section` `crop` that tells why the preview is missing), `artist-pictures` (the `section` on the library page of the administration) with the `field` `artist-pictures-online` and the `form-note`s `fanart-tv-key-state` (with the `link` `open-services` to `data-view="admin-services"`, where the key of fanart.tv is set) and `artist-pictures-privacy` |
| `data-item` | `dialog`, `button`, `form`, `field` and `form-note` of the aliases of an artist | `artist-aliases` (the `dialog`, and the `button` in `detail-actions` of an artist for admins that opens it, icon slot `edit-aliases`), the `button`s `remove-alias`, `add-alias` and `import-aliases`, `add-alias` (the `form`), the `form-note`s `artist-aliases-hint`, `no-aliases` and `artist-aliases-privacy`; `data-field="alias-name"` on the `field` of a new alias |
| `data-item` | `form-note` (lyrics of a song) | `lyrics-status`: which lyrics the song has; state `found` or `none`. `lyrics-lookup`: when the last online lookup found no lyrics (only then); state `not-found` or `instrumental`. `lyrics-other-version`: the lyrics belong to another version of the song and do not follow it (only then). `lyrics-versions-hint`: the hint of `lyrics-versions` |
| `data-item` | `form-note` (settings) | `cast-effects`: ReplayGain, equalizer and crossfade rest while a casting device plays. `background-effects`: only on iPhone and iPad and not while casting, the music plays on in the background while the equalizer, the crossfade and the visualization rest there |
| `data-item` | `field-hint` (settings) | `theme-restart`: only in the installed app on the iPad while music plays, in the `field` `theme` after a change of the theme: the status bar follows once the app starts again, which it does by itself once the music is paused (see [Status bar and header](#status-bar-and-header)) |
| `data-item` | `alert` (equalizer) | `background-effects`: the same note as the `form-note` of the settings in `equalizer`, only on iPhone and iPad and not while casting |
| `data-item` | `alert` (transcoding page of the administration) | `slow-transcodes`: a running transcode is slower than real time, with what helps |
| `data-field` | `field` (PIN page of the settings) | `pin`, `pin-confirmation` |
| `data-field` | `form-note` (settings and PIN page) | `pin-status`: whether the profile has a PIN |
| `data-item` | `scrobble-item`, `button` in `scrobble-actions`, `dialog` and `link` of the scrobbling services | `last-fm` and `listen-brainz` (the `scrobble-item`), `connect`, `test` and `disconnect` (the `button`s), `guide` (the `disclosure` with the guide), `last-fm-join`, `last-fm-applications`, `listenbrainz-login` and `listenbrainz-settings` (the `link`s of the guides), `scrobbling-token` (the `dialog` for the token of ListenBrainz), `listenbrainz-token` (the `link` to the token page of ListenBrainz), `retry` (`button` in `view-actions` after a failed load); on the Last.fm page the `link` `back-to-settings` |
| `data-field` | `label` in `scrobble-meta`, `form-note` in `scrobble-item` and `service-summary`, `alert` in `scrobble-item`, `field` of the token dialog, `form-note` of the Last.fm page | `account`, `last-scrobbled` and `queued` (the `label`s); `authorization-failed` and `unavailable` (the hints); `enables` and `without` (the notes of `service-summary`); `result` (the `alert` after a test); `scrobbling-token` (the `field`); `lastfm-status` |
| `data-field` | `field` and `stat-item` of the Subsonic access (settings) | `subsonic-enabled` (checkbox); the `stat-item`s `subsonic-server` (address of the server), `subsonic-user-name`, `subsonic-password-state` (whether and when the app password was created) and, right after a new app password was created, `subsonic-new-password` (the password, shown once) |
| `data-item` | `stat-list`, `form-note` and `button` of the Subsonic access (settings) | `subsonic-sign-in` (the `stat-list`), `subsonic-password-once` (the hint that the new password is shown once, `role="status"`), the `button`s `create-subsonic-password`, `revoke-subsonic-password` and `copy-subsonic-password` in `view-actions`, `retry` after a failed load |
| `data-item` | `service-item`, `disclosure`, `form`, `button` in `service-actions` and `guide-value`, `link` in `guide-step` of the settings of services | `fanart-tv`, `last-fm`, `apple-music` and `spotify` (the `service-item`), `guide` (the `disclosure`), `service-key` (the `form`), `save`, `test` and `remove` (the `button`s in `service-actions`), `copy` (the `button` in `guide-value`), `fanart-tv-key`, `last-fm-create-account`, `last-fm-accounts`, `apple-developer-program`, `apple-keys`, `spotify-dashboard` and `spotify-quota` (the `link`s), `retry` (`button` in `view-actions` after a failed load); on the library page of the administration the `link` `open-services` in the `section` `services` and in the `form-note` `fanart-tv-key-state`, which lead to this page |
| `data-field` | `field`, `form-note`, `label` and `alert` of `service-item`, `guide-value` | `api-key`, `shared-secret`, `client-id`, `client-secret`, `team-id`, `key-id` and `private-key` (the `field`s; `private-key` is a `textarea`); `enables`, `without` and `state-hint` (the `form-note`s); `source` and `tested-at` (the `label`s in `service-meta`); `result` (the `alert` after saving, testing or removing); `last-fm-callback` (the `guide-value` of the callback address of Last.fm) |
| `data-item` | `streaming-connection`, `button`, `link`, `segmented-control` and `section` of the streaming services | `spotify` and `apple-music` (the `streaming-connection` and `streaming-panel`), `connect`, `test-connection` and `disconnect` (the `button`s of `streaming-connection`), `spotify-apps`, `open-apple-music`, `streaming-settings` and `back-to-settings` (the `link`s), `streaming-service` and `streaming-collection` (the `segmented-control`s with the `segment`s `spotify`, `apple-music` and `playlists`, `tracks`, `albums`), `streaming-library` (the `section` of the lists), `previous`, `play` and `next` (the `button`s in `streaming-controls`), `play` (the `button` of a `streaming-item`), `back` and `play-all` (in `streaming-detail`), `sign-in` and `sign-out` (Apple Music), `open-external` (the `link` in `streaming-remote`), `retry` (`button` in `view-actions` after a failed load) |
| `data-field` | `field`, `form-note`, `label` and `alert` of the streaming services | `streaming-device` (the `field` with the devices of the Spotify account); `redirect-warning`, `premium`, `authorization-failed`, `revoke`, `no-device`, `this-browser`, `terms` and `spotify-status` (the `form-note`s); `account` and `connected-at` (the `label`s in `service-meta` of `streaming-connection`); `connection-result` (the `alert`) |
| `data-item` | `menu-item`, `admin-nav-item`, `stat-item`, `job-item`, `section`, `shelf`, `button` in `view-actions`, `detail-actions`, `shelf-actions`, `queue`, `queue-item-actions`, `autoplay`, `radio-personal`, `autoplay-item-actions`, `transcode-actions` and `equalizer-controls`, `link` on the settings page | Id of the entry: the menu entry (in the profile menu `settings`, `administration`, `switch-profile`; in the menu of one or more songs `play` (the `label` "Play from here" in the queue; not where the song plays already: Now Playing, the transport bar and the mini player), then the base entries in this order: `play-next`, `add-to-queue`, `add-to-playlist`, `album`, `artist` (for a song with several artists one entry per artist: `artist`, `artist-2`, `artist-3` and so on, each `label` with the name), `details` ("Go to song"), `watch-video`, `favorite`, `dislike`, `rate` (a submenu with the `menuitemradio` entries `rate-0`, no rating, to `rate-5`), `start-radio` (one song only, otherwise disabled), and as the server allows `edit-metadata`, `show-files`, `add-to-own-album` and `delete-song` (one song only, otherwise disabled); after them the entries of the place: in the queue `move-next`, `move-up`, `move-down`, `remove-from-queue`; in autoplay and a radio `remove-from-autoplay`; on the page of a playlist `move-up`, `move-down` and `remove-from-playlist`; in an own album (administration) `remove-from-own-album`; on Now Playing `view-cover`, `view-video`, `view-visualization`, `view-lyrics` (`menuitemradio`), `fullscreen` and, as the server allows, `edit-song-segments` (where the song starts and ends in its video); in the menu of an album `play`, `shuffle`, `start-radio`, `add-to-queue`, `add-to-playlist`, `favorite`, `artist`; of an artist `play`, `shuffle`, `start-radio`, `favorite`; of a playlist `play`, `shuffle`, `rename`, `change-cover`, `delete`; of a smart playlist `play`, `shuffle`, `edit-rules`, `convert`, `delete`; entries that do not apply stay in the menu, disabled; in the view menu of `view-switch` `view-grouped` and `view-list` (`menuitemradio`); in the sort options `sort-album-artist`, `sort-album`, `sort-title`, `sort-artist`, `sort-name`, `sort-duration`, `sort-year`, `sort-genre`, `sort-first-seen-at`, `sort-track-count`, `sort-rating`, `sort-relevance`, `direction-asc`, `direction-desc`), the page (`admin-library`, `admin-files`, `admin-review`, `admin-checks`, `admin-jobs`, `admin-cache`, `admin-transcoding`, `admin-backups`, `admin-themes`, `admin-users`), the statistic (for example `filesFound`, `tracksTotal`, `duration`; of the cache `covers`, `transcodes`, `artist-lookups`, `entries`; of the transcoding `hardware`, `ffmpeg`, `cache`, `running-jobs`, `encoder`, `device`; of the backups `status`, `last-run`, `next-run`, `schedule`, `backups`, `size`; of the trash `files`, `size`, `retention`; of the library check `status`, `checked-at`, `tracks`, `problems`, `hints`; of the lyrics lookup `not-found`, `instrumental`, `wait`), the job (`library-scan`, `cover-cache`, `database-backup`, `lyrics-download`, `library-check`, `song-analysis`, `trash-cleanup`) or the section of the search, of an artist and of the favorites (`artists`, `albums`, `tracks`), the row of the home page (`playlists`, `recently-played`, `recently-added`, `favorites`, `top-rated`), of a song (`files`, for admins `lyrics`; of the metadata editor of a song also `song-segments` (a `section` in the `dialog-body` with an `h3` as `section-title`)), of the metadata editor of a song and of the editor of an album (`cover-rule`, a `section` in the `dialog-body` with an `h3` as `section-title`), of the file selection (`songs`; on the page of a song `audio`, `video`, `cover`), of the library page of the administration (`media-sources`, `services`, `online-metadata`, `lyrics-lookups`, `trash`), of the cache page (`usage`, `settings`), of the settings page (`resume`, `pin`, `scrobbling`, `subsonic`, `about`) of the transcoding page (`status`, `jobs`, `settings`) of the backup page (`status`, `backups`, `settings`), of the trash page (`status`, `trash`, `settings`) and of the theme page (`theme-upload`, `themes`), the action of a page (`play`, `shuffle`, `favorite`, `edit-metadata`; on the page of a song also `dislike`; in `library-actions` `shuffle-all`; on the page of a song `download-lyrics`, `search-lyrics`, `upload-lyrics` and `forget-lyrics-lookup`; of the lyrics lookup on the library page `forget-lyrics-lookups`; of a row of the home page `play`; of a playlist also `rename`, `cover`, `remove-cover`, `delete`; of a smart playlist `edit-rules`, `convert`, `delete`; on the playlist overview `create-playlist`, `create-smart-playlist` and `import-playlists`; on the theme page `upload-theme` and per theme `replace` and `delete`) of the queue (`clear-queue`; per entry `move-up`, `move-down`, `remove`), of autoplay (`turn-off-autoplay`, while a radio plays `stop-radio`; per song `remove`), of the personal radio on the home page (`start-radio`, while it plays `stop-radio`) or of a running transcode (`cancel`); in the menu of the sleep timer `sleep-off`, `sleep-15`, `sleep-30`, `sleep-45`, `sleep-60`, `sleep-90`, `sleep-120`, `sleep-end-of-track`, `sleep-end-of-queue`; the `button`s `power` and `reset` of `equalizer-controls`; the `link`s `open-equalizer` and `open-pin` on the settings page; the `link` `theme-template` (the download of the template) on the theme page; the `link` `choose-files` in the section `files` of a song and the `button`s `reset-file-selection` and `delete-song` and the `section` `all-files` (with a `button` `delete-file` per file) on the page of the files of a song; the `section` `files` (with a `button` `delete-file` per file) on the page of a song of the review inbox; the `dialog` `delete-track` with the `button` `confirm-delete-track`; the `button` `split-track` in `detail-actions` of a song and in the `section` `files` on the page of a song of the review inbox, the `form-note` `split-result` after a split, the `dialog` `split-track` with the `field` `base-name` and the `button` `confirm-split-track`; the `section`s `duplicates` (with the `form-note` `no-duplicates`) and `distinctions` on the page of a song of the review inbox, the `link` `duplicate-track` and the `button`s `merge-tracks`, `mark-distinct` and `unmark-distinct` of `duplicate-actions`; the `dialog` `merge-tracks` with the `file-choices` `audio` and `video` (each `file-choice` `data-item="file"`), the `section-title`s `audio` and `video` and the `button` `confirm-merge-tracks`; the `button`s `save-pin`, `remove-pin` and `confirm-remove-pin` of the PIN page, `clear-playback-state` in the section `resume` of the settings page and `confirm-clear-playback-state` of its `dialog` `clear-playback-state`, `back` of `pin-entry-actions`, `reset-pin` of `user-actions` and `confirm-reset-pin` of its dialog; the `section`s `check-status` and `issues` of the library check, the `button` `run-check` of `library-check-status`, the `link`s `related-track`, `edit-metadata`, `search-online` and `show-files` of a problem; the `section`s `protected-files` (the copy-protected files of the review inbox, with the `form-note` `protected-files` and per file the `link` `open-song-files`), `review` (the review inbox, with the `form-note` `wanted-songs` and its `link` `open-wanted` to the wanted songs) and `metadata` (the editor on the page of a song of the inbox), the `button` `mark-selected-reviewed` of `review-bulk`, `save-and-review`, `mark-reviewed`, `skip` and `delete-song` of `review-actions` and `previous` and `next` of `review-nav`; in the `dialog` `playlist-import` the `button`s `choose-playlist-file`, `toggle-import-songs`, `all-import-songs`, `other-playlist-file` and `import-playlists` and the `form-note`s `playlist-file` and `wanted-hint`; the `section` `wanted` of the wanted songs with the `view-actions` `wanted-track-filter` (with the `link` `all-wanted`) while only the possible matches of one song are listed, the `button`s `decline-wanted`, `restore-wanted`, `confirm-match` and `dismiss-match` and the `link` `edit-metadata`; the `segmented-control`s `wanted-state` (`wanted`, `possible-matches`, `declined`) and `wanted-sort` (`created-at`, `wishes`, `artist`, `title`); on the library page of the administration the `section` `trash` with the `link` `open-trash`; on the trash page the `button` `empty-trash` of `trash-status`, the `button`s `restore-file` and `delete-file` of `trash-actions`, the `segmented-control` `trash-sort` (`trashed-at`, `path`, `size`), the `dialog`s `delete-trashed-file` (with the `button` `confirm-delete-file`) and `empty-trash` (with the `button` `confirm-empty-trash`) |

| `data-recap-design` | `recap-story` | Design of the story: `aurora` (dark), `frost` (light) or `prism` (colorful), see [Recap and statistics](#recap-and-statistics) |
| `data-decoration` | `recap-story` | Decoration of the design: `glow`, `glass` or `bands` |
| `data-kind` | `recap-slide` | The section, see `recap-slide` |
| `data-rank` | `recap-ranking-item` | Place of the entry, 1 to 5 |
| `data-column` | `stats-table-heading`, `stats-table-cell` | `rank`, `title`, `artist`, `songs`, `first` (first play of a discovered artist), `plays`, `time` |
| `data-item` | `section`, `button`, `form-note` and `empty-state` of the recap pages | The `section`s `recap-design`, `recap-share`, `totals`, `timeline`, `hours`, `top-tracks`, `top-artists`, `top-albums`, `top-genres`, `new-artists`, `received` and `own`; the `button`s `save-picture`, `save-video`, `cancel-video`, `stop-sharing` and `retry`; the `form-note`s `video-unsupported`, `received-empty` and `own-empty`; the `empty-state`s `recap-error`, `statistics-error`, `statistics-empty`, `shared-recaps-error`, `shared-recap-missing` and `shared-recap-error` |
| `data-field` | `field` (recap) | `from` and `to` (custom period), `share-with-profiles` (checkbox) |
| `data-item` | `stat-item` (statistics) | `listening-time`, `plays`, `tracks`, `artists`, `albums`, `genres`, `new-artists`, `active-days` |
| `data-side` | `th` and `td` of `wanted-compare` | `field` (the name of the field), `wanted` (the value the playlists name) or `library` (the value of the song of the library) |
| `data-field` | `field`s and `label`s of the import of playlists | `import-all`, `import-playlist` (checkboxes) and `import-playlist-name`; in `import-source` the `label` `drop-hint`; in `import-song` the `label`s `title`, `artist`, `duration` and `state` |
| `data-field` | `label`s of the wanted songs | `context`, `duration` and `created-at` in `wanted-info` and `wanted-meta`; `profile` and `playlists` in `wanted-wish`; `comparison` in a `wanted-compare-row` |

## Variables

All variables are set on `:root` with neutral defaults and can be overridden by the theme, also for single areas (for example `--wmp-icon-fill` inside `[data-part='header']`).

Graphics and backgrounds take any value of the CSS `background` shorthand: a color, a gradient or a root-absolute `url()` with position and size, also several layers. Example: `url('/themes/midnight/images/glass-button.svg') center / 100% 100% no-repeat`.

### Colors

| Variable | Default |
|---|---|
| `--wmp-color-accent` | `#1f6fd6` |
| `--wmp-color-accent-contrast` | `#ffffff` |
| `--wmp-color-focus` | `#1f6fd6` |
| `--wmp-color-text` | `#1b1d21` |
| `--wmp-color-text-muted` | `#5b6270` |
| `--wmp-color-text-disabled` | `#9aa0aa` |
| `--wmp-color-surface` | `#ffffff` |
| `--wmp-color-surface-raised` | `#f1f3f6` |
| `--wmp-color-border` | `#d3d8df` |
| `--wmp-color-hover` | `#e7f0fb` |
| `--wmp-color-selection` | `#cfe2fa` |
| `--wmp-color-selection-text` | `#1b1d21` |
| `--wmp-color-success` | `#2e9d4f` |
| `--wmp-color-warning` | `#c98a12` |
| `--wmp-color-danger` | `#c83737` |
| `--wmp-favorite-color` | `#d6336c` |
| `--wmp-dislike-color` | `currentColor` |
| `--wmp-rating-color` | `#e0a100` |
| `--wmp-backdrop-color` | `rgb(0 0 0 / 45%)` |
| `--wmp-theme-color` | `var(--wmp-color-surface-raised)` |
| `--wmp-player-theme-color` | `var(--wmp-theme-color)` |

`--wmp-theme-color` is a plain, opaque color (no gradient or image, no transparency): the color of the status bar and of the bars of the browser (`<meta name="theme-color">`), of the safe areas around the app and of the root element. It is the color of the top edge of the header, which continues the status bar as one surface (see [Status bar and header](#status-bar-and-header)).

`--wmp-player-theme-color` is the plain, opaque color of the top edge of the full-screen player (phones). The status bar shows it while the player is open; it may mix in `--wmp-cover-color` (see [Status bar and header](#status-bar-and-header)).

### Areas

Text color and background of each area.

| Variable | Default |
|---|---|
| `--wmp-header-color` | `var(--wmp-color-text)` |
| `--wmp-header-background` | `var(--wmp-color-surface-raised)` |
| `--wmp-toolbar-color` | `var(--wmp-color-text)` |
| `--wmp-toolbar-background` | `var(--wmp-color-surface)` |
| `--wmp-sidebar-color` | `var(--wmp-color-text)` |
| `--wmp-sidebar-background` | `var(--wmp-color-surface)` |
| `--wmp-content-color` | `var(--wmp-color-text)` |
| `--wmp-content-background` | `var(--wmp-color-surface)` |
| `--wmp-transport-color` | `var(--wmp-color-text)` |
| `--wmp-transport-background` | `var(--wmp-color-surface-raised)` |
| `--wmp-compact-player-color` | `var(--wmp-transport-color)` |
| `--wmp-compact-player-background` | `var(--wmp-transport-background)` |
| `--wmp-bottom-nav-color` | `var(--wmp-color-text)` |
| `--wmp-bottom-nav-background` | `var(--wmp-color-surface-raised)` |
| `--wmp-dialog-color` | `var(--wmp-color-text)` |
| `--wmp-dialog-background` | `var(--wmp-color-surface)` |
| `--wmp-menu-color` | `var(--wmp-color-text)` |
| `--wmp-menu-background` | `var(--wmp-color-surface)` |
| `--wmp-key-color` | `var(--wmp-dialog-color)` |
| `--wmp-key-background` | `color-mix(in srgb, var(--wmp-dialog-color) 7%, transparent)` |
| `--wmp-key-border-color` | `color-mix(in srgb, var(--wmp-dialog-color) 28%, transparent)` |
| `--wmp-radio-color` | `var(--wmp-color-text)` (the panel of the personal radio on the home page) |
| `--wmp-radio-background` | `linear-gradient(135deg, color-mix(in srgb, var(--wmp-color-accent) 18%, var(--wmp-color-surface-raised)), var(--wmp-color-surface-raised) 70%)` |
| `--wmp-radio-border-color` | `var(--wmp-color-border)` |
| `--wmp-profile-select-color` | `var(--wmp-color-text)` |
| `--wmp-profile-select-background` | `var(--wmp-color-surface-raised)` |

### Profiles

| Variable | Default | Used for |
|---|---|---|
| `--wmp-avatar-color` | `#ffffff` | Text color of the initials on `avatar` |
| `--wmp-profile-secondary-opacity` | `0.7` | Opacity of the built-in admin `profile-tile` with the state `secondary`; its label keeps 4.5:1 at 0.7 on the usual colors |

The background of `avatar` is the color of the profile, `--wmp-profile-color` (see [Runtime variables](#runtime-variables)). The app sets it on the `avatar` element itself, so themes use it in rules for `[data-part='avatar']`, for example `background: linear-gradient(rgb(255 255 255 / 40%), transparent 55%), var(--wmp-profile-color);`. A variable on `:root` that refers to it would not work.

### Graphics

| Variable | Default | Used for |
|---|---|---|
| `--wmp-image-logo` | `url('/logo/wavemp-logo.svg') center / contain no-repeat`, in the dark variant (`data-theme-variant="dark"`) `url('/logo/wavemp-logo-dark.svg') center / contain no-repeat` | `logo-image`; the WaveMP logo, which the app serves under `/logo/wavemp-logo.svg`, and its dark variant under `/logo/wavemp-logo-dark.svg` |
| `--wmp-image-cover-placeholder` | `var(--wmp-color-surface-raised)` | `cover` without image |
| `--wmp-progress-track-background` | `var(--wmp-color-border)` | `progress-track`, `meter-track` |
| `--wmp-progress-fill-background` | `var(--wmp-color-accent)` | `progress-fill`, `meter-fill` |
| `--wmp-image-default-button` | `var(--wmp-color-surface)` | Buttons with `data-variant="default"` |
| `--wmp-image-default-button-hover` | `var(--wmp-color-hover)` | |
| `--wmp-image-default-button-active` | `var(--wmp-color-selection)` | Also `aria-pressed="true"` |
| `--wmp-image-default-button-disabled` | `var(--wmp-color-surface-raised)` | |
| `--wmp-image-primary-button` | `var(--wmp-color-accent)` | Buttons with `data-variant="primary"` |
| `--wmp-image-primary-button-hover` | `color-mix(in srgb, var(--wmp-color-accent), #ffffff 15%)` | |
| `--wmp-image-primary-button-active` | `color-mix(in srgb, var(--wmp-color-accent), #000000 15%)` | |
| `--wmp-image-primary-button-disabled` | `var(--wmp-color-border)` | |
| `--wmp-image-icon-button` | `transparent` | Buttons with `data-variant="icon"` |
| `--wmp-image-icon-button-hover` | `var(--wmp-color-hover)` | |
| `--wmp-image-icon-button-active` | `var(--wmp-color-selection)` | |
| `--wmp-image-icon-button-disabled` | `transparent` | |
| `--wmp-image-round-button` | `var(--wmp-color-surface)` | Buttons with `data-variant="round"` (round glass buttons) |
| `--wmp-image-round-button-hover` | `var(--wmp-color-hover)` | |
| `--wmp-image-round-button-active` | `var(--wmp-color-selection)` | |
| `--wmp-image-round-button-disabled` | `var(--wmp-color-surface-raised)` | |
| `--wmp-image-play-button` | `var(--wmp-color-accent)` | `btn-play` |
| `--wmp-image-play-button-hover` | `color-mix(in srgb, var(--wmp-color-accent), #ffffff 15%)` | |
| `--wmp-image-play-button-active` | `color-mix(in srgb, var(--wmp-color-accent), #000000 15%)` | |
| `--wmp-image-play-button-disabled` | `var(--wmp-color-border)` | |
| `--wmp-image-transport-controls` | `transparent` | `transport-controls` |
| `--wmp-image-tab-active` | `var(--wmp-color-selection)` | Active `tab` |
| `--wmp-image-tab-hover` | `var(--wmp-color-hover)` | `tab` on hover |
| `--wmp-image-slider-thumb` | `var(--wmp-color-accent)` | `slider-thumb` |
| `--wmp-slider-track-background` | `var(--wmp-color-border)` | `slider-track` |
| `--wmp-slider-fill-background` | `var(--wmp-color-accent)` | `slider-fill` |

### Icons

| Variable | Default | Used for |
|---|---|---|
| `--wmp-icon-fill` | `currentColor` | Fill of the icon shape: a color or a gradient |
| `--wmp-icon-size` | `1.25rem` | Size of icons |
| `--wmp-icon-size-s` | `1rem` | Small icons (tree toggles, search, separators) |
| `--wmp-icon-size-l` | `2rem` | Large icons |

The graphic of each icon slot is a variable as well, see [Icons](#icons).

### Spacing and radii

| Variable | Default |
|---|---|
| `--wmp-space-xs` | `0.25rem` |
| `--wmp-space-s` | `0.5rem` |
| `--wmp-space-m` | `0.75rem` |
| `--wmp-space-l` | `1rem` |
| `--wmp-space-xl` | `1.5rem` |
| `--wmp-radius-s` | `0.25rem` |
| `--wmp-radius-m` | `0.5rem` |
| `--wmp-radius-l` | `0.75rem` |
| `--wmp-radius-round` | `999px` |

### Fonts

| Variable | Default |
|---|---|
| `--wmp-font-family` | `system-ui, sans-serif` |
| `--wmp-font-size-xs` | `0.75rem` |
| `--wmp-font-size-s` | `0.8125rem` |
| `--wmp-font-size-m` | `0.9375rem` |
| `--wmp-font-size-l` | `1.125rem` |
| `--wmp-font-size-xl` | `1.5rem` |
| `--wmp-font-weight-normal` | `400` |
| `--wmp-font-weight-bold` | `600` |
| `--wmp-line-height` | `1.4` |
| `--wmp-font-size-field-touch` | `1rem` |

`--wmp-font-size-field-touch` is the font size of form fields on touch devices; values below 16 px count as 16 px (see [Form fields on touch devices](#form-fields-on-touch-devices)).

### Sizes

| Variable | Default | Used for |
|---|---|---|
| `--wmp-header-height` | `3rem` | Minimum height of `header` |
| `--wmp-toolbar-height` | `2.75rem` | Minimum height of `toolbar` |
| `--wmp-sidebar-width` | `15rem` | Width of the sidebar column (desktop) |
| `--wmp-sidebar-collapsed-width` | `3.25rem` | Width of the sidebar column while the sidebar is collapsed (desktop) |
| `--wmp-queue-pane-width` | `18rem` | Width of the column of the docked play queue (desktop, [Layout options](#layout-options)) |
| `--wmp-transport-height` | `4.5rem` | Minimum height of `transport` (desktop) |
| `--wmp-seek-height` | `0.25rem` | Height of the progress line (mini player) |
| `--wmp-bottom-nav-height` | `3.5rem` | Minimum height of `bottom-nav-item`; an entry with a label of two lines is taller |
| `--wmp-mini-player-height` | `3.5rem` | Minimum height of the mini player (mobile) |
| `--wmp-compact-player-width` | `20rem` | Width of `compact-player` in the window of the app (`data-kind="inline"`) |
| `--wmp-compact-player-height` | `28rem` | Height of `compact-player` in the window of the app (`data-kind="inline"`) |
| `--wmp-button-height` | `2rem` | Minimum height of buttons |
| `--wmp-field-height` | `2rem` | Minimum height of inputs |
| `--wmp-round-button-size` | `2rem` | Size of round buttons |
| `--wmp-touch-target-size` | `2.75rem` | Minimum size of touch targets below 64rem (see [Touch targets](#touch-targets)); values below `2.75rem` count as `2.75rem` |
| `--wmp-menu-list-max-width` | `24rem` | Largest width of a `context-menu` that opens above its button (`data-placement="above"`), for example the presets of the visualization |
| `--wmp-menu-list-max-height` | `26rem` | Largest height of a `context-menu` that opens above its button; longer lists scroll |
| `--wmp-sheet-max-height` | `60dvh` | Largest height of a `context-menu` shown as a sheet on phones (`data-placement="sheet"`); its `menu-item`s are as high as a touch target |
| `--wmp-device-picker-width` | `22rem` | Width of `device-picker` above its button (at most the width of the viewport) |
| `--wmp-play-button-size` | `3rem` | Size of `btn-play` |
| `--wmp-slider-thumb-size` | `0.875rem` | Size of `slider-thumb` |
| `--wmp-equalizer-slider-height` | `10rem` | Height of the vertical `slider`s in `equalizer-band` |
| `--wmp-cover-size` | `8rem` | Size of covers in the list |
| `--wmp-cover-size-mini` | `2.5rem` | Size of the cover in `now-playing-mini` |
| `--wmp-marquee-fade-size` | `1.5rem` | How wide the cut-off end (and, at the end of the scrolling, the cut-off start) of a `marquee` fades out |
| `--wmp-cover-size-queue` | `2.5rem` | Size of the covers in `queue-item-info` and `autoplay-item-info` |
| `--wmp-cover-size-queue-pane` | `3.5rem` | Size of the cover of the current song in `queue-pane-header` |
| `--wmp-cover-size-picture-version` | `4rem` | Size of the preview of a replaced picture in `picture-version` |
| `--wmp-cover-size-l` | `12rem` | Size of the cover in `detail-header` |
| `--wmp-artist-picture-radius` | `50%` | Corner radius of the pictures of artists (`cover` with `data-kind="artist"`), round by default; `0` gives square portraits. Rules of a theme for covers (theme rules win over the base) reach these pictures as well, so a theme that shapes the covers of `tile` or `detail-header` sets the radius again for `[data-part='cover'][data-kind='artist']` (see the template) |
| `--wmp-tile-width` | `9rem` | Smallest width of a column of tiles |
| `--wmp-group-tile-min-width` | `13rem` | Smallest width of a column of `group-tile`s in `group-grid` |
| `--wmp-group-letter-tile-size` | `6rem` | Smallest width of a column of the short `group-tile`s of letters, years and discs, which the base sets like the keys of a keypad |
| `--wmp-letter-bar-size` | `2.75rem` | Width of the `letter-bar` rail on phones, height of its row on the desktop |
| `--wmp-list-row-height` | `2rem` | Minimum height of `list-row` |
| `--wmp-list-columns` | `3rem minmax(0, 2fr) 4.5rem minmax(0, 1.5fr) 6.5rem minmax(2rem, auto)` | Columns of the `list` that `list-header` and `list-row` share (number, title, duration, artist, rating, favorite). The favorite column grows with `minmax(…, auto)` where it also holds `btn-item-menu` (touch screens) |
| `--wmp-list-columns-playlist` | `2rem 3rem minmax(0, 2fr) 4.5rem minmax(0, 1.5fr) minmax(0, 1.5fr) 6.5rem minmax(2rem, auto)` | `--wmp-list-columns` of the list in `data-view="playlist"` (handle, number, title, duration, artist, album, rating, favorite) |
| `--wmp-list-columns-recently-played` | `3rem minmax(0, 2fr) 4.5rem minmax(0, 1.5fr) minmax(0, 1.5fr) 10rem 6.5rem minmax(2rem, auto)` | `--wmp-list-columns` of the list in `data-view="recently-played"` and of the songs in `data-section="favorites"` (number, title, duration, artist, album, detail, rating, favorite) |
| `--wmp-list-columns-smart-playlist` | `3rem minmax(0, 2fr) 4.5rem minmax(0, 1.5fr) minmax(0, 1.5fr) 6.5rem minmax(2rem, auto)` | `--wmp-list-columns` of the list in `data-view="smart-playlist"` (number, title, duration, artist, album, rating, favorite) |
| `--wmp-shelf-tile-width` | `var(--wmp-tile-width)` | Width of a tile in a `shelf` of the home page |
| `--wmp-radio-signal-size` | `3.5rem` | Width and height of the `radio-signal` of the personal radio |
| `--wmp-radio-signal-duration` | `0.9s` | Time a `radio-signal-bar` takes to rise or fall while the radio plays |
| `--wmp-list-group-info-width` | `11rem` | Width of `list-group-info` (desktop) |
| `--wmp-list-badge-width` | `var(--wmp-icon-size-s)` | Width of the column at the start of the `list-column` and the `list-cell`s `title` that holds the video `badge` while the `list` has the state `has-video` |
| `--wmp-avatar-size` | `2rem` | Size of `avatar` |
| `--wmp-avatar-size-l` | `6rem` | Size of `avatar` in `profile-tile` |
| `--wmp-swatch-size` | `2rem` | Size of `color-swatch` |
| `--wmp-progress-height` | `0.5rem` | Height of `progress-track` and `meter-track` |
| `--wmp-key-size` | `1.625rem` | Height and smallest width of `shortcut-key` |

### Now Playing

| Variable | Default | Used for |
|---|---|---|
| `--wmp-stage-transition-duration` | `0.6s` | Duration of the fade between the views of the stage (`stage-view`); the base leaves it out for `prefers-reduced-motion: reduce` |
| `--wmp-stage-view-background` | `#000000` | Background of the video, visualization and lyrics views, of the `video-stage`, of the `visualization` and of the `lyrics`, so also of the free areas around the picture of the `video` (the `video-backdrop` lies above it) |
| `--wmp-video-ambient-intensity` | `0.75` | Opacity of the `video-ambient`, so the strength of the ambient light around a video |
| `--wmp-video-ambient-blur` | `6cqmax` | Blur of the `video-ambient-canvas`es; larger values make the light softer. The `video-ambient` is a size container, so `cqmax` (a hundredth of the larger side of the stage) lets the blur grow with the stage, also in full screen |
| `--wmp-video-ambient-saturation` | `1.3` | Saturation of the `video-ambient-canvas`es (`1` keeps the colors of the picture) |
| `--wmp-video-ambient-scale` | `1.2` | Enlargement of the `video-ambient-canvas`es, so the blurred edges lie outside the stage |
| `--wmp-video-ambient-transition-duration` | `0.25s` | Duration of the fade of a new picture of the ambient light; keep it at most `0.25s`, the time between two pictures. The base leaves it out for `prefers-reduced-motion: reduce` |
| `--wmp-video-ambient-fade-duration` | `0.6s` | Duration of the fade of the `video-ambient` when it appears or disappears (a new video, switched on or off); the base leaves it out for `prefers-reduced-motion: reduce` |
| `--wmp-video-diagnostics-background` | `rgb(0 0 0 / 0.78)` | Background of the `video-diagnostics` above the video |
| `--wmp-video-diagnostics-color` | `#ffffff` | Text of the `video-diagnostics` |
| `--wmp-video-diagnostics-alert-color` | `#ffb347` | Title and value `stutter` of the `video-diagnostics` while the video stutters, and the entries `stutter-start` of its log |
| `--wmp-video-diagnostics-font-size` | `0.75rem` | Size of the text of the `video-diagnostics` |
| `--wmp-video-seek-color` | `#ffffff` | Icon and seconds of the `video-seek` |
| `--wmp-video-seek-background` | `radial-gradient(closest-side, rgb(0 0 0 / 0.45), rgb(0 0 0 / 0.2) 70%, transparent)` | Background of the `video-seek` over its half of the video |
| `--wmp-video-seek-duration` | `0.2s` | How long the `video-seek` fades in and out and its icon pops up |
| `--wmp-lyrics-color` | `#ffffff` | Text of the active `lyrics-line`, of sung `lyrics-word`s and of static lyrics |
| `--wmp-lyrics-muted-color` | `rgb(255 255 255 / 0.45)` | Text of the other lines and of words not sung yet |
| `--wmp-lyrics-active-scale` | `1.12` | Scale of the active `lyrics-line` |
| `--wmp-lyrics-transition-duration` | `0.35s` | Duration of the change of color and size of the lines; the base leaves it out for `prefers-reduced-motion: reduce` |

On mobile, the base sets touch-friendly values (`2.75rem`) for `--wmp-button-height`, `--wmp-round-button-size`, `--wmp-field-height` and `--wmp-swatch-size` on `app`, and its own `--wmp-list-columns` on `list` (in playlists with the handle); the columns `artist`, `album`, `detail` and `rating` are left out there.

### Recap and statistics

The story of the recap takes its colors from the variables of its design. The defaults are the design Aurora; the base sets the other designs on `[data-recap-design='frost']` and `[data-recap-design='prism']`, and a theme can change any design the same way. The pictures and videos of the recap read these variables from the shown story, so they look like the page.

| Variable | Default | Used for |
|---|---|---|
| `--wmp-recap-background-start` | `#0b1636` | First color of the background gradient of `recap-story` |
| `--wmp-recap-background-end` | `#2a1660` | Last color of the background gradient |
| `--wmp-recap-glow` | `#5b43d9` | Color of the decoration (`recap-backdrop`) |
| `--wmp-recap-accent` | `#5ee8d2` | `recap-figure`, `recap-rank` and the bars of the `chart` in the story |
| `--wmp-recap-text` | `#f4f7ff` | Text of the story and the progress |
| `--wmp-recap-text-muted` | `#c1c9ea` | `recap-figure-label`, `recap-caption`, subtitles, values and labels |
| `--wmp-recap-surface` | `rgb(255 255 255 / 0.12)` | Covers without picture and the pane of the decoration `glass` |
| `--wmp-recap-font-family` | `var(--wmp-font-family)` | Font of the story and of its pictures and videos |
| `--wmp-recap-story-width` | `26rem` | Largest width of `recap-story`; it also fits the height of the window |
| `--wmp-recap-radius` | `1.25rem` | Corner radius of `recap-story` |
| `--wmp-recap-shadow` | `0 1rem 2.5rem rgb(0 0 0 / 0.28)` | Shadow of `recap-story` |
| `--wmp-recap-transition-duration` | `0.6s` | Duration of the entrance of a section; the base leaves the entrance out for `prefers-reduced-motion: reduce` |
| `--wmp-chart-height` | `12rem` | Height of the bars of a `chart` on the statistics page |
| `--wmp-chart-bar-color` | `var(--wmp-color-accent)` | Color of the bars of a `chart` on the statistics page |

### Motion

The base animates the interface subtly and fast, with the durations and easings of these variables. What answers an action moves from where it comes from; what only appears fades in:

| Interaction | What the base does | Duration and easing |
|---|---|---|
| Hover and press | Background color, border color, text color, shadow and opacity of buttons (`data-variant`), `tab`, `bottom-nav-item`, `admin-nav-item`, `recap-nav-item`, `tree-item`, `menu-item`, `list-row`, `queue-item`, `tile`, `profile-tile`, `theme-option`, `file-choice`, `online-match`, `color-swatch` and `avatar-preset` fade. Pressed buttons (not `segment`s and checkboxes), `tile`s and `profile-tile`s shrink to `--wmp-motion-press-scale` | fast, standard |
| Segmented controls, tabs and the other groups of [Active element of a group](#active-element-of-a-group) | The `indicator` slides to the new active entry (`left`, `top`, `inline-size`, `block-size`, `opacity`) while the person works with the group (`:hover`, `:focus-within`, `:active`); the first measuring and changes of the layout put it in place at once. A theme only has to show the `indicator` | medium, standard |
| Menus (`context-menu`, also submenus) | Grow out of their top left corner, the point they open at (a menu above its button out of its bottom left corner), from `--wmp-motion-scale` and fade in; a sheet slides up from the bottom edge instead (with reduced motion it only fades); they fade out faster and take no pointer while they do | in: medium, enter; out: fast, exit |
| Dialogs (`dialog` and its `::backdrop`) | Grow out of the middle from `--wmp-motion-scale` and fade in, the backdrop fades; both fade out | in: slow, enter; out: medium, exit |
| Quick jump (`group-overview`) | While the overview is open the `content` area shrinks around its middle to `--wmp-group-zoom-scale` and the grouped `list` or `tile-groups` (state `zoomed-out`) fades to `--wmp-group-zoom-opacity`; the overview fades in from a little closer (the inverse of `--wmp-motion-scale`) with its backdrop. After a choice the overview fades out, the content returns to its size and only then scrolls to the group (smoothly; at once after loading the part of a long list or with reduced motion, where only the fades stay) | content and list: medium, standard; overview in: slow, enter; out: fast, exit |
| Side navigation | On phones the drawer (`sidebar`) slides in from its edge and the `sidebar-backdrop` fades; on the desktop the sidebar column narrows and widens when the person uses `btn-sidebar-toggle` (a collapsed state loaded at the start applies at once) | slow; drawer in: enter, out: exit |
| Pages | The page (`[data-view]` in `content`) fades in when it opens, also when it comes back with back or forward | slow, standard |
| Entries of lists | `list-row`, `tile`, `queue-item`, `tree-item` and `profile-tile` fade in when they appear: loaded, added, loaded more or in a group that opens | medium, standard |
| Full-screen player (mobile) | Follows the finger while it is swiped down (`dragging`), then snaps back (`settling`) or leaves the screen at the speed of the finger (`dismissing`) with `translate` and `--wmp-swipe-duration`; `player-view-switch` fades in | snapping back: standard; leaving: linear; switch: medium, enter |
| Long titles (`marquee`) | A title or artist too long for its place scrolls to its end and back to its start, see `marquee` | `--wmp-marquee-duration`, linear |
| Playlist covers (`playlist-cover`) | By themselves, calmly and one tile at a time: a new song cover slides into a tile of the grid from its outer edge, over the shown one; with reduced motion it crossfades, see `playlist-cover-slide` | `--wmp-playlist-cover-slide-duration` and `--wmp-playlist-cover-slide-easing`; reduced: `--wmp-playlist-cover-fade-duration` |

| Variable | Default | Used for |
|---|---|---|
| `--wmp-motion-duration-fast` | `120ms` | Hover and press, menus closing |
| `--wmp-motion-duration-medium` | `180ms` | The `indicator`, menus opening, dialogs closing, entries of lists |
| `--wmp-motion-duration-slow` | `250ms` | Dialogs opening, the side navigation, pages |
| `--wmp-motion-duration-fade` | `100ms` | The fades that replace the movement for `prefers-reduced-motion: reduce` |
| `--wmp-motion-easing-standard` | `cubic-bezier(0.2, 0, 0, 1)` | Changes of something that stays: hover, press, the `indicator`, pages, lists |
| `--wmp-motion-easing-enter` | `cubic-bezier(0, 0, 0, 1)` | Something that opens: menus, dialogs, the drawer |
| `--wmp-motion-easing-exit` | `cubic-bezier(0.3, 0, 1, 1)` | Something that closes |
| `--wmp-motion-scale` | `0.96` | Scale a menu or dialog grows from and shrinks to |
| `--wmp-motion-press-scale` | `0.97` | Scale of a pressed button, `tile` or `profile-tile` |
| `--wmp-group-zoom-scale` | `0.92` | Scale the `content` area shrinks to while the `group-overview` is open (`1` with reduced motion) |
| `--wmp-group-zoom-opacity` | `0.55` | Opacity of the grouped `list` or `tile-groups` while the `group-overview` is open |
| `--wmp-playlist-cover-gap` | `0px` | Space between the tiles of a `playlist-cover` |
| `--wmp-playlist-cover-slide-duration` | `1.2s` | How long a new song cover slides into its tile; calm on purpose, as nobody waits for it |
| `--wmp-playlist-cover-slide-easing` | `cubic-bezier(0.33, 0, 0, 1)` | Easing of the slide: fast at the edge, settling softly |
| `--wmp-playlist-cover-fade-duration` | `1.2s` | How long the new song cover fades in with `prefers-reduced-motion: reduce` (the base keeps this fade, as it keeps the short fades of menus and dialogs) |

- **Tuning:** set the variables on `:root`, for example slower menus and dialogs with `--wmp-motion-duration-medium: 220ms`, or a springy easing with `--wmp-motion-easing-enter: cubic-bezier(0.3, 1.35, 0.5, 1)`. Keep the durations short (roughly 120 to 250 ms), so the interface never waits for its animations.
- **Switching off:** `--wmp-motion-duration-fast`, `-medium` and `-slow` of `0s` switch the motion of the base off; `--wmp-motion-press-scale: 1` keeps pressed elements in place.
- **Own transitions:** the base sets `transition-property`, `transition-duration` and `transition-timing-function` (and `animation` for pages and lists); a `transition` or `animation` of the theme on the same part replaces them. Use the variables in them as well, so the theme stays consistent, and keep the properties of the base the theme still wants, for example `scale` for the press of buttons and tiles. A theme that sets `opacity` or `scale` on `context-menu` or `dialog` should do so only while they are open (`:popover-open`, `[open]`), otherwise it hides their fade.
- **Reduced motion:** with `prefers-reduced-motion: reduce` nothing moves or grows: the base sets `--wmp-motion-scale` and `--wmp-motion-press-scale` to `1` with a priority no theme overrides, ends every transition and animation at once and keeps only short fades of `--wmp-motion-duration-fade` for menus, dialogs, the drawer (which fades instead of sliding) and pages. Movements of the theme itself need a `@media (prefers-reduced-motion: reduce)` rule of the theme as well, as in all shipped themes.
- The screenshots of the [regression](#regression) are taken with reduced motion and with animations stopped, so the motion never shows up in them; the tiles of playlist covers do not change while they are taken.

### Runtime variables

The app sets these variables on single elements. Themes can read them, but never set them.

| Variable | Set on | Value |
|---|---|---|
| `--wmp-slider-value` | `slider` | Position of the value between 0 and 1 |
| `--wmp-tree-level` | `tree-item` | Level of the node, starting at 1 |
| `--wmp-menu-x` | `context-menu`, `device-picker` | Horizontal position in pixels |
| `--wmp-menu-y` | `context-menu`, `device-picker` | Vertical position in pixels |
| `--wmp-menu-max-height` | `context-menu` and `device-picker` with `data-placement="above"` (`device-picker` also `below`) | The room above (below) the button that opens it, in pixels: the most the menu may take |
| `--wmp-menu-anchor-width` | `context-menu` with `data-placement="above"` | Width of the button that opens it, in pixels |
| `--wmp-profile-color` | `avatar` | Color of the profile as `#rrggbb` |
| `--wmp-swatch-color` | `color-swatch` | Color of the swatch as `#rrggbb` |
| `--wmp-progress-value` | `progress`, `recap-progress-segment` | Share of the work done between 0 and 1 (0 while indeterminate); on a `recap-progress-segment` the share of the time of its section that has run |
| `--wmp-meter-value` | `meter` | Share of the range between 0 and 1 |
| `--wmp-bar-value` | `chart-bar` | Height of the bar as share of the highest bar of its chart, between 0 and 1 |
| `--wmp-agreement` | `online-match` | Agreement of the match with the song or album between 0 and 1 |
| `--wmp-piece-start` | `song-strip-piece` | Start of the part of the song in the file, as a share of the file between 0 and 1 |
| `--wmp-piece-length` | `song-strip-piece` | Length of the part of the song, as a share of the file between 0 and 1 |
| `--wmp-playhead` | `song-strip-playhead` | Position of the preview, as a share of the file between 0 and 1 |
| `--wmp-video-aspect-ratio` | `video-stage` | Width divided by the height of the picture of the video, for example `1.7778` or `0.5625`; missing while the video has not loaded its size |
| `--wmp-video-ambient-color` | `video-ambient` | Average color of the picture of the video, for example `rgb(31 92 160)`, read once per video while the `video-ambient` is `static` (reduced motion); missing in the other states and without a picture |
| `--wmp-line-progress` | the active `lyrics-line` | Share of the line that has passed, between 0 and 1, updated with every frame while the music plays |
| `--wmp-word-progress` | the active `lyrics-word` | Share of the word that has passed, between 0 and 1, updated with every frame while the music plays |
| `--wmp-item-count` | `segmented-control`, `theme-picker`, `tabs`, `bottom-nav`, `admin-nav`, `recap-nav`, `tree`, `color-picker`, `avatar-presets`, `rating`, `playlist-cover`, `lyrics`, `online-matches`, `device-list` | Number of entries of the group: `segment`s, `theme-option`s, `tab`s, `bottom-nav-item`s, `admin-nav-item`s, visible `tree-item`s, `color-swatch`es, `avatar-preset`s, `rating-star`s, song covers of a `playlist-cover`, `lyrics-line`s or `online-match`es |
| `--wmp-active-index` | the same, except `playlist-cover` | Index of the active entry, starting at 0: the checked `segment` or `theme-option`, the `tab`, `bottom-nav-item` or `admin-nav-item` of the current page, the `tree-item` of the current page among the visible items, the selected `color-swatch`, the chosen `avatar-preset`, the `rating-star` of the rating, the current `lyrics-line` of synchronized lyrics or the selected `online-match`; `-1` without one |
| `--wmp-indicator-x` | `segmented-control`, `theme-picker`, `tabs`, `bottom-nav`, `admin-nav`, `recap-nav`, `tree`, `color-picker`, `avatar-presets`, `online-matches`, `device-list` | Distance of the active entry from the left edge of the group (including its scrolled distance), in pixels, for example `84.5px`; `0px` without one |
| `--wmp-indicator-y` | the same | Distance of the active entry from the top edge of the group (including its scrolled distance), in pixels; `0px` without one |
| `--wmp-indicator-width` | the same | Width of the active entry in pixels; `0px` without one or while it is hidden, for example in a collapsed node of the tree |
| `--wmp-indicator-height` | the same | Height of the active entry in pixels; `0px` without one or while it is hidden |
| `--wmp-crop-scale` | `avatar-crop` | Width of the chosen picture in widths of `avatar-crop-frame`, at least 1, for example `2.5` |
| `--wmp-crop-x` | `avatar-crop` | Distance of the left edge of the picture from the left edge of the frame, in widths of the frame (the base moves the picture by minus this value), for example `0.75` |
| `--wmp-crop-y` | `avatar-crop` | The same for the top edge, in heights of the (square) frame |
| `--wmp-cover-color` | root element | Dominant color of the cover of the current song, for example `rgb(31 92 160)`; missing without a current song or cover (see [Cover color](#cover-color)) |
| `--wmp-cover-color-contrast` | root element | `#000000` or `#ffffff`, the one with the higher contrast on `--wmp-cover-color`; missing with it |
| `--wmp-marquee-distance` | `marquee` | How far a text too long for its place moves to show its end, in pixels, for example `86px`; `0px` when it fits |
| `--wmp-marquee-duration` | `marquee` | How long it scrolls over that distance, for example `2867ms`; `0ms` when it fits |
| `--wmp-swipe-offset` | `transport` | How far the full-screen player is swiped down, in pixels; `0px` while it is not; while it leaves the screen its height |
| `--wmp-swipe-progress` | `transport` | The same as share of the height of the player, between 0 and 1 |
| `--wmp-swipe-duration` | `transport` | Duration of the movement after the finger let go (`settling` or `dismissing`), for example `180ms`: snapping back takes `250ms`, leaving the screen the rest of the way at the speed of the finger, between `80ms` and `300ms`; `0ms` with reduced motion |
| `--wmp-resume-notice-space` | `app` | How far `resume-notice` reaches above the top edge of `transport` (its height and its margin), in pixels; `0px` without the notice, while it is hidden (for example in the full-screen player) or when the theme shows it below that edge. The base gives `resume-notice-space` this height |

## Icons

Icons are masks. Every icon consists of two elements:

```html
<span data-part="icon" data-icon="play" aria-hidden="true">
    <span data-part="icon-glyph"></span>
</span>
```

- `icon-glyph` is masked with the SVG file of the slot (`mask-image`) and filled with `--wmp-icon-fill`. Only the shape of the SVG counts, never its color; semi-transparent layers (for example the back layer of duotone icons) appear as lighter shades of the fill. The fill can be a color or a gradient.
- `--wmp-icon-fill` is inherited, so an area can fill all of its icons, for example `[data-part="sidebar"] { --wmp-icon-fill: ... }`. Buttons (`button` and `a` with `data-variant`) are the exception: the base sets `--wmp-icon-fill: currentColor` on them, so their icons take the text color of the button and stay visible on any button background, for example the white symbol on the blue primary button. A theme that wants another fill for buttons sets `--wmp-icon-fill` on the buttons themselves (for example `[data-part="transport"] [data-variant]`) or on their `icon`.
- Such a fill reaches the disabled buttons and menu entries of the area as well, and a color a theme gives the buttons of an area overrides the disabled text color of the base the same way. Disabled buttons and entries are greyed out together with their icons, so a theme that colors the buttons or icons of an area gives the disabled ones the disabled color too (or dims them, for example with `opacity`), for example `[data-part="context-menu"] [data-part="menu-item"]:disabled > [data-part="icon"] { --wmp-icon-fill: var(--wmp-color-text-disabled); }`. Shipped themes that fill areas this way do it in their section "Disabled buttons and menu entries".
- Glow and shadow belong on the wrapper `icon`, for example `filter: drop-shadow(0 0 4px #4aa8ff)`. On `icon-glyph`, the mask would cut them off.
- A theme exchanges a graphic with the slot variable `--wmp-icon-<slot>`, for example `--wmp-icon-play: url('/themes/example/images/play.svg')`. Use longhand mask properties if a theme sets its own masks.

The defaults are icons of [Phosphor Icons](https://phosphoricons.com) (MIT) under `/icons/phosphor/<style>/`. The style follows the area: `fill` in dark areas and toolbars, `duotone` in the sidebar, `regular` for small hints in the content, in menus and dialogs. Slots marked as reserved are part of the API but not used yet.

| Slot | Variable | Default file | Area |
|---|---|---|---|
| `back` | `--wmp-icon-back` | `/icons/phosphor/fill/arrow-left-fill.svg` | Header |
| `forward` | `--wmp-icon-forward` | `/icons/phosphor/fill/arrow-right-fill.svg` | Header |
| `tab-indicator` | `--wmp-icon-tab-indicator` | `/icons/phosphor/fill/caret-down-fill.svg` | Header |
| `menu` | `--wmp-icon-menu` | `/icons/phosphor/fill/list-fill.svg` | Header |
| `home` | `--wmp-icon-home` | `/icons/phosphor/fill/house-fill.svg` | Tabs, bottom navigation |
| `now-playing` | `--wmp-icon-now-playing` | `/icons/phosphor/fill/music-notes-fill.svg` | Tabs, bottom navigation |
| `library` | `--wmp-icon-library` | `/icons/phosphor/fill/books-fill.svg` | Tabs, bottom navigation |
| `playlists` | `--wmp-icon-playlists` | `/icons/phosphor/fill/playlist-fill.svg` | Tabs, bottom navigation |
| `review-inbox` | `--wmp-icon-review-inbox` | `/icons/phosphor/fill/tray-fill.svg` | Header (review inbox, admins only) |
| `breadcrumb-root` | `--wmp-icon-breadcrumb-root` | `/icons/phosphor/fill/music-notes-fill.svg` | Toolbar |
| `breadcrumb-separator` | `--wmp-icon-breadcrumb-separator` | `/icons/phosphor/fill/caret-right-fill.svg` | Toolbar |
| `view-tiles` | `--wmp-icon-view-tiles` | `/icons/phosphor/fill/squares-four-fill.svg` | Toolbar (reserved) |
| `view-details` | `--wmp-icon-view-details` | `/icons/phosphor/fill/rows-fill.svg` | Toolbar |
| `view-grouped` | `--wmp-icon-view-grouped` | `/icons/phosphor/regular/stack.svg` | Toolbar (entry `view-grouped` of the view menu of `view-switch`) |
| `view-list` | `--wmp-icon-view-list` | `/icons/phosphor/regular/list-dashes.svg` | Toolbar (entry `view-list` of the view menu of `view-switch`) |
| `sort` | `--wmp-icon-sort` | `/icons/phosphor/fill/sort-ascending-fill.svg` | Toolbar |
| `dropdown` | `--wmp-icon-dropdown` | `/icons/phosphor/fill/caret-down-fill.svg` | Toolbar |
| `search` | `--wmp-icon-search` | `/icons/phosphor/fill/magnifying-glass-fill.svg` | Toolbar |
| `clear` | `--wmp-icon-clear` | `/icons/phosphor/fill/x-fill.svg` | Toolbar |
| `tree-playlists` | `--wmp-icon-tree-playlists` | `/icons/phosphor/duotone/playlist-duotone.svg` | Sidebar |
| `tree-create-playlist` | `--wmp-icon-tree-create-playlist` | `/icons/phosphor/duotone/list-plus-duotone.svg` | Sidebar |
| `tree-library` | `--wmp-icon-tree-library` | `/icons/phosphor/duotone/books-duotone.svg` | Sidebar |
| `tree-recently-added` | `--wmp-icon-tree-recently-added` | `/icons/phosphor/duotone/clock-counter-clockwise-duotone.svg` | Sidebar |
| `tree-artists` | `--wmp-icon-tree-artists` | `/icons/phosphor/duotone/microphone-stage-duotone.svg` | Sidebar |
| `tree-albums` | `--wmp-icon-tree-albums` | `/icons/phosphor/duotone/vinyl-record-duotone.svg` | Sidebar |
| `tree-songs` | `--wmp-icon-tree-songs` | `/icons/phosphor/duotone/music-note-duotone.svg` | Sidebar |
| `tree-genres` | `--wmp-icon-tree-genres` | `/icons/phosphor/duotone/guitar-duotone.svg` | Sidebar |
| `tree-years` | `--wmp-icon-tree-years` | `/icons/phosphor/duotone/calendar-blank-duotone.svg` | Sidebar |
| `tree-recently-played` | `--wmp-icon-tree-recently-played` | `/icons/phosphor/duotone/headphones-duotone.svg` | Sidebar |
| `tree-playlist` | `--wmp-icon-tree-playlist` | `/icons/phosphor/duotone/music-notes-simple-duotone.svg` | Sidebar (each playlist of the profile) |
| `tree-smart-playlist` | `--wmp-icon-tree-smart-playlist` | `/icons/phosphor/duotone/magic-wand-duotone.svg` | Sidebar (each smart playlist of the profile) |
| `tree-favorites` | `--wmp-icon-tree-favorites` | `/icons/phosphor/duotone/heart-duotone.svg` | Sidebar |
| `tree-recap` | `--wmp-icon-tree-recap` | `/icons/phosphor/duotone/sparkle-duotone.svg` | Sidebar (the recap) |
| `tree-statistics` | `--wmp-icon-tree-statistics` | `/icons/phosphor/duotone/chart-bar-duotone.svg` | Sidebar (the statistics below the recap) |
| `tree-shared-recaps` | `--wmp-icon-tree-shared-recaps` | `/icons/phosphor/duotone/users-three-duotone.svg` | Sidebar (the shared recaps below the recap) |
| `tree-streaming` | `--wmp-icon-tree-streaming` | `/icons/phosphor/duotone/broadcast-duotone.svg` | Sidebar (the streaming services, only when the profile set one up) |
| `tree-streaming-service` | `--wmp-icon-tree-streaming-service` | `/icons/phosphor/duotone/waveform-duotone.svg` | Sidebar (Spotify and Apple Music below the streaming services) |
| `tree-expand` | `--wmp-icon-tree-expand` | `/icons/phosphor/regular/plus-square.svg` | Sidebar |
| `tree-collapse` | `--wmp-icon-tree-collapse` | `/icons/phosphor/regular/minus-square.svg` | Sidebar |
| `sidebar-collapse` | `--wmp-icon-sidebar-collapse` | `/icons/phosphor/duotone/caret-double-left-duotone.svg` | Sidebar |
| `sidebar-expand` | `--wmp-icon-sidebar-expand` | `/icons/phosphor/duotone/caret-double-right-duotone.svg` | Sidebar |
| `has-video` | `--wmp-icon-has-video` | `/icons/phosphor/regular/video-camera.svg` | Content |
| `group-jump` | `--wmp-icon-group-jump` | `/icons/phosphor/regular/squares-four.svg` | Content: after the name of a group in `btn-group-jump` |
| `info` | `--wmp-icon-info` | `/icons/phosphor/regular/info.svg` | Content |
| `cover-placeholder` | `--wmp-icon-cover-placeholder` | `/icons/phosphor/fill/music-notes-fill.svg` | Content |
| `admin-library` | `--wmp-icon-admin-library` | `/icons/phosphor/regular/folder-open.svg` | Content (administration) |
| `admin-jobs` | `--wmp-icon-admin-jobs` | `/icons/phosphor/regular/clock-clockwise.svg` | Content (administration) |
| `admin-cache` | `--wmp-icon-admin-cache` | `/icons/phosphor/regular/hard-drives.svg` | Content (administration) |
| `admin-transcoding` | `--wmp-icon-admin-transcoding` | `/icons/phosphor/regular/film-reel.svg` | Content (administration) |
| `admin-backups` | `--wmp-icon-admin-backups` | `/icons/phosphor/regular/database.svg` | Content (administration) |
| `admin-themes` | `--wmp-icon-admin-themes` | `/icons/phosphor/regular/palette.svg` | Content (administration) |
| `admin-files` | `--wmp-icon-admin-files` | `/icons/phosphor/regular/files.svg` | Content (administration) |
| `admin-review` | `--wmp-icon-admin-review` | `/icons/phosphor/regular/tray.svg` | Content (administration) |
| `admin-checks` | `--wmp-icon-admin-checks` | `/icons/phosphor/regular/stethoscope.svg` | Content (administration) |
| `admin-wanted` | `--wmp-icon-admin-wanted` | `/icons/phosphor/regular/list-magnifying-glass.svg` | Content (link to the wanted songs in the review inbox) |
| `admin-organize` | `--wmp-icon-admin-organize` | `/icons/phosphor/regular/tree-structure.svg` | Content (administration) |
| `own-album` | `--wmp-icon-own-album` | `/icons/phosphor/regular/vinyl-record.svg` | Content (an own album without cover in `own-album-item` and `cover-drop`) |
| `path-arrow` | `--wmp-icon-path-arrow` | `/icons/phosphor/regular/arrow-right.svg` | Content (before the new path in `path-route`) |
| `path-separator` | `--wmp-icon-path-separator` | `/icons/phosphor/regular/caret-right.svg` | Content (between the folders of a path in `path-separator`) |
| `organize-conflict` | `--wmp-icon-organize-conflict` | `/icons/phosphor/regular/warning.svg` | Content (the conflict of an `organize-item`) |
| `organize-warning` | `--wmp-icon-organize-warning` | `/icons/phosphor/regular/warning-circle.svg` | Content (a warning of an `organize-item`) |
| `tags-missing` | `--wmp-icon-tags-missing` | `/icons/phosphor/regular/warning.svg` | Content (review inbox) |
| `rule-unlinked` | `--wmp-icon-rule-unlinked` | `/icons/phosphor/regular/link-break.svg` | Content (a rule of a smart playlist whose artist, album or genre is not in the library, in `smart-summary-note`) |
| `wanted-song` | `--wmp-icon-wanted-song` | `/icons/phosphor/regular/file-dashed.svg` | Content (a wanted song without file in a playlist and in the import of playlists) |
| `wanted-declined` | `--wmp-icon-wanted-declined` | `/icons/phosphor/regular/warning-circle.svg` | Content (a wanted song marked as "will not be added") |
| `possible-match` | `--wmp-icon-possible-match` | `/icons/phosphor/regular/arrows-left-right.svg` | Content (a wanted song the library may have under other tags) |
| `protected-file` | `--wmp-icon-protected-file` | `/icons/phosphor/regular/lock.svg` | Content (a copy-protected file in the review inbox) |
| `album` | `--wmp-icon-album` | `/icons/phosphor/fill/vinyl-record-fill.svg` | Content (library: tiles and pages without a cover) |
| `artist` | `--wmp-icon-artist` | `/icons/phosphor/fill/microphone-stage-fill.svg` | Content (library: tiles and pages without a cover) |
| `genre` | `--wmp-icon-genre` | `/icons/phosphor/fill/guitar-fill.svg` | Content (library: tiles and pages without a cover) |
| `mood` | `--wmp-icon-mood` | `/icons/phosphor/fill/smiley-fill.svg` | Content (library: the page of a mood) |
| `radio` | `--wmp-icon-radio` | `/icons/phosphor/fill/radio-fill.svg` | Content (home page: the button of the personal radio and the chips of the radios; queue: `stop-radio`) |
| `year` | `--wmp-icon-year` | `/icons/phosphor/fill/calendar-blank-fill.svg` | Content (library: tiles and pages without a cover) |
| `playlist` | `--wmp-icon-playlist` | `/icons/phosphor/fill/playlist-fill.svg` | Content (playlists without any cover) |
| `smart-playlist` | `--wmp-icon-smart-playlist` | `/icons/phosphor/fill/magic-wand-fill.svg` | Content (`tile-badge` of smart playlists and smart playlists without any cover) |
| `recently-played` | `--wmp-icon-recently-played` | `/icons/phosphor/fill/headphones-fill.svg` | Content (tile and page of "Recently played") |
| `drag-handle` | `--wmp-icon-drag-handle` | `/icons/phosphor/regular/dots-six-vertical.svg` | Content (`drag-handle` of playlist entries) |
| `artist-remove` | `--wmp-icon-artist-remove` | `/icons/phosphor/regular/x.svg` | Content (the `button` `remove` of an `artist-token`) |
| `artist-match` | `--wmp-icon-artist-match` | `/icons/phosphor/regular/microphone-stage.svg` | Content (an `artist-suggestion` from the library) |
| `artist-new` | `--wmp-icon-artist-new` | `/icons/phosphor/regular/plus.svg` | Content (the `artist-suggestion` that adds the typed text as a new artist) |
| `alias-remove` | `--wmp-icon-alias-remove` | `/icons/phosphor/regular/x.svg` | Content (the `button` `remove-alias` of an `alias`) |
| `track` | `--wmp-icon-track` | `/icons/phosphor/fill/music-note-fill.svg` | Content (tiles of songs without cover) |
| `favorite` | `--wmp-icon-favorite` | `/icons/phosphor/fill/heart-fill.svg` | Content (`btn-favorite` of a favorite) |
| `favorite-off` | `--wmp-icon-favorite-off` | `/icons/phosphor/regular/heart.svg` | Content (`btn-favorite` of anything else) |
| `dislike` | `--wmp-icon-dislike` | `/icons/phosphor/fill/thumbs-down-fill.svg` | Content (`btn-dislike` of a song with the thumbs down) |
| `dislike-off` | `--wmp-icon-dislike-off` | `/icons/phosphor/regular/thumbs-down.svg` | Content (`btn-dislike` of any other song) |
| `rating-star` | `--wmp-icon-rating-star` | `/icons/phosphor/fill/star-fill.svg` | Content (`rating-star` up to the rating) |
| `rating-star-off` | `--wmp-icon-rating-star-off` | `/icons/phosphor/regular/star.svg` | Content (the other `rating-star`s) |
| `fullscreen` | `--wmp-icon-fullscreen` | `/icons/phosphor/fill/corners-out-fill.svg` | Content (`btn-fullscreen` of the video and the visualization) |
| `exit-fullscreen` | `--wmp-icon-exit-fullscreen` | `/icons/phosphor/fill/corners-in-fill.svg` | Content (`btn-fullscreen` in full screen) |
| `video-seek-backward` | `--wmp-icon-video-seek-backward` | `/icons/phosphor/fill/rewind-fill.svg` | Content (`video-seek` while it jumps back) |
| `video-seek-forward` | `--wmp-icon-video-seek-forward` | `/icons/phosphor/fill/fast-forward-fill.svg` | Content (`video-seek` while it jumps forward) |
| `preset-previous` | `--wmp-icon-preset-previous` | `/icons/phosphor/fill/caret-left-fill.svg` | Content (`btn-preset-previous` of the visualization) |
| `preset-next` | `--wmp-icon-preset-next` | `/icons/phosphor/fill/caret-right-fill.svg` | Content (`btn-preset-next` of the visualization) |
| `auto-change` | `--wmp-icon-auto-change` | `/icons/phosphor/fill/timer-fill.svg` | Content (`btn-auto-change` of the visualization) |
| `color-scheme` | `--wmp-icon-color-scheme` | `/icons/phosphor/fill/palette-fill.svg` | Content (`btn-color-scheme-picker` of the visualization) |
| `item-menu` | `--wmp-icon-item-menu` | `/icons/phosphor/fill/dots-three-outline-fill.svg` | Content (`btn-item-menu`) |
| `recap` | `--wmp-icon-recap` | `/icons/phosphor/regular/sparkle.svg` | Content (`recap-nav-item` `recap`) |
| `statistics` | `--wmp-icon-statistics` | `/icons/phosphor/regular/chart-bar.svg` | Content (`recap-nav-item` `statistics`) |
| `shared-recaps` | `--wmp-icon-shared-recaps` | `/icons/phosphor/regular/users-three.svg` | Content (`recap-nav-item` `shared-recaps`) |
| `recap-previous` | `--wmp-icon-recap-previous` | `/icons/phosphor/fill/caret-left-fill.svg` | Content (`btn-recap-previous`) |
| `recap-next` | `--wmp-icon-recap-next` | `/icons/phosphor/fill/caret-right-fill.svg` | Content (`btn-recap-next`) |
| `shuffle` | `--wmp-icon-shuffle` | `/icons/phosphor/fill/shuffle-fill.svg` | Transport |
| `repeat` | `--wmp-icon-repeat` | `/icons/phosphor/fill/repeat-fill.svg` | Transport |
| `repeat-one` | `--wmp-icon-repeat-one` | `/icons/phosphor/fill/repeat-once-fill.svg` | Transport |
| `crossfade` | `--wmp-icon-crossfade` | `/icons/phosphor/fill/intersect-fill.svg` | Transport |
| `autoplay` | `--wmp-icon-autoplay` | `/icons/phosphor/fill/infinity-fill.svg` | Transport |
| `stop` | `--wmp-icon-stop` | `/icons/phosphor/fill/stop-fill.svg` | Transport |
| `previous` | `--wmp-icon-previous` | `/icons/phosphor/fill/skip-back-fill.svg` | Transport |
| `play` | `--wmp-icon-play` | `/icons/phosphor/fill/play-fill.svg` | Transport |
| `pause` | `--wmp-icon-pause` | `/icons/phosphor/fill/pause-fill.svg` | Transport |
| `next` | `--wmp-icon-next` | `/icons/phosphor/fill/skip-forward-fill.svg` | Transport |
| `volume` | `--wmp-icon-volume` | `/icons/phosphor/fill/speaker-high-fill.svg` | Transport |
| `muted` | `--wmp-icon-muted` | `/icons/phosphor/fill/speaker-x-fill.svg` | Transport |
| `compact` | `--wmp-icon-compact` | `/icons/phosphor/fill/corners-in-fill.svg` | Transport |
| `expand-player` | `--wmp-icon-expand-player` | `/icons/phosphor/fill/corners-out-fill.svg` | Transport |
| `equalizer` | `--wmp-icon-equalizer` | `/icons/phosphor/fill/faders-fill.svg` | Transport |
| `sleep-timer` | `--wmp-icon-sleep-timer` | `/icons/phosphor/fill/moon-fill.svg` | Transport |
| `cast` | `--wmp-icon-cast` | `/icons/phosphor/fill/screencast-fill.svg` | Transport |
| `resume-device` | `--wmp-icon-resume-device` | `/icons/phosphor/fill/devices-fill.svg` | Transport |
| `devices` | `--wmp-icon-devices` | `/icons/phosphor/fill/devices-fill.svg` | Transport (`btn-devices`) |
| `collapse-player` | `--wmp-icon-collapse-player` | `/icons/phosphor/fill/caret-down-fill.svg` | Transport |
| `settings` | `--wmp-icon-settings` | `/icons/phosphor/regular/gear-six.svg` | Menus and dialogs |
| `keyboard-shortcuts` | `--wmp-icon-keyboard-shortcuts` | `/icons/phosphor/regular/keyboard.svg` | Menus and dialogs (overview of the keyboard shortcuts in the profile menu) |
| `profile` | `--wmp-icon-profile` | `/icons/phosphor/regular/user-circle.svg` | Menus and dialogs |
| `switch-profile` | `--wmp-icon-switch-profile` | `/icons/phosphor/regular/user-switch.svg` | Menus and dialogs |
| `manage-profiles` | `--wmp-icon-manage-profiles` | `/icons/phosphor/regular/users.svg` | Menus and dialogs, administration |
| `administration` | `--wmp-icon-administration` | `/icons/phosphor/regular/wrench.svg` | Menus and dialogs |
| `scan` | `--wmp-icon-scan` | `/icons/phosphor/regular/arrows-clockwise.svg` | Menus and dialogs |
| `run-job` | `--wmp-icon-run-job` | `/icons/phosphor/regular/play.svg` | Menus and dialogs |
| `backup` | `--wmp-icon-backup` | `/icons/phosphor/regular/floppy-disk.svg` | Menus and dialogs |
| `edit` | `--wmp-icon-edit` | `/icons/phosphor/regular/pencil-simple.svg` | Menus and dialogs |
| `delete` | `--wmp-icon-delete` | `/icons/phosphor/regular/trash.svg` | Menus and dialogs |
| `merge-songs` | `--wmp-icon-merge-songs` | `/icons/phosphor/regular/arrows-merge.svg` | Content (`button` `merge-tracks` of a possible duplicate, `confirm-merge-tracks` of the `dialog` `merge-tracks`) |
| `split-song` | `--wmp-icon-split-song` | `/icons/phosphor/regular/arrows-split.svg` | Content (`button` `split-track` on the page of a song and of a song of the review inbox, `confirm-split-track` of the `dialog` `split-track`) |
| `mark-distinct` | `--wmp-icon-mark-distinct` | `/icons/phosphor/regular/not-equals.svg` | Content (`button` `mark-distinct` of a possible duplicate) |
| `unmark-distinct` | `--wmp-icon-unmark-distinct` | `/icons/phosphor/regular/arrow-counter-clockwise.svg` | Content (`button` `unmark-distinct` of a song marked as "not the same song") |
| `add` | `--wmp-icon-add` | `/icons/phosphor/regular/plus.svg` | Menus and dialogs |
| `view-video` | `--wmp-icon-view-video` | `/icons/phosphor/regular/film-strip.svg` | Content (`btn-view-video`) |
| `view-visualization` | `--wmp-icon-view-visualization` | `/icons/phosphor/regular/waveform.svg` | Content (`btn-view-visualization`, `visualization`) |
| `view-cover` | `--wmp-icon-view-cover` | `/icons/phosphor/regular/image.svg` | Content (`btn-view-cover`) |
| `view-lyrics` | `--wmp-icon-view-lyrics` | `/icons/phosphor/regular/subtitles.svg` | Content (`segment` `lyrics` of `stage-actions`) |
| `download-lyrics` | `--wmp-icon-download-lyrics` | `/icons/phosphor/regular/cloud-arrow-down.svg` | Content (`button` `download-lyrics` on the page of a song) |
| `forget-lyrics-lookup` | `--wmp-icon-forget-lyrics-lookup` | `/icons/phosphor/regular/arrow-counter-clockwise.svg` | Content (`button` `forget-lyrics-lookup` on the page of a song, `button` `forget-lyrics-lookups` on the library page of the administration) |
| `search-online` | `--wmp-icon-search-online` | `/icons/phosphor/regular/globe-simple.svg` | Content (`button` `search-online` on the page of a song or album) |
| `copy` | `--wmp-icon-copy` | `/icons/phosphor/regular/copy.svg` | Content (`button` `copy` of a `guide-value`) |
| `test-service` | `--wmp-icon-test-service` | `/icons/phosphor/regular/plugs-connected.svg` | Content (`button` `test` of a `service-item` and of a `scrobble-item`) |
| `image-drop` | `--wmp-icon-image-drop` | `/icons/phosphor/regular/image-square.svg` | Content (`image-source`) |
| `load-image` | `--wmp-icon-load-image` | `/icons/phosphor/regular/link-simple.svg` | Content (`button` `load-image` in `image-url`) |
| `upload` | `--wmp-icon-upload` | `/icons/phosphor/regular/upload-simple.svg` | Content (`button` `upload-theme` and `replace` on the theme page of the administration) |
| `import-playlist` | `--wmp-icon-import-playlist` | `/icons/phosphor/regular/file-arrow-up.svg` | Playlist overview and import of playlists |
| `confirm-match` | `--wmp-icon-confirm-match` | `/icons/phosphor/regular/link.svg` | Wanted songs (confirm a possible match) |
| `dismiss-match` | `--wmp-icon-dismiss-match` | `/icons/phosphor/regular/x.svg` | Wanted songs (dismiss a possible match) |
| `decline-wanted` | `--wmp-icon-decline-wanted` | `/icons/phosphor/regular/prohibit.svg` | Wanted songs ("Will not be added") |
| `restore-wanted` | `--wmp-icon-restore-wanted` | `/icons/phosphor/regular/arrow-counter-clockwise.svg` | Wanted songs ("Wanted again") |
| `reset-device-theme` | `--wmp-icon-reset-device-theme` | `/icons/phosphor/regular/arrow-counter-clockwise.svg` | Settings: a device shows the theme of the profile again |
| `detail-back` | `--wmp-icon-detail-back` | `/icons/phosphor/regular/arrow-left.svg` | Menus and dialogs |
| `review-done` | `--wmp-icon-review-done` | `/icons/phosphor/regular/check-circle.svg` | Review inbox |
| `review-skip` | `--wmp-icon-review-skip` | `/icons/phosphor/regular/skip-forward.svg` | Review inbox |
| `review-previous` | `--wmp-icon-review-previous` | `/icons/phosphor/regular/caret-left.svg` | Review inbox |
| `review-next` | `--wmp-icon-review-next` | `/icons/phosphor/regular/caret-right.svg` | Review inbox |
| `review-select` | `--wmp-icon-review-select` | `/icons/phosphor/regular/check-square.svg` | Review inbox (selection mode) |
| `review-save` | `--wmp-icon-review-save` | `/icons/phosphor/regular/floppy-disk.svg` | Review inbox (save in the editor of several songs) |
| `go-to-album` | `--wmp-icon-go-to-album` | `/icons/phosphor/regular/vinyl-record.svg` | Menus and dialogs |
| `song-audio` | `--wmp-icon-song-audio` | `/icons/phosphor/regular/waveform.svg` | Song segments of a song (the audio file) |
| `song-video` | `--wmp-icon-song-video` | `/icons/phosphor/regular/film-strip.svg` | Song segments of a song (the video) |
| `song-segment-notice` | `--wmp-icon-song-segment-notice` | `/icons/phosphor/regular/warning.svg` | Song segments and review inbox (unsure or mismatching analysis) |
| `preview` | `--wmp-icon-preview` | `/icons/phosphor/regular/play.svg` | Song segments of a song (preview of the start or end) |
| `analyze-again` | `--wmp-icon-analyze-again` | `/icons/phosphor/regular/arrows-clockwise.svg` | Song segments of a song and the jobs page (analyze again) |
| `go-to-artist` | `--wmp-icon-go-to-artist` | `/icons/phosphor/regular/microphone-stage.svg` | Menus and dialogs |
| `watch-video` | `--wmp-icon-watch-video` | `/icons/phosphor/regular/monitor-play.svg` | Menus and dialogs |
| `show-files` | `--wmp-icon-show-files` | `/icons/phosphor/regular/files.svg` | Menus and dialogs |
| `rate` | `--wmp-icon-rate` | `/icons/phosphor/regular/star.svg` | Menus and dialogs |
| `submenu` | `--wmp-icon-submenu` | `/icons/phosphor/regular/caret-right.svg` | Menus and dialogs (`submenu-indicator`) |
| `play-now` | `--wmp-icon-play-now` | `/icons/phosphor/regular/play.svg` | Menus and dialogs |
| `play-next` | `--wmp-icon-play-next` | `/icons/phosphor/regular/queue.svg` | Menus and dialogs |
| `add-to-queue` | `--wmp-icon-add-to-queue` | `/icons/phosphor/regular/list-plus.svg` | Menus and dialogs |
| `add-to-playlist` | `--wmp-icon-add-to-playlist` | `/icons/phosphor/regular/playlist.svg` | Menus and dialogs |
| `remove-from-playlist` | `--wmp-icon-remove-from-playlist` | `/icons/phosphor/regular/minus-circle.svg` | Menus and dialogs |
| `create-smart-playlist` | `--wmp-icon-create-smart-playlist` | `/icons/phosphor/regular/magic-wand.svg` | Menus and dialogs (new smart playlist, templates) |
| `convert-playlist` | `--wmp-icon-convert-playlist` | `/icons/phosphor/regular/swap.svg` | Menus and dialogs (convert a smart playlist into a playlist) |
| `remove-rule` | `--wmp-icon-remove-rule` | `/icons/phosphor/regular/minus-circle.svg` | Content (`remove-rule` in `smart-rule`) |
| `change-cover` | `--wmp-icon-change-cover` | `/icons/phosphor/regular/image-square.svg` | Menus and dialogs |
| `edit-aliases` | `--wmp-icon-edit-aliases` | `/icons/phosphor/regular/tag.svg` | Menus and dialogs (the `button` `artist-aliases` in `detail-actions` of an artist) |
| `add-favorite` | `--wmp-icon-add-favorite` | `/icons/phosphor/regular/heart.svg` | Menus and dialogs |
| `remove-favorite` | `--wmp-icon-remove-favorite` | `/icons/phosphor/regular/heart-break.svg` | Menus and dialogs |
| `add-dislike` | `--wmp-icon-add-dislike` | `/icons/phosphor/regular/thumbs-down.svg` | Menus and dialogs |
| `remove-dislike` | `--wmp-icon-remove-dislike` | `/icons/phosphor/regular/thumbs-up.svg` | Menus and dialogs |
| `shuffle-play` | `--wmp-icon-shuffle-play` | `/icons/phosphor/regular/shuffle.svg` | Menus and dialogs |
| `start-radio` | `--wmp-icon-start-radio` | `/icons/phosphor/regular/radio.svg` | Menus (menu entry `start-radio` of songs, albums and artists) |
| `move-up` | `--wmp-icon-move-up` | `/icons/phosphor/regular/caret-up.svg` | Menus and dialogs |
| `move-down` | `--wmp-icon-move-down` | `/icons/phosphor/regular/caret-down.svg` | Menus and dialogs |
| `remove-from-queue` | `--wmp-icon-remove-from-queue` | `/icons/phosphor/regular/x.svg` | Menus and dialogs |
| `clear-queue` | `--wmp-icon-clear-queue` | `/icons/phosphor/regular/trash.svg` | Menus and dialogs |
| `close` | `--wmp-icon-close` | `/icons/phosphor/regular/x.svg` | Menus and dialogs |
| `reset` | `--wmp-icon-reset` | `/icons/phosphor/regular/arrow-counter-clockwise.svg` | Menus and dialogs |
| `has-pin` | `--wmp-icon-has-pin` | `/icons/phosphor/regular/lock.svg` | Content (`badge` `pin` of a profile on the admin page) |
| `reset-pin` | `--wmp-icon-reset-pin` | `/icons/phosphor/regular/lock-open.svg` | Menus and dialogs (removes the PIN of a profile on the admin page) |
| `change-avatar` | `--wmp-icon-change-avatar` | `/icons/phosphor/regular/user-circle.svg` | Menus and dialogs (changes the picture of a profile on the settings page, on the admin page and in the avatar dialog) |
| `save-picture` | `--wmp-icon-save-picture` | `/icons/phosphor/regular/export.svg` | Menus and dialogs (the `button` `save-picture` of the recap) |
| `save-video` | `--wmp-icon-save-video` | `/icons/phosphor/regular/video.svg` | Menus and dialogs (the `button` `save-video` of the recap) |
| `add-to-own-album` | `--wmp-icon-add-to-own-album` | `/icons/phosphor/regular/folder-simple-plus.svg` | Menus and dialogs (the menu entry `add-to-own-album`) |
| `organize-preview` | `--wmp-icon-organize-preview` | `/icons/phosphor/regular/eye.svg` | Menus and dialogs (the `button`s that compute a preview of an organization) |
| `organize-apply` | `--wmp-icon-organize-apply` | `/icons/phosphor/regular/folders.svg` | Menus and dialogs (the `button` `apply` of the preview dialog) |
| `organize-undo` | `--wmp-icon-organize-undo` | `/icons/phosphor/regular/arrow-u-up-left.svg` | Menus and dialogs (the `button` `undo` of an `organize-entry`) |
| `organize-automatic` | `--wmp-icon-organize-automatic` | `/icons/phosphor/regular/magic-wand.svg` | Menus and dialogs (an automatic move in the log and the songs of the queue of automatic organizing) |
| `restore-picture` | `--wmp-icon-restore-picture` | `/icons/phosphor/regular/clock-counter-clockwise.svg` | Menus and dialogs (the `button` `restore-picture` of a `picture-version`) |
| `restore-file` | `--wmp-icon-restore-file` | `/icons/phosphor/regular/arrow-u-up-left.svg` | Menus and dialogs (the `button` `restore-file` of a `trash-item`) |
| `import-files` | `--wmp-icon-import-files` | `/icons/phosphor/regular/upload-simple.svg` | Menus and dialogs (the `menu-item` `import` of the profile menu, `media-import-drop`) |
| `remove-import` | `--wmp-icon-remove-import` | `/icons/phosphor/regular/x.svg` | Menus and dialogs (the `button` `remove-import` of a `media-import-item`) |
| `restore-lyrics` | `--wmp-icon-restore-lyrics` | `/icons/phosphor/regular/clock-counter-clockwise.svg` | Content (the `button` `restore-lyrics` of a `lyrics-version` on the page of a song) |
| `organize-stop` | `--wmp-icon-organize-stop` | `/icons/phosphor/regular/stop-circle.svg` | Menus and dialogs (the `button` `stop` of `organize-progress`) |
| `device-desktop` | `--wmp-icon-device-desktop` | `/icons/phosphor/regular/desktop.svg` | Menus and dialogs: a computer in `device-list` and `known-devices` |
| `device-phone` | `--wmp-icon-device-phone` | `/icons/phosphor/regular/device-mobile.svg` | Menus and dialogs: a phone in `device-list` and `known-devices` |
| `device-tablet` | `--wmp-icon-device-tablet` | `/icons/phosphor/regular/device-tablet.svg` | Menus and dialogs: a tablet in `device-list` and `known-devices` |
| `device-tv` | `--wmp-icon-device-tv` | `/icons/phosphor/regular/television-simple.svg` | Menus and dialogs: a TV in `device-list` and `known-devices` |
| `device-watch` | `--wmp-icon-device-watch` | `/icons/phosphor/regular/watch.svg` | Menus and dialogs: a watch in `device-list` and `known-devices` |
| `device-other` | `--wmp-icon-device-other` | `/icons/phosphor/regular/speaker-hifi.svg` | Menus and dialogs: any other kind of device in `device-list` and `known-devices` |
| `remote-control` | `--wmp-icon-remote-control` | `/icons/phosphor/regular/broadcast.svg` | Menus and dialogs (`remote-control-toggle` in `device-picker`) |
| `own-music` | `--wmp-icon-own-music` | `/icons/phosphor/fill/music-notes-fill.svg` | Transport bar of a streaming service (`btn-own-music`) |
| `open-external` | `--wmp-icon-open-external` | `/icons/phosphor/regular/arrow-square-out.svg` | Content: the `link` `open-external` to the song at the streaming service |
| `sign-in` | `--wmp-icon-sign-in` | `/icons/phosphor/regular/sign-in.svg` | Buttons that connect or sign in to a streaming service |
| `sign-out` | `--wmp-icon-sign-out` | `/icons/phosphor/regular/sign-out.svg` | Buttons that disconnect or sign out of a streaming service |
| `profile-lock` | `--wmp-icon-profile-lock` | `/icons/phosphor/fill/lock-fill.svg` | Profile selection (`profile-lock` of a profile with a PIN) |
| `pin-delete` | `--wmp-icon-pin-delete` | `/icons/phosphor/fill/backspace-fill.svg` | Profile selection (`pin-key` `delete`) |
| `pin-submit` | `--wmp-icon-pin-submit` | `/icons/phosphor/fill/arrow-right-fill.svg` | Profile selection (`pin-key` `submit`) |

## Scrollbars

The base leaves the scrollbars to the browser and the theme: it sets no `scrollbar-color` and hides only the scrollbar of `lyrics-lines` (the synchronized lyrics scroll by themselves). A theme styles them in plain CSS, and its rules apply to every scrolling area at once: `sidebar`, `content`, `queue`, `queue-pane`, `lyrics`, the `dialog-body` and the long lists of `dialog`s, `context-menu`s, text areas and every other part that scrolls. Every shipped theme draws scrollbars after its model, with a mouse only.

- **Chrome, Edge and Safari** draw the parts of `::-webkit-scrollbar`: `::-webkit-scrollbar` itself (its `width` is the width of a vertical bar, its `height` the height of a horizontal one), `::-webkit-scrollbar-track` (and `::-webkit-scrollbar-track-piece`, the parts of the track before and after the thumb), `::-webkit-scrollbar-thumb`, `::-webkit-scrollbar-button` and `::-webkit-scrollbar-corner`, with the states `:hover` and `:active` and the pseudo-classes `:vertical`, `:horizontal`, `:decrement`, `:increment`, `:start`, `:end`, `:single-button` and `:double-button`. The buttons only show where a rule gives them `display: block`: `:vertical:start:decrement` and `:vertical:end:increment` put one arrow at each end, `:vertical:end:decrement` and `:vertical:end:increment` both arrows together at the end (Pinstripe). The parts take backgrounds (also several layers, gradients and pictures of the theme), borders, `border-radius`, inset `box-shadow`s and `margin` (of the track, to keep it clear of round corners), but no `mask`, `filter`, `transform` or `transition`. Custom properties work on the parts, so a theme can switch a color or the direction of a gradient (`:horizontal`) for one part and its state; arrows can be pictures of the theme or triangles of `conic-gradient`s.
- **Firefox** knows only `scrollbar-color` (the color of the thumb and of the track) and `scrollbar-width` (`auto`, `thin` or `none`). Chrome stops drawing the parts of an element as soon as one of the two is set on it, and `scrollbar-color` is inherited, so a theme sets them only where the parts are unknown, inside `@supports not selector(::-webkit-scrollbar)`.
- **Touch devices** keep the overlay scrollbars of the system: the theme puts all of its scrollbar rules into `@media (hover: hover) and (pointer: fine)`, a mouse or a touchpad. A test checks this for the shipped themes: the parts and the standard properties appear only there, and the standard properties only inside the `@supports` rule.

Example: rounded, bright scrollbars with buttons at both ends.

```css
@media (hover: hover) and (pointer: fine) {
    ::-webkit-scrollbar {
        width: 14px;
        height: 14px;
        background: #eef1f5;
    }

    ::-webkit-scrollbar-thumb {
        border: 3px solid transparent;
        border-radius: 7px;
        background: #9aa6b4 padding-box;
    }

    ::-webkit-scrollbar-thumb:hover {
        background-color: #7a8796;
    }

    ::-webkit-scrollbar-button:vertical:start:decrement,
    ::-webkit-scrollbar-button:vertical:end:increment {
        display: block;
        height: 14px;
        background: url('/themes/example/images/scroll-up.svg') center / 8px 8px no-repeat;
    }

    ::-webkit-scrollbar-button:vertical:end:increment {
        background-image: url('/themes/example/images/scroll-down.svg');
    }

    @supports not selector(::-webkit-scrollbar) {
        :root {
            scrollbar-color: #9aa6b4 #eef1f5;
        }
    }
}
```

The section "Scrollbars" of each shipped theme is a working example: Classic 9x with pixel arrows from SVG files and the bevels of the theme, Meadow with grip lines of gradients, Daylight and Midnight with arrows of `conic-gradient`s that turn into glass buttons under the pointer, Pinstripe with both arrows at the end, Skinned, Backstage, Petal and Encore without buttons, Accent and Clear Glass with slim thumbs on a clear track that widen under the pointer. The regression of the themes ([Regression](#regression)) checks the width of the scrollbars of every shipped theme on a scrolled list of songs and photographs a box with both bars at rest and with the pointer on its thumb.

## Rules

- `::before` and `::after` of all parts belong to the theme; the base never uses them.
- Labels are never removed. To hide a label visually, keep it for assistive technology:

    ```css
    [data-part='btn-play'] > [data-part='label'] {
        position: absolute;
        inline-size: 1px;
        block-size: 1px;
        overflow: hidden;
        clip-path: inset(50%);
        white-space: nowrap;
    }
    ```

    The base already does this for buttons with `data-variant="icon"` or `"round"`; they show their label as tooltip.
- Keep the focus outline (`:focus-visible`) visible; `--wmp-color-focus` sets its color.
- Put `:has()` only in the last compound of a selector, the element the rule styles: write `[data-part='content'] > [data-part='content-title']:has(~ [data-view='now-playing'])` or `[data-part='lyrics-note'] ~ [data-part='lyrics-lines']`, not `[data-part='content']:has(> [data-view='now-playing']) > [data-part='content-title']`. A `:has()` that another compound follows makes Chromium style every element of the page again whenever an element is added or removed anywhere, for example for each page of songs a list loads, so long lists stall for seconds. `:has()` looks at children, descendants and following siblings only; where the condition lies before the element or in another area, use a state of the app instead, for example `[data-part='app'][data-state~='sidebar-collapsed']`. The shipped themes are checked for this.
- Fonts: use fonts that are installed on the device or ship font files only under a license that allows it (see [Fonts of an uploaded theme](#fonts-of-an-uploaded-theme)).
- Graphics: only own graphics or graphics under a compatible license. No logos, icons or other assets of third-party products.
- Do not set `display` on `context-menu` or `dialog` without `:popover-open` or `[open]`, otherwise they stay visible when closed.

## Preview

The internal component overview shows all parts in all states, the icon slots and the app at mobile and desktop size side by side, with a switch for the theme and its variant. It is only available in the development server:

```bash
cd source/WaveMP.Web
npm run dev
```

Then open `http://localhost:5173/dev/components`.

### Theme previews

A theme preview is a development server that shows one theme, whatever the profile chose, serves `/assets/web` live (a saved `theme.css` shows on the next reload) and passes the API to a running WaveMP instance with a library, by default the development container (`docker compose -f docker-compose.dev.yml up -d --build`, `http://localhost:8080`). Each shipped theme has its own port, so several previews run at the same time:

| Theme | Port |
|---|---|
| `midnight` | 5200 |
| `meadow` | 5201 |
| `daylight` | 5202 |
| `accent` | 5203 |
| `pinstripe` | 5204 |
| `clear-glass` | 5205 |
| `classic-9x` | 5206 |
| `skinned` | 5207 |
| `backstage` | 5208 |
| `petal` | 5209 |
| `encore` | 5210 |

```bash
cd source/WaveMP.Web
npm run theme:preview -- accent                 # http://localhost:5203, until stopped
npm run theme:preview -- stop accent            # from another terminal
npm run theme:preview -- accent --service http://localhost:5080 --port 6003
```

The preview shows the variant of the color scheme of the browser (`prefers-color-scheme`); the developer tools of the browser switch it (Rendering, "Emulate CSS media feature prefers-color-scheme"). Select any profile on `/profiles`; the built-in admin also sees the administration.

## Checking a theme

The screenshot and contrast check of tests/WaveMP.E2E opens fixed views of the app with a profile of its own per theme and variant (filled with playlists, favorites and plays of the synthetic test media), takes a screenshot of each and checks the contrast:

- desktop (1280 by 800): `profiles`, `home`, `playlists` (the overview of the playlists, with the current entry on the first level of the sidebar), `album`, `artists`, `songs-menu` (the songs with an open context menu), `now-playing` (with the cover), `settings` (with the theme picker), `admin` (the transcoding page), `services` (the settings of services with a working and a failed key and an open guide), `shortcuts` (the overview of the keyboard shortcuts), `group-overview` (the quick jump over a long list of songs, with the letter bar and the current group),
- phone (Pixel 7): `phone-library`, `phone-now-playing`, `phone-settings`, each with the bottom navigation, `phone-services` (as `services`) and `phone-shortcuts` (the overview of the keyboard shortcuts). The regression also compares the bottom navigation of `phone-now-playing` on its own (`phone-now-playing-bottom-nav`).

The player of every view shows the same saved playback state: E2E Album, paused at the start of First Song. `phone-library` shows it as saved on another device, with the notice "Continue listening from". The menu of `songs-menu` reaches over the transport and casts its shadow on the time of the song. Before each view, the check sets this state for the profile of the theme through the API and waits until the player shows it; the pages never change it and nothing plays, so the screenshots depend neither on the views before, nor on earlier runs against the same instance, nor on how far a song got.

```bash
cd tests/WaveMP.E2E
npm ci && npx playwright install chromium     # once
npm run theme:screenshots -- --theme accent --base-url http://localhost:5203 --out ../../theme-screenshots
npm run theme:screenshots -- --theme accent --variant dark --views home,now-playing
npm run theme:screenshots -- --theme accent --preview      # also writes preview-<variant>.webp
npm run theme:contrast -- --theme accent --base-url http://localhost:5203
```

Without `--theme` all shipped themes are checked, without `--variant` all variants of a theme, without `--out` the screenshots go to `tests/WaveMP.E2E/theme-screenshots/<id>/<variant>/` (ignored by Git), next to a `contrast.txt`. The base URL is a theme preview or WaveMP itself (the profile then uses the theme from the registry).

### Contrast

Every text must reach the contrast of WCAG 2.2 AA against what is drawn behind it, also on gradients, glass and pictures: 4.5:1, large text (24px, or 18.66px bold) 3:1, icons 3:1. The check compares the color of each visible text and icon with the background at the pixels of its glyphs (a screenshot with and one without all texts and icons) and fails when fewer than 90 % of them reach the ratio; it lists each failure with its ratio, the text and the path of parts, for example:

```text
[album] 3.12:1 < 4.5:1  text "Play"  detail-info > detail-actions > button[play] > label  (rgb(255 255 255 / 100%))
```

Exempt like in WCAG are disabled controls and the logo, and also the initials of avatars (the profile chooses their color) and the placeholder glyphs of missing covers (decoration). Texts and icons filled with a gradient or picture cannot be measured; `contrast.txt` lists them for a manual check. Disabled and secondary content (for example the built-in admin with `--wmp-profile-secondary-opacity`) still needs 4.5:1 when it can be used. Text that a menu or dialog only partly covers, or that the edge of a scrolling area cuts off (the last row of tiles in `group-overview`, for example), is left out, but text in the shadow of an open menu is not: it needs the same ratio, so choose muted text colors with some margin (the time in the transport under the context menu of `songs-menu`, for example).

### Regression

`npm test` in tests/WaveMP.E2E runs the project `themes` after all other projects (the CI runs it in a job of its own against an instance of its own, with `E2E_GROUP=themes`): every shipped theme and variant, every view except `profiles`, with the contrast check and a comparison with the baselines in `tests/WaveMP.E2E/tests/themes/baselines`, and the scrollbars of every theme and variant (`tests/themes/scrollbars.spec.ts`, see [Scrollbars](#scrollbars)). Playwright starts Chromium with hidden scrollbars, so the views show none; only the scrollbar spec starts it with scrollbars. The baselines are taken in the Playwright image of the CI, so the comparison runs only in the CI (or with `E2E_VISUAL=1`) and only for views with a baseline; locally only the contrast is checked. After a change of a theme, take the baselines again in that image (needs Docker and a running WaveMP with the test media):

```bash
cd tests/WaveMP.E2E
npm run test:themes             # compare in the Playwright image of the CI
npm run test:themes:update      # take the baselines again
npm run test:themes:update -- --grep daylight   # only for the changed theme
```

Take the baselines again only for the theme you changed and compare all of them afterwards: a change in the baselines of another theme means the change reaches further than intended.

## Uploaded themes

Admins can install own themes without changing WaveMP: the page Administration > Themes uploads a theme package, and every profile can then choose the theme on the settings page. The same page downloads the template (also at `/api/v1/theme-template`): a complete example theme with a commented CSS file, a manifest and pictures to start from.

### Package

A theme package is a ZIP file with these files:

| File | Content |
|---|---|
| `manifest.json` | Description of the theme, see [Manifest](#manifest) |
| Exactly one `.css` file | The theme, saved as UTF-8; any name and folder, for example `theme.css` |
| `.svg`, `.png`, `.webp` files | The pictures the CSS uses and the previews |
| `.woff2` files | Fonts the CSS uses in `@font-face`, see [Fonts of an uploaded theme](#fonts-of-an-uploaded-theme) |

The files may lie in a single folder of the ZIP file, as when a folder is compressed. `README`, `LICENSE` and other `.md` and `.txt` files are allowed but not installed, nor are `__MACOSX`, `.DS_Store`, `Thumbs.db` and `desktop.ini`. Every other file is rejected, for example scripts, HTML, fonts in other formats than WOFF2 (TTF, OTF, WOFF), JPEG pictures and nested archives.

Paths consist of letters, digits, `.`, `_` and `-`, separated by `/`; at most five levels and 200 characters, and no two paths that differ only in upper and lower case. The default limits:

| Limit | Default | Environment variable |
|---|---|---|
| Size of the ZIP file | 10 MiB | `Themes__MaxUploadBytes` |
| Size of all files once unpacked | 32 MiB | `Themes__MaxUnpackedBytes` |
| Size of a file | 5 MiB | `Themes__MaxFileBytes` |
| Size of the CSS file | 1 MiB | `Themes__MaxStylesheetBytes` |
| Size of a font file | 2 MiB | `Themes__MaxFontBytes` |
| Number of entries | 256 | `Themes__MaxEntries` |

### Manifest

```json
{
    "id": "my-theme",
    "name": "My Theme",
    "author": "Your Name",
    "version": "1.0.0",
    "themeApi": 11,
    "variants": ["light", "dark"],
    "previews": { "light": "preview-light.svg", "dark": "preview-dark.svg" }
}
```

| Member | Rule |
|---|---|
| `id` | Lowercase letters, digits and single hyphens, at most 40 characters, not the id of a shipped theme (`midnight`, `meadow`, `daylight`, `accent`, `pinstripe`, `clear-glass`, `classic-9x`, `skinned`, `backstage`, `petal`, `encore`). Profiles store the id; a new version of the theme keeps it |
| `name` | Name in the theme picker, at most 60 characters |
| `author` | At most 60 characters |
| `version` | Version of the theme, for example `1.2.0`; letters, digits, `.`, `+` and `-`, at most 32 characters |
| `themeApi` | The version of this document the theme is written for. The server only accepts versions it supports; a rejected package names them |
| `variants` | `light`, `dark` or both, see [Variants](#variants); the first one is shown where the appearance of a profile has no say |
| `previews` | One preview picture per variant, a path in the package (SVG, PNG or WebP, ideally 16:10), shown in the theme picker |

Comments, trailing commas and further members (for example `description`) are allowed; no member may appear twice.

### CSS of an uploaded theme

The CSS file works like the CSS file of a shipped theme, see [Cascade](#cascade) and [Variants](#variants). These rules keep a theme from loading anything from elsewhere:

- Pictures and fonts are named with paths relative to the CSS file, for example `url('images/play.svg')` or `src: url('fonts/display.woff2') format('woff2')`, also in variables and in `image-set()`. The server replaces each path with the address of the installed file; a path to a file that is neither a picture nor a font of the package is rejected. `url('#id')` (a reference into the document) stays as it is.
- No addresses with a scheme (`https:`, `data:`, `blob:`, `javascript:` and so on), no `//`, no addresses that start with `/`, no queries such as `?v=1` and no paths outside the package. `url()`, `src()`, `image()` and `image-set()` cannot take their address from `var()`, `attr()` or `env()`. The server reads the CSS file like a browser, so escapes such as `u\72l(` and comments do not hide an address.
- No `@import`: everything is in the one CSS file. No `@layer`: the theme stays outside the layers of the base. No `@namespace` or `@document`. Allowed are `@charset`, `@media`, `@supports`, `@container`, `@keyframes`, `@font-face`, `@property`, `@starting-style`, `@scope`, `@counter-style`, `@font-feature-values`, `@font-palette-values`, `@view-transition` and `@page`. `@font-face` names the fonts of the package, or fonts installed on the device with `local()`.

### Pictures of an uploaded theme

SVG files are cleaned on upload: the server reads them without a document type definition and writes them again with only the elements and attributes of drawings. Comments, metadata of drawing programs and animations are removed. Rejected are scripts, event handlers such as `onload`, `foreignObject` and HTML, `DOCTYPE` and entities, and references outside the picture: an SVG file may only reference its own elements (`#id`) and embed PNG, JPEG, WebP or GIF pictures as `data:image/...;base64`. PNG and WebP files must contain a picture of their format.

### Fonts of an uploaded theme

A theme can ship its own fonts as WOFF2 files, the format every browser that runs WaveMP supports. Convert TTF and OTF files to WOFF2 first, for example with `fonttools ttLib.woff2 compress my-font.ttf`; other font formats are rejected. Name each font in an `@font-face` rule with a path relative to the CSS file:

```css
@font-face {
    font-family: 'My Theme Sans';
    src: url('fonts/my-theme-sans.woff2') format('woff2');
    font-weight: 100 900;
    font-display: swap;
}

:root {
    --wmp-font-family: 'My Theme Sans', system-ui, sans-serif;
}
```

The server checks every font on upload: the WOFF2 signature, the font format inside it (TrueType, CFF or a font collection), the length the header names, which must be the length of the file, and the size of the file (at most `Themes__MaxFontBytes`, 2 MiB by default). The browser checks the tables of the font again before it draws with it. Keep fonts small: every device loads them with the theme, so a subset with only the characters the theme needs (for example Latin) is better than a complete font. `font-display: swap` shows the text in the next font of the list until the font is loaded.

**Pixel fonts and fonts with one weight:** a pixel font is only crisp at its native size (one pixel of its glyphs on one pixel of the screen) and at whole multiples of it. Set the font sizes `--wmp-font-size-xs` to `--wmp-font-size-xl` to such sizes and choose `--wmp-line-height` so that the lines are whole pixels high. The shipped theme Classic 9x does this with W95FA: its native size is 12.5 px (`0.78125rem`), the titles of pages use 25 px, and the line height 1.28 makes lines of 16 and 32 px. If a font has no bold weight, set `font-synthesis: none` on `:root` so the browser does not draw a smeared fake bold, set `--wmp-font-weight-bold` to the weight the font has, and emphasize headings and buttons another way, for example with color, size or an underline. The base scales a few texts with their box (the initials of `avatar`, the story of the recap); set their size in the theme or give the recap its own font with `--wmp-recap-font-family`. On touch devices form fields need at least 16 px (see [Form fields on touch devices](#form-fields-on-touch-devices)); Classic 9x keeps the default of `--wmp-font-size-field-touch` there, 16 px, which keeps its fields close to the size of the text around them, and accepts that W95FA is a little less crisp in them than at 25 px, twice its native size.

Fonts are installed and served like the pictures, from the server itself; the Content Security Policy of the web app (`font-src 'self'`) blocks fonts from anywhere else.

**License:** the theme author is responsible for the license of every font in the package. Only ship fonts whose license allows to embed them and to pass them on, for example fonts under the SIL Open Font License (OFL) or the Apache License 2.0. Many commercial fonts and fonts of operating systems do not allow that. Put the license text of each font into the package, for example as `OFL.txt` or `fonts/LICENSE.txt`: text files are allowed in a package and stay with the theme package that is passed on, but are not installed. Mention the fonts and their licenses in the README of the theme as well.

### Installation

The server keeps uploaded themes in the volume `/data`, in `themes/<id>`. Every file is named after a hash of its content and served at `/api/v1/themes/<id>/files/<name>` without a session and with a cache time of one year, so a new version of a file always has a new address. Upload a new version of a theme with its button on the theme page (`PUT /api/v1/themes/<id>`); profiles that chose the theme keep it. Deleting a theme gives these profiles the default theme.

The web app sends a Content Security Policy that allows styles, pictures, fonts and media only from the server itself. Even a theme that was changed in the folder `/data/themes` cannot load anything from elsewhere.

### Rejected packages

A rejected package lists every problem at once, with the file and the line it concerns. The codes (`ThemeErrorCode` in the OpenAPI document):

| Code | Problem |
|---|---|
| `package.corrupt` | The ZIP file is damaged, encrypted or uses a compression the server cannot read |
| `package.too_many_entries` | More entries than allowed |
| `package.too_large` | The files are larger than allowed once unpacked |
| `file.too_large` | A file is larger than allowed once unpacked |
| `file.invalid_path` | A path is absolute, leaves the package, is too deep or too long, or has other characters |
| `file.duplicate_path` | A path appears twice, also when only upper and lower case differ |
| `file.unsupported_type` | A file of a type a theme cannot contain, also a font in another format than WOFF2 |
| `manifest.missing` | No `manifest.json` |
| `manifest.invalid_json` | `manifest.json` is no valid JSON object or names a member twice |
| `manifest.missing_field` | A required member is missing |
| `manifest.invalid_field` | A member has a wrong type or value |
| `manifest.reserved_id` | The id of a shipped theme |
| `manifest.id_mismatch` | A new version names another id than the theme it replaces |
| `manifest.unsupported_api_version` | The server does not support the version of the theme API; the problem names the supported versions |
| `manifest.preview_missing` | A preview is not in the package or no picture |
| `css.missing` | No CSS file |
| `css.multiple` | More than one CSS file |
| `css.invalid_encoding` | The CSS file is not UTF-8 |
| `css.syntax_error` | A string or address is not closed properly |
| `css.import` | `@import` |
| `css.layer` | `@layer` |
| `css.at_rule_not_allowed` | Another at-rule that themes cannot use |
| `css.external_url` | An external address (a scheme or `//`) |
| `css.absolute_url` | An address that starts with `/` |
| `css.invalid_url` | An empty address, a query, a path outside the package or an address from `var()`, `attr()` or `env()` |
| `css.missing_file` | A path to a file that is neither a picture nor a font of the package |
| `svg.invalid` | No well-formed SVG document |
| `svg.entity` | A `DOCTYPE` or entities |
| `svg.script` | A script |
| `svg.event_handler` | An event handler attribute |
| `svg.foreign_object` | `foreignObject` or HTML |
| `svg.external_reference` | A reference outside the picture |
| `image.invalid` | A PNG or WebP file without a picture of its format |
| `font.invalid` | A WOFF2 file that is no WOFF2 font, or whose header names another length than the file has |
| `svg.not_cleaned` | Only for an installed theme (see [Checks after an update](#checks-after-an-update)): an SVG file still contains elements or attributes that the server now removes from SVG files |

### Checks after an update

A newer version of WaveMP may check theme packages more strictly, for example reject more in CSS or SVG files, or no longer support the theme API version a theme is written for. On every start the server therefore checks the installed themes again with its current rules, the same way as an upload; only the limits of the package are not checked again. What happens to a theme that no longer passes depends on the rules it breaks:

- **Blocked:** the theme breaks a security rule, an unsafe construct in its CSS or SVG files (`css.invalid_encoding`, `css.syntax_error`, `css.import`, `css.at_rule_not_allowed`, `css.external_url`, `css.absolute_url`, `css.invalid_url`, `svg.invalid`, `svg.entity`, `svg.script`, `svg.event_handler`, `svg.foreign_object`, `svg.external_reference` or `svg.not_cleaned`). The server no longer serves its files, it can no longer be chosen, and profiles that chose it see Midnight. They keep their choice, so they see the theme again as soon as a new version that passes is uploaded.
- **Outdated:** the theme breaks only other rules, for example it is written for a theme API version the server no longer supports, uses `@layer` or names a missing file. It is still offered to the profiles as it is.

In both cases the theme page of the administration marks the theme as blocked or outdated and lists its problems with the codes above and the paths of the files in the uploaded package (themes installed before WaveMP kept these paths name the installed files instead). Upload a new version of the theme that fixes them; the API names the result in `status` (`Current`, `Outdated` or `Blocked`) and `problems` of a theme.

## Versioning

The version of the theme API is in `data-theme-api` on the root element and at the top of this document. Changing or removing an existing part, state, attribute or variable increases the version. New parts, states, icon slots and variables do not.

The themes shipped with WaveMP name the version they are written for in the comment at the top of their `theme.css` (for example `theme API version 11`); a test keeps it equal to the current version, so a theme is checked against every change before the version in its comment is raised.

### Changelog

- **Version 18:** one picture per artist, album and song. An artist and an album have exactly one picture file with a fixed name, otherwise the placeholder; a song shows the picture of its album, otherwise its own cover. Removed: `artist-collage` and `artist-collage-tile` (artists without a picture show the `cover` with `data-kind="artist"` and the `icon` `artist`) with the variable of the gap between its covers; `cover-preview` and the `section` `cover-rule` of the editors of songs and albums with its `field`s `cover-rule` and `cover-fallback`; the `field`s `cover-priority`, `album-cover-fallback`, the names of album covers and `artist-picture-names` of the library settings; the `file-choices` `cover` and its `section` on the page of the files of a song, the `badge` `embedded` of a `file-choice`, the `segment` `several-covers` of `file-filter` and the category `cover` of the `badge`s in `file-selection-info`; the `picture-source` `albums` of the `dialog` `artist-picture`. Changed: the states of `cover-source` are `chosen-file`, `chosen-release` and `chosen-embedded` instead of `chosen`, and it holds a `label`. New: in the `section` `cover-source` (now also on the page of a song of the review inbox, with `data-owner`) the current picture in `cover-current-list` with `cover-current` (`data-shown`, `data-own`) and `cover-own`, the `form-note` `cover-own-source`, the `button` `keep-embedded` and the online picture search `picture-search` with the `picture-candidate-list` of the releases found (`picture-candidate-title`, `picture-candidate-artist`, `picture-candidate-detail`, `picture-candidate-note`, the states `loading`, `missing` and `error` of `picture-candidate`, `data-provider="cover-art-archive"`). Themes that styled the collage, the preview of a cover rule or the cover choices have to drop these rules; the shipped themes did. Uploaded themes written for version 5 to 17 are still accepted.
    - Additions without a version change: automatic organizing (admins). On the organize page the `section` `auto-organize-queue` with `auto-organize` (states `on`, `off`, `unknown`), the `form-note` `auto-organize-setting`, `auto-organize-queue`, `auto-organize-entry` (`data-state` why the song waits, `data-trigger`), `auto-organize-entry-info`, `auto-organize-entry-title`, `auto-organize-entry-meta` and `auto-organize-entry-location`, the token `wait` of `badge` and the `button` `clear-auto-organize-queue`; the kind `automatic` of `organize-entry`; the `field` `automatic-organizing` (checkbox) in the `form` `organizing-settings`; the problem `organize-conflict` of the library check with the `link` `open-organize`; the icon slot `organize-automatic`. The new parts use the existing base styles, so themes need no change.
    - Additions without a version change: copy-protected files (admins). Above the review inbox the `section` `protected-files` with the `form-note` `protected-files`, `protected-file-list`, `protected-file` (`data-kind`), `protected-file-info`, `protected-file-name`, `protected-file-path`, `protected-file-meta` and `protected-file-actions` with the `link` `open-song-files`; the token `protected` of `badge` and the icon slot `protected-file`. The shipped themes style the new parts like those of the trash.
    - Additions without a version change: the clean-up of unused files (admins). On the library page of the administration the `section` `cleanup` with a `form-note` and the `button` `open-cleanup`; the `dialog` `library-cleanup` (states `loading`, `select`, `confirm`, `removing`, `result` and `error`) with `cleanup-status`, `cleanup-text`, `cleanup-total`, `cleanup-categories`, `cleanup-category` (its `data-item`s, state `selected`, `data-empty`), `cleanup-category-header`, `cleanup-category-meta`, `cleanup-files`, `cleanup-file-list`, `cleanup-file` (`data-kind`), `cleanup-summary`, `cleanup-summary-item`, `cleanup-hint`, `cleanup-results`, `cleanup-result` (states `done` and `partial`), the tokens `trash`, `delete` and `clear` of `badge` and the `button`s `toggle-files`, `more-files`, `retry-files`, `continue-cleanup`, `back-cleanup`, `confirm-cleanup`, `retry-cleanup` and `close-cleanup`. The shipped themes style the new parts with their base styles.
- **Version 17:** one context menu for every song. A song has the same menu wherever it is shown: in all lists of songs, on tiles, in the queue (also of a radio), in autoplay, on Now Playing, in the transport bar and the mini player on the desktop and the phone, in recaps and statistics, in own albums and in the lists of the administration (library check, review inbox, wanted songs, file selection). Its base entries always come in the same order (see `data-item`), and the entries of the place follow in a group of their own. Changed: the order and the groups of the entries of the song menu; `details` is now "Go to song"; `start-radio` stays in the menu of several songs, disabled; a song with several artists has one entry per artist (`artist`, `artist-2`, ...); the menu of a queue entry is now the menu of its song, with `move-next` (formerly `play-next`) and `remove-from-queue` (formerly `remove`) among the entries of the place, and `play-next` now queues the song once more, like everywhere else; the menu of Now Playing is the menu of the current song, with the views and `fullscreen` at its end; which entries of the administration show comes from the permissions of the session. New: the attributes `data-target` and `data-place` of `context-menu` and `data-group` of `menu-item`, the area `menu` of `compact-player-panel`, `btn-item-menu` in `now-playing-actions`, `compact-player-panel`, `own-album-track-actions`, `review-item`, `file-selection-item`, `library-issue-item`, `wanted-match-actions`, the title cell of `stats-table-row`, `recap-slide` and `recap-ranking-item`, and on the desktop `btn-item-menu` shows while its element is hovered, holds the focus or is selected (`visibility`, so it keeps its room) instead of never. Themes that styled the entries of the queue or Now Playing menu by their ids, or that set `grid-template-areas` of `compact-player-panel`, have to follow (add an area `menu`); themes that hide `btn-item-menu` on the desktop can keep doing so. The shipped themes need no change besides their version. Uploaded themes written for version 5 to 16 are still accepted.
    - Additions without a version change: editing several songs at once in the review inbox. A click on a song of `review-list` selects it (Ctrl or Cmd and Shift for more), the `button` `selection-mode` in `review-bulk` lets a tap select on phones (state `selecting` of `review-list`), and the `button` `edit-selected` opens the `section` `review-batch` next to the list in `review-workspace` (states `editing`, `browsing`) with `review-batch-tracks`, `review-batch-track` (its states), `review-batch-summary` (its states), `review-batch-changes`, `review-batch-change` and `review-batch-actions`; the attributes `data-values` and `data-changed` of its `field`s, the state `edited` and the `badge` `edited` of `review-item`, the icon slots `review-select` and `review-save` and the `menu-item` `edit-together` in the menu of several selected songs. Themes need no change.
    - Additions without a version change: seeking on the video. A double click or double tap on the left or right half of the video on Now Playing, in its full screen and in the full-screen player (mobile) jumps back or forward instead of switching the full screen, which only `btn-fullscreen` does now; the `video` takes the focus for the keys of the jump. New: the part `video-seek` (states `active`, `idle` and `limit`, attributes `data-kind` and `data-count`) in `video-stage` and `player-media`, the variables `--wmp-video-seek-color`, `--wmp-video-seek-background` and `--wmp-video-seek-duration`, the icon slots `video-seek-backward` and `video-seek-forward`, the `shortcut-item`s `video-seek-backward` and `video-seek-forward` and the `field` `video-seek` of the settings page. Themes need no change.
    - Additions without a version change: a theme per device. In the `section` `appearance` of the settings page the `field` `theme-scope` ("All devices" or "This device") before the `field` `theme`, and after `theme-appearance` the devices with a theme of their own: `device-themes` (its states), `device-themes-title`, `device-theme-list`, `device-theme-item` (its states) and `device-theme-info` with the `button` `reset-device-theme` and its icon slot `reset-device-theme`. A device with a theme of its own shows that theme from the first paint, also an uploaded one; if the theme is deleted, the device shows the theme of the profile again. Themes need no change.
    - Additions without a version change: the watched import folder. The page `data-view="admin-import-folder"` with the `section`s `status` and `settings`, `import-folder-status` (states `disabled`, `missing`, `not-writable` and `watching`) and its tokens of `badge`; on the library page of the administration the `section` `import-folder` with a `form-note` and the `link` `open-import-folder` to the new page, which keeps the entry `admin-library` of `admin-nav` active; for admins on the page `media-import` the `form-note` `import-folder` with the same link; on `media-import-item` the attribute `data-origin` (`upload` or `folder`), and in `media-import-meta` the `label`s `origin` (the path in the import folder) and `failed-path` (where the file went in `_failed`); further values of `data-item` and `data-field`. The shipped themes style `import-folder-status` like `trash-status`.
    - Additions without a version change: merging and splitting songs (admins). On the page of a song of the review inbox the `section`s `duplicates` (with the `form-note` `no-duplicates` or a `duplicate-list`) and `distinctions` (a `duplicate-list`), with `duplicate-item` (its states), `duplicate-info`, `duplicate-actions`, the `link` `duplicate-track` and the `button`s `merge-tracks`, `mark-distinct` and `unmark-distinct`; the `button` `split-track` in the `section` `files` there and in `detail-actions` on the page of a song, which after a split shows the `form-note` `split-result`; the `dialog` `merge-tracks` (its states) with `merge-status`, `merge-text`, `merge-songs`, `merge-song`, `merge-files`, `merge-file`, `merge-file-target`, `merge-data`, `merge-data-item`, `merge-hint`, a `file-choices` group `audio` or `video` with `section-title` (`h3`) where the songs have several, the state and `badge` token `proposed` of `file-choice`, and the `button` `confirm-merge-tracks`; the `dialog` `split-track` (its states) with `split-status`, `split-text`, `split-files`, `split-file`, `split-file-target`, `split-hint`, the `field` `base-name` and the `button` `confirm-split-track`; the segment `possible-duplicates` of the `segmented-control` `review-filter`; the `badge` tokens `stays`, `merged`, `keep`, `move`, `trash`, `audio-and-video`, `same-kind`, `split` and `dismissed`; the icon slots `merge-songs`, `split-song`, `mark-distinct` and `unmark-distinct`.
    - Additions without a version change: deleting songs and files of them (admins). The entry `delete-song` of the song menu, the `button` `delete-song` of `review-actions` and on the page of the files of a song, its `section` `all-files` and the `section` `files` on the page of a song of the review inbox with `file-list`, whose `file-item`s get the new part `file-actions` with the `button` `delete-file`; the `dialog` `delete-track` (states `deletes-song` and `keeps-song`) with `deletion-status`, `deletion-text`, `deletion-files`, `deletion-file` (states of the kind), `deletion-total`, `deletion-data`, `deletion-data-item`, `deletion-hint` and the `button` `confirm-delete-track`. The shipped themes style the new parts with their base styles.
    - Additions without a version change: the trash of the media folders. The page `data-view="admin-trash"` with the `section`s `status`, `trash` and `settings`, `trash-status` (states `empty` and `filled`), `trash-list`, `trash-item` (`data-kind`, state `busy`), `trash-info`, `trash-name`, `trash-path`, `trash-meta` and `trash-actions`; the tokens `deleted`, `merged`, `cleaned-up`, `replaced` and `unknown` of `badge`; on the library page of the administration the `section` `trash` with a `form-note` and the `link` `open-trash` to the new page, which keeps the entry `admin-library` of `admin-nav` active; the job `trash-cleanup`, further values of `data-item` and `data-field`, and the icon slot `restore-file`. The shipped themes style the new parts like those of the backup page.
    - Additions without a version change: the import of audio and video files. The page `data-view="media-import"` with the `section`s `upload` and `imports`, `media-import-drop` (states `idle`, `dragging` and `busy`), `media-import-refusals`, `media-import-refusal`, `media-import-list`, `media-import-item` (`data-kind`, the states of its status plus `stopped` and `busy`), `media-import-info`, `media-import-name`, `media-import-path`, `media-import-meta` and `media-import-actions`; the tokens `uploading`, `processing`, `imported`, `rejected` and `duplicate` of `badge` in `media-import-meta` and `import-files` in `user-meta`; the `segmented-control` `import-scope` (admins: all profiles or only the own imports), the `menu-item` `import` of the profile menu for profiles that may import files, the `field` `can-import-files` in the dialog of a profile, further values of `data-item` and `data-field`, and the icon slots `import-files` and `remove-import`. The shipped themes style the new parts like those of the trash and the drop zone like `image-source`.
- **Version 16:** no blur under the status bar of the installed app on iOS. iOS lays a blur under its opaque status bar unless a fixed element of at least a few points lies at the top edge of the page. New: the variable `--wmp-safe-area-top` of the base, the height of the area of the shell at the top: `env(safe-area-inset-top)` in a browser tab, at least `0.75rem` in the installed app. Changed: `status-bar-backdrop` is as high as `--wmp-safe-area-top` instead of `env(safe-area-inset-top)`, shows the theme color as an opaque background color instead of a background image over `Canvas`, and is no longer a child of `app` but one element of the page before `app` and `profile-select`, also on the profile selection; `app` pads `--wmp-safe-area-top` at the top, and below 64rem the drawer, its backdrop, the full-screen player and `group-overview` start below it. New as well: for a status bar beside the page (outer screen of a foldable iPhone) the strip `status-bar-side` along the right edge, the attribute `data-status-bar-side` of the root element and the variable `--wmp-safe-area-right`, which `app` (below 64rem the areas inside) pads at the right instead of `env(safe-area-inset-right)`. Themes that set the padding of `app` with `env(safe-area-inset-top)` should use `var(--wmp-safe-area-top)` instead; the shipped themes do. Uploaded themes written for version 5 to 15 are still accepted.
    - Additions without a version change: the waiting songs of autoplay on remotes. On a remote, `autoplay` (`data-mode="autoplay"`) also lists the songs autoplay of the device that plays keeps waiting, with `autoplay-device` naming that device and `turn-off-autoplay` turning autoplay off for the profile; it is there while that device publishes waiting songs. On the home page of a remote, `radio-personal` and the `chip` of a radio the remote started show the states `empty` and `error` when the device that plays could not start it.
    - Additions without a version change: the restart of the installed app on the iPad after a change of the theme, so its status bar takes the new color, and the `field-hint` `theme-restart` in the `field` `theme` while it waits for the music to stop (see [Status bar and header](#status-bar-and-header)). Themes need no change.
    - Additions without a version change: the status bar above the profile selection. In the installed app the page of the profile selection starts in the color of the status bar for `0.5rem` below the area of the shell at the top and fades into `--wmp-profile-select-background` over the next `3rem` (with the status bar beside the page also from its right edge), layers the base lays over the background (see [Status bar and header](#status-bar-and-header)); the status bar keeps the theme color there. Themes need no change, as long as they set the background of the page through `--wmp-profile-select-background` and not `background` of `profile-select` itself.
    - Additions without a version change: the status bar above the full-screen player. While the full-screen player is open on a phone, the status bar continues its top instead of the header, as in native apps: the root element has `data-full-player="open"`, the new variable `--wmp-player-theme-color` (default `var(--wmp-theme-color)`) is the color of the top edge of the player, and the strips `status-bar-backdrop` and `status-bar-side` and `<meta name="theme-color">` show it through the variable `--wmp-status-bar-color` of the base (see [Status bar and header](#status-bar-and-header)). The shipped themes set the variable and start their player in that color, without the top border of the transport bar, with glows, textures and the blurred artwork fading in below its top `0.5rem`. Themes without the variable keep the theme color above the player.
    - Additions without a version change: dialogs with long content. The attribute `data-scroll` of `dialog` (`body` or `list`): in the `dialog`s `organize-preview`, `add-to-own-album`, `track-picker` and "Add to playlist" only the list scrolls, everything around it stays in sight. The `dialog` itself never scrolls and stays inside the safe area of the screen; `import-song-list` no longer scrolls on its own.
    - Additions without a version change: classes of the parts. Every element with a `data-part` also carries the class `wmp-part-<name>` (see [Overview](#overview)); the base and the shipped themes are rewritten to these classes when WaveMP is built, so a page of a long list takes a fraction of the time to style. Themes need no change.
    - Additions without a version change: faster long lists. The state `sidebar-collapsed` of `app` while the `sidebar` is collapsed to its icons, and the rule to put `:has()` only in the last compound of a selector (see [Rules](#rules)): a `:has()` before another compound let Chromium style the whole page again for every page of a long list. The base and the shipped themes Accent, Backstage, Clear Glass, Encore, Meadow, Petal and Pinstripe follow it without a change of their look; uploaded themes keep working, but should follow it as well.
    - Additions without a version change: replaced lyrics of the database. `lyrics-versions` also lists lyrics the server stored itself because the folder of the song cannot be written; the attribute `data-origin` of `lyrics-version` (`File` or `Database`) tells them apart, and `lyrics-version-details` names that the server stored them instead of a file name. Themes need no change.
    - Additions without a version change: the status bar and the header as one surface. The rules of [Status bar and header](#status-bar-and-header): `--wmp-theme-color` is the color of the top edge of the area at the top, which starts in exactly that color without an edge and without a band of another color in its upper half. A theme may give the installed app a plain version of its header and another theme color in `@media (display-mode: standalone)`; the app hands the theme color to the browser again when the display mode, reduced transparency, more contrast or forced colors change, as it did for the layout. The shipped themes Midnight, Meadow, Daylight, Accent, Pinstripe, Clear Glass, Classic 9x, Skinned and Petal paint their bar at the top plainer in the installed app; in a browser tab they are unchanged. Themes need no change, but a theme with a glossy or textured header should check the rules.
    - Additions without a version change: streaming services. In the `transport` the attribute `data-source` and the state `streaming` for the bar of a streaming service (the bar of the own player stays in the page with `hidden`), `streaming-source` in its `now-playing-meta` and `btn-own-music` in its `mode-switch`; the page `data-view="streaming"` with `streaming-notice`, `streaming-panel`, `streaming-remote`, `streaming-now`, `streaming-title`, `streaming-artist`, `streaming-seek`, `streaming-controls`, `streaming-volume`, `streaming-detail`, `streaming-list`, `streaming-item` (`data-kind`), `streaming-item-info`, `streaming-item-title`, `streaming-item-meta` and `streaming-item-duration`, the `segmented-control`s `streaming-service` and `streaming-collection`; the page `data-view="settings-streaming-spotify"`; on the settings page the `section` `streaming` with `streaming-connection`; `service-limits` and `service-limit` in `service-item`, which also takes a `textarea` (the private key of Apple Music); in the sidebar the node `streaming`; further values of `data-item` and `data-field`, and the icon slots `tree-streaming`, `tree-streaming-service`, `own-music`, `open-external`, `sign-in` and `sign-out`.
    - Additions without a version change: imported playlists and wanted songs. On the playlist overview the `button` `import-playlists` and the `dialog` `playlist-import` with `playlist-import` (its states), `import-source`, `import-playlist-list`, `import-playlist`, `import-counts`, `import-song-list`, `import-song`, `import-result-list` and `import-result`; in the list of a playlist the row states `wanted` and `declined` and `wanted-mark` in the `list-cell` `title` of a wanted song (its other cells hold only the texts, no rating, favorite or dislike), the `meta-item` `wanted` on the page of a playlist; the page `data-view="admin-wanted"` with `wanted-filters`, `wanted-list`, `wanted-item`, `wanted-info`, `wanted-title`, `wanted-meta`, `wanted-wishes`, `wanted-wish`, `wanted-actions`, `wanted-matches`, `wanted-match`, `wanted-compare` (attribute `data-side`), `wanted-compare-caption`, `wanted-compare-row` and `wanted-match-actions`, which belongs to the entry `admin-review` of `admin-nav` and is reached through the `link` `open-wanted` of the review inbox; the state `possible-match` of `review-item` and the `badge` `possible-match` in `review-meta`; further values of `data-item` and `data-field`, and the icon slots `admin-wanted`, `wanted-song`, `wanted-declined`, `possible-match`, `import-playlist`, `confirm-match`, `dismiss-match`, `decline-wanted` and `restore-wanted`.
    - Additions without a version change: replaced lyrics files. For admins, at the end of the `form` of the lyrics on the page of a song, `lyrics-versions` with `lyrics-versions-title`, the `form-note` `lyrics-versions-hint`, `lyrics-version-list`, `lyrics-version` (states `kept`, `current` and `restoring`, `data-type`, `aria-current`), `lyrics-version-info`, `lyrics-version-date`, `lyrics-version-details`, `lyrics-version-preview` with `lyrics-version-line` and `lyrics-version-state`, the `button`s `restore-lyrics` and `more-lyrics-versions`, and the icon slot `restore-lyrics`.
- **Version 15:** the safe areas belong to the shell. On iOS the installed app has an opaque status bar in the theme color (`apple-mobile-web-app-status-bar-style` `default` instead of `black-translucent`); remove the app from the home screen and add it again to get it. Changed: `status-bar-backdrop` is no longer a part a theme can style: all its properties are locked, it shows `--wmp-theme-color` over an opaque color and lies above every area of the app, also above the drawer and the full-screen player; below 64rem the drawer (`sidebar`), its `sidebar-backdrop` and the full-screen player (`transport` with the state `expanded`) start below the safe area at the top instead of reaching under it, and the full-screen player no longer pads the safe area at the top; below 64rem the padding of `app` and the padding, margin and height of `bottom-nav` are locked, so the tab bar always reaches the bottom edge and pads the safe area at the bottom exactly once (spacing of a theme goes into `bottom-nav-item`); `app` is always exactly `--wmp-app-height` high (its height, minimum and maximum height are locked) and cannot be made transparent, filtered, masked or clipped. `--wmp-theme-color` should be an opaque color; the app remembers it for the next start. The shipped themes need no change besides their version. Uploaded themes written for version 5 to 14 are still accepted.
    - Additions without a version change: the waiting songs of a radio on remotes. On a remote, `autoplay` lists the songs the radio of the device that plays keeps waiting (state `ready`, the same `autoplay-list` and `autoplay-item`s, which play or are removed on that device) and names that device in the new part `autoplay-device` after `autoplay-hint`; the state `remote` remains while that device has published no waiting songs. On the home page of a remote, `radio` and `radio-personal` (and the `chip` of the radio) show the state `starting` while the device that plays picks the first songs of a radio.
- **Version 14:** one source for the order and the groups of every library list. The server sorts and groups the songs, albums, artists and genres with one and the same key and gives every entry its group; the app only shows these groups, so a name that starts with an emoji or a symbol no longer opens a second group of its letter, and no group appears twice in either direction. The letter of a group is the first letter or digit of the name (a name that starts with an emoji followed by `Chillout` belongs to `C`, `2Pac` to `2`, `Жанна` to `Ж`); only names without any letter or digit go to `#`, which is always the last group. Changed: the `letter-bar` shows only the letters of the groups, in their order with `#` last, so its number of letters varies; a `letter` no longer gets `aria-disabled="true"` (themes drop their styles for disabled letters); `#` is read out as "Symbols"; in the overview of the songs the songs without album of an artist are a `group-tile` of the kind `artist` instead of `unknown` with a `group-tile-detail`. New: `data-kind` on `list-group` (`album`, `artist`, `genre`, `year`, `letter`, `unknown`); the kind `genre` of `group-tile`; the kind `unknown` of `tile-group`; the state `no-group-info` of `list` for lists whose groups show no `list-group-info` (songs by title, genre or year), with the same columns as `ungrouped`. All shipped themes dropped their styles for disabled letters. Uploaded themes written for version 5 to 13 are still accepted.
    - Additions without a version change: distinct failures of the online lookup of artist pictures. In the `dialog` `artist-picture` the state `rateLimited` of the `online-section`s `matches`, `candidates` and `crop`, the states `unavailable` and `noPicture` of `crop`, its `form-note` `preview-failure` and the `button` `retry-preview` in its `view-actions`. The `cover` of a `picture-candidate` loads its picture from a short-lived signed address of the server, lazily; a preview that cannot be loaded shows the placeholder (`data-state="placeholder"`).
- **Version 13:** an area of its own for the actions of the current song. Changed: `now-playing-actions` no longer shares the grid area `mode-switch` of `transport` but takes the new area `now-playing-actions`; the base desktop layout of `transport` is `'seek seek seek seek seek' 'now-playing-mini now-playing-mini transport-controls now-playing-actions mode-switch'` with the columns `repeat(2, minmax(0, 1fr)) auto repeat(2, minmax(auto, 1fr))`, so heart, thumbs down and stars no longer run under the mode switch in narrow desktop windows. Themes that set `grid-template-areas` of `transport` without an area `now-playing-actions` have to add one (a track that is never narrower than its content, e.g. `auto` or `minmax(auto, 1fr)`); otherwise the actions land in an implicit cell outside the layout. Themes that keep the areas of the base but set `grid-template-columns` of `transport` have to name five columns. On the desktop the base also gives `now-playing-actions` and `mode-switch` in `transport` `min-inline-size: min-content`, so they keep their width where a theme lets them span a flexible track. Accent, Classic 9x and Clear Glass got the new area, Midnight leaves the columns to the base, Backstage keeps the track of the modes as wide as their buttons, and the card of Petal reaches over the sidebar where the page is too narrow for it. Uploaded themes written for version 5 to 12 are still accepted.
- **Version 12:** pictures from files, drops, pastes and addresses. Changed: in the `dialog` `avatar` the `button` `choose-file` no longer lies directly in `avatar-editor` but in the `view-actions` of the new `image-source`; in the `dialog` `artist-picture` the `view-actions` with `choose-file` and `remove-uploaded` lie in an `image-source` in the `online-section` `upload`; the `button` `cover` on the page of a playlist opens the new `dialog` `playlist-cover` (an `image-source`, an `alert` after a failed upload and the `button` to cancel) instead of the file picker. Themes that styled these buttons by their old parents have to select them in `image-source`.
    - Additions: `image-source` (states `idle`, `dragging` and `loading`), `image-url` with the `field` and `button` `image-url` and `load-image`, `cover-source` (state `chosen`), the `section` `cover-source` before the `section` `cover-rule` in the metadata editor of a song and in the editor of an album (admins: `section-title`, the `form-note` `cover-source-hint`, an `image-source` with the `button`s `discard-cover` and `save-cover` while a picture is chosen, then an `alert`, or the `form-note` `storage` with the state `data-folder` when the cover had to stay in the data folder); in `cover-drop` an `image-url`, a `progress`, an `alert`, the state `loading` and `aria-busy`; on the settings page the `form-note` `avatar-admin-only` for profiles that are no admins; the icon slots `image-drop` and `load-image`.
    - Additions without a version change: the thumbs down of songs. The part `btn-dislike` (states `on` and `off`, `aria-pressed`) after `btn-favorite` in `now-playing-actions`, in the `list-cell` `favorite` and as detail action `dislike` on the page of a song; the menu entry `dislike` of songs; `library-actions` with the `button` `shuffle-all` in the section `songs` of the library; the variable `--wmp-dislike-color` and the icon slots `dislike`, `dislike-off`, `add-dislike` and `remove-dislike`.
    - Additions without a version change: the radio. On the home page, first of all, the section `radio` (shown by the base) with `radio-personal` (states `idle`, `starting`, `playing`, `empty` and `error`), `radio-signal`, `radio-signal-bar`, `radio-text`, `radio-title`, `radio-hint`, `radio-status`, the `button`s `start-radio` and `stop-radio`, and `radio-stations` with one `radio-group` (`data-kind`) and `radio-group-title` per kind, whose `chip-list` holds `chip`s that are buttons; in the queue the attributes `data-mode` and `data-station` of `autoplay` and its `button` `stop-radio`; the menu entry `start-radio` of songs, albums and artists; the state `remote` of `autoplay`, while a remote shows the radio of the device that plays; the variables `--wmp-radio-background`, `--wmp-radio-color`, `--wmp-radio-border-color`, `--wmp-radio-signal-size` and `--wmp-radio-signal-duration` and the icon slots `radio` and `start-radio`.
    - Additions without a version change: moods. On the home page the row `mood-chips` (states `idle`, `loading`, `ready`, `empty` and `error`, `hidden` while empty or failed) after `genre-chips`, with the same `chip-list`, `chip-item` and `chip` and hidden by the base; Backstage and Encore show it with outlined chips. The page of a mood (`data-view="library-mood"`) with the icon slot `mood`; the `meta-item` `mood` on the page of a song and the `field` `mood` in the metadata editor of a song.
    - Additions without a version change: replaced pictures. For admins `picture-versions` with `picture-versions-title`, the `form-note` `picture-versions-hint`, `picture-version-list`, `picture-version` (states `kept`, `current` and `restoring`, `aria-current`), `picture-version-info`, `picture-version-date`, `picture-version-details` and `picture-version-state`, the `button`s `restore-picture` and `more-picture-versions`, at the end of the `section` `cover-source` of the editors of songs and albums and of the `online-section` `upload` of the `dialog` `artist-picture`; the variable `--wmp-cover-size-picture-version` and the icon slot `restore-picture`.
- **Version 11:** settings of services. Removed: on the library page of the administration the `field` `fanart-tv-key`, the `button` `remove-fanart-tv-key` and the states `saved` and `missing` of the `form-note` `fanart-tv-key-state`; the key of fanart.tv is now set on the new page `data-view="admin-services"`, and `fanart-tv-key-state` holds the `link` `open-services` to it. Themes that styled the removed field or button need no replacement; the new page uses the general parts `section`, `form`, `field`, `button`, `badge`, `alert` and `disclosure`.
    - Additions: the page `data-view="admin-services"` (states `loading`, `ready` and `error`) with the `section` `services`, `service-list`, `service-item` and its states, `service-info`, `service-name`, `service-meta`, `service-summary` and `service-actions`; the guides of services in a `disclosure` `guide` with `guide-steps`, `guide-step`, `guide-value` (states `copied` and `failed`) and `guide-value-text`, also in every `scrobble-item` together with `service-summary`, the `button` `test` and the `alert` `result`; the `section` `services` on the library page of the administration with a `form-note` and the `link` `open-services` to the new page, which keeps the entry `admin-library` of `admin-nav` active; further values of `data-item` and `data-field`, and the icon slots `copy` and `test-service`.
- **Version 10:** song segments. Removed: the `section` `video-sync` on the page of a song with the `field` `video-offset` and the `button` `save-video-offset`; where the song starts and ends in the audio file and the video is now set in the `section` `song-segments` of the metadata editor of a song (in the `dialog-body` after the `section` `cover-rule`). Themes that styled `[data-item='video-sync']` or `[data-field='video-offset']` have to style the new parts instead. Added: the parts `song-segments`, `song-segment` (with `data-kind` and its states), `song-segment-header`, `song-segment-title`, `song-segment-status`, `song-strip`, `song-strip-piece` (`--wmp-piece-start`, `--wmp-piece-length`), `song-strip-playhead` (`--wmp-playhead`) and `song-strip-legend`; the `field`s `song-start` and `song-end`; the `button`s `preview-song-start`, `preview-song-end`, `use-analysis` and `analyze-song`; the states `song-segment-unsure` and `song-segment-mismatch` of the `badge` in `review-meta`; the job `song-analysis` with the second `button` `renew` ("Analyze all songs again") in its `job-actions`; the icon slots `song-audio`, `song-video`, `song-segment-notice`, `preview` and `analyze-again`. Uploaded themes written for version 5 to 9 are still accepted.
    - Additions without a version change: the installed app on iPhone and iPad. The part `status-bar-backdrop` behind the status bar and the variable `--wmp-app-height` (see [Responsive layout](#responsive-layout)); below 64rem `header`, `toolbar`, `content`, `transport`, `bottom-nav` and the drawer reach into the safe areas at the sides instead of `app`. Themes need no change.
    - Additions without a version change: genre chips, a backdrop of the artwork and three more themes. On the home page the row `genre-chips` (states `idle`, `loading`, `ready`, `empty` and `error`) with `chip-list`, `chip-item` and `chip`, hidden by the base; the decorative `artwork-backdrop` in `transport` and on the Now Playing page, hidden by the base; on phones the `chip`s are as high as a touch target. The shipped themes Backstage (`backstage`), Petal (`petal`, light and dark) and Encore (`encore`) with their fonts Figtree, Inter and Roboto.
    - Additions without a version change: form fields on touch devices. The variable `--wmp-font-size-field-touch` and the minimum of 16 pixels for the text of the fields under `@media (pointer: coarse)` (see [Form fields on touch devices](#form-fields-on-touch-devices)); before, the fields of Midnight, Classic 9x and other shipped themes were smaller there.
    - Additions without a version change: scrollbars. The media feature `pointer: fine` for themes and the section [Scrollbars](#scrollbars); every shipped theme draws its own scrollbars with a mouse, and Clear Glass sets its `scrollbar-color` for Firefox on the root instead of on `content`.
- **Version 9:** cover rules in the editors. Changed: the `section` `cover-rule` is no longer on the page of an album or song but in the `dialog-body` of the metadata editor of a song (after the `form` of the tags) and of the new editor of an album (`dialog` with the title "Edit album", opened by the detail action `edit-metadata` on the page of an album); its `section-title` is an `h3`, it holds the `cover-preview` (songs only) and the `field`s directly instead of a `form`, and the `button` `save-cover-rule` is gone, since the `button` of the dialog saves the tags and the rule together. The `segment`s of the `segmented-control` `cover-rule` are `inherit`, `track-first`, `album-first` and `track-only`, those of `cover-priority` `track-first`, `album-first` and `track-only`, in this order. Themes that styled `section[data-item='cover-rule'] > form`, the `view-actions` in it or `save-cover-rule` have to style the `section` in the dialog instead. Added: the `field` `cover-fallback` (a `segmented-control` with the `segment`s `inherit`, `artist-picture` and `none`) in the editor of an album, the `field` `album-cover-fallback` (`segment`s `artist-picture` and `none`) on the library page of the administration and the detail action `edit-metadata` of an album. Uploaded themes written for version 5 to 8 are still accepted.
    - Additions without a version change: finding, choosing and uploading lyrics. On the page of a song the `form-note` `lyrics-other-version` (lyrics of another version of the song) and the `button`s `search-lyrics` (icon slot `search-online`) and `upload-lyrics` (icon slot `upload`) in the `section` `lyrics`. The `dialog` `lyrics-search` with an `online-search` with `data-owner="lyrics"` and the state `rateLimited`, the part `online-search-form`, the `online-matches` `lyrics` and the values `duration`, `synchronized` and `other-version` of `data-field` (and the states `synchronized` and `static`) of `online-match-detail`, the `form-note`s `artist-hint`, `other-version` and `lyrics-source`, the `button`s `search` and `apply`. The `dialog` `lyrics-upload` with the `form` `lyrics-upload`: the `button` `choose-lyrics-file`, the `form-note` `lyrics-file`, the `field`s `lyrics-text` (a `textarea` as `input` with `data-variant="multiline"`, also on its `field`) and `publish-lyrics` (checkbox), the `button` `save-lyrics` and after saving the `alert` `lyrics-publication`. On Now Playing the part `lyrics-note` (`data-item` `other-version`) in `lyrics`.
    - Additions without a version change: aliases of artists. The `dialog` `artist-aliases`, opened by the detail action `artist-aliases` on the page of an artist (admins, icon slot `edit-aliases`), with `artist-alias-editor` (states `loading`, `ready`, `error`, `add`, `remove` and `import`), `alias-list`, `alias` (`data-source` `admin` or `musicbrainz`), `alias-name` and `alias-source`, the `button`s `remove-alias` (icon slot `alias-remove`), `add-alias` and `import-aliases`, the `form` `add-alias` with the `field` `alias-name` and the `form-note`s `artist-aliases-hint`, `no-aliases` and `artist-aliases-privacy`.
    - Additions without a version change: several artists per song and album. Lists, the player and the pages of songs and albums show every artist on its own: the parts `artist-link` (`data-role` `main` or `featured`), `artist-name` (state `unknown`) and `artist-separator` (`data-kind` `list` or `featuring`) in the `list-cell` `artist`, the `label` of `list-subtitle`, `stage-subtitle` and `queue-pane-subtitle`; on detail pages the `link`s of the `meta-item` `artist` get `data-role` and `artist-separator`s between them, and the page of a song adds the `meta-item` `album-artist` when the album artists differ. The metadata editor of a song has token inputs for the artists and the album artists: `artist-tokens` (states `open`, `empty`, `busy`), `artist-token-list`, `artist-token` (`data-role`, states `known` and `new`) with a `drag-handle` as `button` and the toggle `artist-role`, `artist-suggestions`, `artist-suggestion` (states `known` and `new`) and `artist-tokens-status`; the `field` around it has the states `disabled` and `full`. The library check has the hint `possible-multiple-artists` with `artist-split`, `artist-split-names` and the `button`s `split-artists` and `keep-artist` in `library-issue-actions`. The icon slots `artist-remove`, `artist-match` and `artist-new`. Themes that styled the text of `stage-subtitle` or `queue-pane-subtitle` keep working, since the links inherit their color.
    - Additions without a version change: the video diagnostics, a developer setting of the device. The part `video-diagnostics` (states `stutter` and `smooth`, attribute `data-delivery`) in `video-stage` with `diagnostics-title`, `diagnostics-values`, `diagnostics-value` (`data-field`), `diagnostics-figure`, `diagnostics-log`, `diagnostics-event` (`data-kind`) and `diagnostics-time` and the `button` `copy-video-diagnostics`; the variables `--wmp-video-diagnostics-background`, `--wmp-video-diagnostics-color`, `--wmp-video-diagnostics-alert-color` and `--wmp-video-diagnostics-font-size`; the `section` `developer` of the settings with the `data-field` `video-diagnostics`. The speed of transcodes on the transcoding page of the administration: the `badge` `speed` in `transcode-meta` (states `slow` and `fast`), the state `slow` of `transcode-item` and the `alert` `slow-transcodes` (`data-item`).
- **Version 8:** quick jump to the groups of a list. Changed: in a `list` with two groups or more the `list-group-title` no longer holds the name of the group as text but the button `btn-group-jump` with the name as `label` and the `icon` `group-jump`; a list with one group keeps the text. The library sections of albums (sorted by artist, title or year) and artists (sorted by name) show their tiles in groups: `tile-groups` > `tile-group` > `tile-group-header` > `tile-group-title` and one `tile-list` per group, so a `tile-list` can now sit inside a `tile-group` instead of directly in the `view`; other sort orders keep the plain `tile-list`. Themes that styled the text of `list-group-title` directly (for example `text-overflow`, or `::before` and `::after` on it) have to style `list-group-title > btn-group-jump > label` as well and leave the pseudo-elements of `btn-group-jump` to its hover and focus; themes that laid out `view > tile-list` (for example its margin or columns) should select `tile-list` without the parent or add `tile-group > tile-list`, and style `tile-group-header` and `tile-group-title` like the headings of their sections. Added: the parts `btn-group-jump`, `tile-groups`, `tile-group`, `tile-group-header`, `tile-group-title`, `load-previous`, `group-overview`, `group-overview-header`, `group-overview-title`, `letter-bar`, `letter`, `group-grid`, `group-item`, `group-tile`, `group-tile-detail` and `group-tile-count`, the `indicator` of `group-grid`, `empty-state` in `group-overview` and `btn-close` in `group-overview-header`; the states `zoomed-out` of `list` and `tile-groups`, `current` of `group-tile` and `letter`, `loading`, `ready` and `error` of `group-overview` and `loading` of `load-previous`; the attributes `data-position` of `list-group` and `tile-group`, `data-kind` of `tile-group` and `group-tile` and `data-item` of `letter`; the variables `--wmp-group-tile-min-width`, `--wmp-group-letter-tile-size`, `--wmp-letter-bar-size`, `--wmp-group-zoom-scale` and `--wmp-group-zoom-opacity`; the icon slot `group-jump`. On phones `btn-group-jump` is as high as a touch target, so a heading with two groups or more takes a little more room than one with a single group. Uploaded themes written for version 5 to 7 are still accepted.
    - Additions without a version change: own albums and the organization of the media files. The page `data-view="admin-organize"` with `organize-availability`, `organize-progress`, the `section`s `own-albums` (`own-album-list`, `own-album-item`, `own-album-info`, `own-album-title`, `own-album-meta`), `reorganize` and `organize-log` (`organize-log`, `organize-entry`, `organize-entry-info`, `organize-entry-title`, `organize-entry-meta`, `organize-entry-actions`); the editor of an own album `data-view="admin-own-album"` (states `create` and `edit`) with `cover-drop`, `own-album-tracks`, `own-album-track`, `own-album-track-number`, `own-album-track-info` and `own-album-track-actions`, and the `dialog`s `track-picker` (`track-picker-list`, `track-picker-item`) and `add-to-own-album` (`own-album-choices`, `own-album-choice`); the `dialog` `organize-preview` with `organize-panel`, `organize-summary`, `organize-items`, `organize-item`, `organize-item-header`, `organize-item-title`, `organize-tags`, `organize-tag` and `organize-problem`; the routes of files `path-route`, `path-from`, `path-to`, `path-segment` and `path-separator`; the editor of the layout template in the `section` `file-layout` of the library page with `template-field`, `template-presets` (an active element with `indicator`), `template-tokens`, `template-token`, `template-preview`, `template-preview-list` and `template-preview-item`; the states of these parts, the entry `admin-organize` of `admin-nav`, the menu entry `add-to-own-album` for admins, and the icon slots `admin-organize`, `own-album`, `path-arrow`, `path-separator`, `organize-conflict`, `organize-warning`, `add-to-own-album`, `organize-preview`, `organize-apply`, `organize-undo` and `organize-stop`. On phones the `template-token`s are as high as a touch target (see [Touch targets](#touch-targets)).
    - Additions without a version change: devices and remote control. In `mode-switch` after `cast` the part `devices` (states `local`, `remote`, `offline`, `connecting`, `connected`, `open`) with `btn-devices` (states `local`, `remote`; icon slot `devices`) and the popover `device-picker` (states `open`, `closed`; `data-placement` `above`, `below` or `sheet`; the runtime variables `--wmp-menu-x`, `--wmp-menu-y` and `--wmp-menu-max-height`, the variable `--wmp-device-picker-width`) with `device-picker-title`, the radio group `device-list` (an active element with `indicator`), `device-item` (states `active`, `current`, `allowed`, `blocked`, `online`, `offline`, `playing`, `paused`, `idle`; the icon slots `device-desktop`, `device-phone`, `device-tablet`, `device-tv`, `device-watch` and `device-other`), `device-meta`, the switch `remote-control-toggle` (states `on`, `off`; icon slot `remote-control`) with `switch-track` and `switch-thumb`, and `device-hint` (`data-kind`); `remote-status` in `now-playing-meta`, the state `remote` of `transport` and `data-kind="remote"` of `stage-notice`. While another device plays, `btn-equalizer`, `btn-sleep-timer` (unless a timer runs) and the `segment` `visualization` of `stage-view` and `player-view` are disabled. On the settings page the `section` `devices` with `known-devices`, `known-device` (states `current`, `online`, `offline`, `renamed`, `busy`), `known-device-info`, `known-device-actions`, the `field` `device-name` and the `dialog` `forget-device`.
    - Additions without a version change: playback in the background on iPhone and iPad. The state `plain-audio` of `transport` while the browser plays on the plain path (in the background, without equalizer, crossfade and visualization); the value `background-effects` of `data-item` on the `alert` in `equalizer` and on a `form-note` in the playback settings, the note that the music plays on in the background and the effects rest there. Both use the existing parts, so themes need no change.
    - Additions without a version change: room for the resume notice. The part `resume-notice-space` at the end of `content` while `resume-notice` shows and the runtime variable `--wmp-resume-notice-space` on `app`, so on phones the last rows of a page can be scrolled clear of the notice above the mini player.
    - Additions without a version change: the artist below the title in lists of songs. The part `list-subtitle` (state `other-artist`) after the title `label` in the `list-cell` `title`; in a `list` with the state `has-video` it takes the second row of the grid of the cell, below the `label`. The base shows it on phones for songs with the state `other-artist` and hides it otherwise; a theme that sets its own `display` for the `list-cell` `title` keeps room for it.
    - Additions without a version change: the video in the full-screen player uses the whole room. The `video-ambient` (a `span`) also lies in `player-media`, between the `cover` and `player-video`; in the full-screen player `player-video` and `video-ambient` fill the whole `player-media` instead of the square of the `cover`, `player-video` has a transparent background instead of `--wmp-stage-view-background`, and the `cover` fades out under the shown video. On a phone held sideways the full-screen player shows the cover area on the left and the controls on the right, with `now-playing-actions` at the end of the top row. The parts and states stay the same and the layout of the full-screen player belongs to the fixed mobile base, so themes need no change.
- **Version 7:** the controls of the visualization below the picture. Changed: `visualization-controls` no longer lies in the `visualization` over its bottom edge (shown on hover) but in the `stage`, right after the `stage-views` and only while the visualization view is shown, always visible; the base lays it out as a grid with named areas instead of a centered row that wraps, and no longer positions it absolutely. The `field` `visualization-preset` with its `select` is replaced by the button `btn-preset-picker` (the value `visualization-preset` of `data-field` is gone), which opens the presets as a `context-menu` (`data-kind="visualization-presets"`) above it or, on phones, as a sheet. The full screen of the visualization shows no controls. Themes that placed `visualization-controls` over the picture (`inset`, `translate`, `inline-size: max-content`) or styled `visualization-controls select` have to remove the positioning and style `btn-preset-picker` instead. Added: the part `btn-preset-picker` (states `open` and `closed`), the states `loading` and `ready` of `visualization-controls`, the attribute `data-placement` of `context-menu` (`point`, `above`, `sheet`) with the runtime variables `--wmp-menu-max-height` and `--wmp-menu-anchor-width`, the variables `--wmp-menu-list-max-width`, `--wmp-menu-list-max-height` and `--wmp-sheet-max-height`, the value `visualization-presets` of `data-kind`, and typing to jump to an entry in every `context-menu`. Uploaded themes written for version 5 or 6 are still accepted.
    - Additions without a version change: artist pictures. Tiles and the detail header of artists show their picture: a `cover` with `data-kind="artist"` (also with the icon `artist`), or the collage `artist-collage` with `artist-collage-tile`s; the variable `--wmp-artist-picture-radius` and one for the gap of the collage (removed in version 18); the caption `artist-credit` with `artist-credit-author`, `artist-credit-license` and `artist-credit-source` in `detail-info`; the `dialog` `artist-picture` with `artist-picture-editor`, `picture-sources`, `picture-source`, `picture-source-name`, `picture-source-state`, `artist-match-list`, `artist-match`, `artist-match-name`, `artist-match-details`, `picture-candidate-list`, `picture-candidate`, `picture-candidate-provider`, `picture-candidate-author`, `picture-candidate-license` and `picture-candidate-size` and their states and attributes, `avatar-crop` and `online-section` as children of this dialog; on the library page of the administration the `section` `artist-pictures` and the `field` `artist-picture-names`.
    - Additions without a version change: layout options (see [Layout options](#layout-options)). The variables `--wmp-layout-breadcrumb`, `--wmp-layout-queue-pane`, `--wmp-layout-view-options` and `--wmp-queue-pane-width`; with `--wmp-layout-breadcrumb: header` the `breadcrumb` is a child of `header` after `nav-history` (grid area `breadcrumb` of `header`, with base templates for `header:has(> [data-part='breadcrumb'])`). With `--wmp-layout-view-options: on` `view-switch` opens the view menu (the `menuitemradio` entries `view-grouped` and `view-list` with the icon slots `view-grouped` and `view-list`); the plain list has the state `ungrouped` of `list` and one `list-group` without `list-group-header` and `list-group-info`. With `--wmp-layout-queue-pane: docked` the `app` has the child `queue-pane` after `content` (grid area `queue-pane`, with a base template for `app:has(> [data-part='queue-pane'])`) with the new parts `queue-pane-header`, `queue-pane-title`, `queue-pane-subtitle` and `queue-pane-summary`, the `segmented-control` `queue-pane-view`, the state `empty` of `queue-pane-header`, the values `count` and `duration` of `data-field` on the `label`s of `queue-pane-summary` and the variable `--wmp-cover-size-queue-pane`. Themes that set none of the variables keep their DOM and layout.
    - Additions without a version change: forgetting the results of the lyrics lookup. On the library page of the administration the `section` `lyrics-lookups` with the part `lyrics-lookups` (states `loading`, `has-results` and `empty`), its `stat-item`s `not-found`, `instrumental` and `wait` and the `button` `forget-lyrics-lookups`; on the page of a song the `form-note` `lyrics-lookup` (states `not-found` and `instrumental`) and the `button` `forget-lyrics-lookup` in the `section` `lyrics`; the icon slot `forget-lyrics-lookup`.
    - Additions without a version change: blocked uploaded themes. The state `blocked` of `theme-item`, the `badge` token `blocked` in `theme-meta` and the states `outdated` and `blocked` of `theme-problems`, see [Checks after an update](#checks-after-an-update).
    - Additions without a version change: the intensity of the visualizations, the speed of Milkdrop and color schemes. On the settings page the `field` `visualization-intensity` (a `segmented-control` with the `segment`s `normal` and `reduced`) and the `field` `visualization-milkdrop-speed` (a `select`); the attribute `data-intensity` of `visualization` and `player-visualization`; the button `btn-color-scheme-picker` (states `open` and `closed`) with the icon slot `color-scheme`, the state `has-color-schemes` and the grid area `scheme` of `visualization-controls`, and the value `visualization-color-schemes` of `data-kind` on `context-menu`.
- **Version 6:** playlist covers as a grid. Changed: a `playlist-cover` is a 2x2 grid of the new `playlist-cover-tile`s (attribute `data-index`, state `changing`), and its `playlist-cover-slide`s lie in these tiles instead of directly in the `playlist-cover`; the base no longer stacks all slides of the cover and fades between them, but slides a new song cover into one tile at a time. `playlist-cover` carries only `--wmp-item-count` (no longer `--wmp-active-index`), and `data-count` goes up to 12. Added: the state `rotating` of `playlist-cover`, the states `loading` and `entering` and the attribute `data-from` of `playlist-cover-slide`, the variables `--wmp-playlist-cover-gap`, `--wmp-playlist-cover-slide-duration`, `--wmp-playlist-cover-slide-easing` and `--wmp-playlist-cover-fade-duration`. Themes that styled `playlist-cover > playlist-cover-slide` have to style `playlist-cover-tile > playlist-cover-slide`. Uploaded themes written for version 5 are still accepted.
- **Version 5:** visualizations. Changed: the `visualization` is no longer a placeholder: the state `placeholder` is gone, its `icon` and `label` moved into the new `visualization-message`, and the base lays out the `visualization` as a positioned box (no longer a grid) with the background `--wmp-stage-view-background`; themes that styled `visualization > icon` or `visualization > label` have to style `visualization-message > icon` and `visualization-message > label`; `btn-fullscreen` also lies in `visualization-controls`, so theme rules for `btn-fullscreen` that should only apply to the video need `video-stage > btn-fullscreen`. Added: the states `idle`, `loading`, `waiting`, `running`, `paused`, `unsupported`, `failed` and `fullscreen` of `visualization` and its attribute `data-module`; the parts `visualization-canvas`, `visualization-message`, `visualization-controls`, `btn-preset-previous`, `btn-preset-next` and `btn-auto-change` (states `on` and `off`, `aria-pressed`); the values `visualization-preset` and `visualization-auto-change` of `data-field`; the icon slots `preset-previous`, `preset-next` and `auto-change`.
    - Additions without a version change: the full-screen player and long titles. The parts `swipe-grip` and `player-view-switch` (states `open` and `closed`, with the `segmented-control` `player-view`) in `transport`; `player-media` (states `cover`, `video`, `visualization` and `loading`) around the `cover` of `now-playing-mini`, with `player-video` and `player-visualization` in the full-screen player; `marquee` (states `fit`, `overflow`, `waiting`, `scrolling` and `end`) inside `now-playing-title`, `now-playing-artist`, `compact-player-title` and `compact-player-artist`, which hold their text there now; the states `view-switch`, `dragging`, `settling` and `dismissing` of `transport`; the variable `--wmp-marquee-fade-size` and the runtime variables `--wmp-marquee-distance`, `--wmp-marquee-duration`, `--wmp-swipe-offset`, `--wmp-swipe-progress` and `--wmp-swipe-duration`. In the full-screen player `now-playing-mini` opens and closes `player-view-switch` (`aria-expanded` tells that now).
    - Additions without a version change: the motion system (see [Motion](#motion)). The variables `--wmp-motion-duration-fast`, `--wmp-motion-duration-medium`, `--wmp-motion-duration-slow`, `--wmp-motion-duration-fade`, `--wmp-motion-easing-standard`, `--wmp-motion-easing-enter`, `--wmp-motion-easing-exit`, `--wmp-motion-scale` and `--wmp-motion-press-scale`; the base now animates hover and press, the `indicator` of groups while the person works with them, `context-menu`s, `dialog`s, the drawer and the collapsing sidebar, pages and entries of lists. The drawer on phones slides with these variables (it used to take `0.2s`). Existing parts and states are unchanged; a theme with its own `transition` on a pressed part keeps `scale` in it to keep the press.
    - Additions without a version change: the logo as a link and touch targets on phones. The `logo` in `header` is an `a` that leads to the start page (it was a `span`; its children stay the same, the base sets `color: inherit` and no underline); the `checkbox` of a `review-item` lies in the new part `review-select` (a `label`, state `disabled`), which takes the touch; the variable `--wmp-touch-target-size` and the minimum sizes of [Touch targets](#touch-targets) below 64rem; there `--wmp-field-height` is `2.75rem` (was `2.5rem`), the `meta-item`s of `list-group-meta` stand in a wrapping row, and the `seek` of the full-screen player is as high as a touch target.
    - Additions without a version change: the video badge in lists of songs. The `badge` of a song with a video comes before the title `label` in the `list-cell` `title` (it used to follow it); the state `has-video` of `list` while one of its songs has a video, in which the base gives the `list-column` and the `list-cell`s `title` a column of the new variable `--wmp-list-badge-width` for the badge, so the titles stay in line. Themes that put space before the badge (`margin-inline-start`) should drop it.
    - Additions without a version change: the ambient light of videos. The parts `video-ambient` (states `off`, `waiting`, `running`, `paused` and `static`) between `video-backdrop` and `video` in `video-stage`, and two `video-ambient-canvas`es in it (states `current` and `previous`); the variables `--wmp-video-ambient-intensity`, `--wmp-video-ambient-blur`, `--wmp-video-ambient-saturation`, `--wmp-video-ambient-scale`, `--wmp-video-ambient-transition-duration` and `--wmp-video-ambient-fade-duration`; the runtime variable `--wmp-video-ambient-color`; the `data-field` `video-ambient` on the settings page.
    - Additions without a version change: the recap and the statistics. The pages `data-view="recap"`, `statistics`, `shared-recaps` and `shared-recap` with their states, `recap-nav` and `recap-nav-item`, `recap-period` (the `segmented-control` `recap-period` and the `field-row` `custom-period`), `recap-layout`, `recap-stage`, `recap-panel`, the story `recap-story` (attributes `data-recap-design` and `data-decoration`, states `playing`, `paused` and `loading`) with `recap-backdrop`, `recap-progress`, `recap-progress-segment`, `recap-progress-fill`, `recap-slides`, `recap-slide` (`data-kind`), `recap-cover`, `recap-slide-title`, `recap-figure`, `recap-figure-label`, `recap-ranking`, `recap-ranking-item` (`data-rank`), `recap-rank`, `recap-ranking-info`, `recap-ranking-title`, `recap-ranking-subtitle`, `recap-ranking-value`, `recap-facts`, `recap-fact`, `recap-fact-value`, `recap-caption`, `recap-controls`, `btn-recap-previous`, `btn-recap-pause` and `btn-recap-next`; `recap-export`; `recap-share-list`, `recap-share-item`, `recap-share-info`, `recap-share-title`, `recap-share-meta` and `recap-share-actions`; the bar chart `chart`, `chart-bars`, `chart-bar`, `chart-bar-fill`, `chart-bar-label` and `chart-tooltip` with the runtime variable `--wmp-bar-value`; the tables `stats-table-scroll`, `stats-table`, `stats-table-row`, `stats-table-heading` and `stats-table-cell`; `--wmp-progress-value` also on `recap-progress-segment`; the recap variables (`--wmp-recap-background-start` to `--wmp-recap-transition-duration`), `--wmp-chart-height` and `--wmp-chart-bar-color`; further values of `data-item`, `data-field` and `data-column`; the icon slots `tree-recap`, `tree-statistics`, `tree-shared-recaps`, `recap`, `statistics`, `shared-recaps`, `recap-previous`, `recap-next`, `save-picture` and `save-video`; the node `recap` of the sidebar tree with `statistics` and `shared-recaps`.
    - Additions without a version change: clearing the playback state and a compact administration navigation. On the settings page the `section` `resume` with a `form-note`, an `alert` after clearing, the `button` `clear-playback-state` and its `dialog` `clear-playback-state` with the `button` `confirm-clear-playback-state`. The base gives `admin-nav-item` the font size `--wmp-font-size-s` and the side padding `--wmp-space-s`, so all pages of `admin-nav` fit in one row next to the sidebar in a window 1280 pixels wide, also in German; themes that widen the entries should keep that. In the library, `source-filter` is also shown for genres and years.
    - Additions without a version change: the library check of the administration. The page `data-view="admin-checks"` with the `section`s `check-status` and `issues`, `library-check-status` and its states, `library-issue-filters` (the `segmented-control`s `issue-type` and `issue-sort`), `library-issue-list`, `library-issue-item` with `data-item` and its states, `library-issue-info`, `library-issue-meta`, `library-issue-title`, `library-issue-detail` and `library-issue-actions`; the optional `badge` of a `segment` (tokens `count`, `problem`, `hint`, `all`, `empty`); the states of `empty-state` on this page; the entry `admin-checks` of `admin-nav`, the job `library-check`, further values of `data-item` and `data-field`, and the icon slot `admin-checks`.
    - Additions without a version change: smart playlists. Tiles of smart playlists (`data-kind="smart-playlist"`) among the playlists with the new part `tile-badge`, their entries in the sidebar (icon slot `tree-smart-playlist`); the page `data-view="smart-playlist"` with `smart-summary`, `smart-summary-intro`, `smart-summary-rules`, `smart-summary-rule` and `smart-summary-order` and the `meta-item` `kind`; the editor `data-view="smart-playlist-edit"` (states `create` and `edit`) with `form` `data-kind="smart-playlist"`, `smart-templates`, `smart-rules`, `smart-rule` (state `invalid`, attributes `data-kind` and `data-values`) and `smart-rule-values`; new values of `data-field` and `data-item` (menu entries `edit-rules` and `convert` of a smart playlist; actions `edit-rules` and `convert` of its page, `create-smart-playlist` on the playlist overview); the variable `--wmp-list-columns-smart-playlist` and the icon slots `tree-smart-playlist`, `smart-playlist`, `create-smart-playlist`, `convert-playlist` and `remove-rule`.
    - Additions without a version change: the mini player (compact mode). `btn-compact` is no longer disabled: it opens and closes the mini player (`aria-pressed`, states `on` and `off`). The parts `compact-player` (attribute `data-kind` with `window` or `inline`, states `idle`, `playing`, `paused`, `loading` and `video`), `compact-player-panel`, `compact-player-media` (states `cover` and `video`), `compact-player-video`, `compact-player-info` (state `empty`), `compact-player-title`, `compact-player-artist`, `compact-player-seek` (state `disabled`), `compact-player-time` (state `empty`, with `time-elapsed` and `time-duration`), `compact-player-controls` (with `btn-prev`, `btn-play` and `btn-next`), `compact-player-volume` (with `btn-mute` and `volume`) and `btn-compact-close`; the variables `--wmp-compact-player-color`, `--wmp-compact-player-background`, `--wmp-compact-player-width` and `--wmp-compact-player-height`; the icon slot `expand-player`.
    - Additions without a version change: autoplay. The toggle button `btn-autoplay` (states `on` and `off`, `aria-pressed`) between `btn-crossfade` and `btn-stop` with the icon slot `autoplay`; in the mobile full-screen player the second row holds `btn-mute`, the volume and `btn-stop`, and a third row `btn-crossfade` and `btn-autoplay`; the `section` `autoplay` after the `queue-list` in `queue` (states `loading`, `ready` and `empty`, `aria-busy`) with a `section-title` (`h3`), the `button` `turn-off-autoplay`, `autoplay-hint`, `autoplay-list`, `autoplay-item` (state `video-only`), `autoplay-item-info`, `autoplay-item-title`, `autoplay-item-artist`, `autoplay-item-duration`, `autoplay-item-actions` (`button` `remove` and `btn-item-menu`) and `autoplay-status`; the state `autoplay` of `queue-item`; the `data-field`s `autoplay` and `autoplay-video-only` on the settings page.
    - Additions without a version change: context menus. One context menu for songs (in lists, on tiles of the home page and in search), albums, artists, playlists, queue entries and Now Playing (right click, long press, the menu key and Shift+F10); entries that do not apply stay in the menu, disabled; submenus (a nested `context-menu` with `data-kind="submenu"`, `menu-item` with `aria-haspopup`, `aria-expanded` and `aria-controls`, the part `submenu-indicator`); the button `btn-item-menu` in `tile-item`, in the `list-cell` `favorite`, in `queue-item-actions` and in `stage-actions`, hidden by the base where a pointer can hover; `tile-item` is a containing block (`position: relative`) and the `list-cell` `favorite` a flex row; several selected `list-row`s in lists of songs (`aria-multiselectable` on `list`); new values of `data-item` in the menus; the icon slots `item-menu`, `watch-video`, `show-files`, `rate` and `submenu`. The defaults of `--wmp-list-columns`, `--wmp-list-columns-playlist` and `--wmp-list-columns-recently-played` end in `minmax(2rem, auto)`, so the favorite column makes room for `btn-item-menu` on touch screens; themes that set these variables should do the same.
    - Additions without a version change: several media folders. On the library page of the administration the `section` of the media folders (`data-item="media-sources"`) with the `button` `add-source` in `view-actions`, `source-list`, `source-item` and its states, `source-info`, `source-name`, `source-path`, `source-meta` with the `badge` tokens `active`, `inactive`, `unavailable`, `watched` and `media-path`, and `source-actions` with the `button`s `toggle`, `edit` and `delete`; `issue-source` in `issue-item`; in the library `source-filter` after `scope-switch`.
    - Additions without a version change: outdated uploaded themes. The part `theme-problems` in `theme-item`, the state `outdated` of `theme-item`, the `badge` token `outdated` in `theme-meta` and the code `svg.not_cleaned`, see [Checks after an update](#checks-after-an-update).
    - Additions without a version change: fonts in uploaded themes. A theme package can contain WOFF2 fonts for `@font-face` (see [Fonts of an uploaded theme](#fonts-of-an-uploaded-theme)), with the limit `Themes__MaxFontBytes` and the code `font.invalid`.
    - Additions without a version change: more themes and their variants. The themes Meadow (`meadow`), Daylight (`daylight`), Accent (`accent`, light and dark), Pinstripe (`pinstripe`), Clear Glass (`clear-glass`, light and dark), Classic 9x (`classic-9x`) and Skinned (`skinned`); the attribute `data-theme-variant` on the root element (see [Variants](#variants)); the runtime variables `--wmp-cover-color` and `--wmp-cover-color-contrast` on the root element; the theme picker of the settings (`section` `appearance` with the `field`s `theme` and `theme-appearance`, the parts `theme-picker` with an `indicator` and the runtime variables of an active element, `theme-option` with `data-item` and `data-variants`, `theme-preview` with `data-kind` and the state `missing`, `theme-preview-image` and `theme-variants`); the time display `transport-time` (state `empty`) with `time-elapsed` and `time-duration` in `transport`, hidden by the base. The default of `--wmp-profile-secondary-opacity` is `0.7` instead of `0.55`, so the label of the built-in admin keeps 4.5:1. Fixes of the base: the knob of a vertical `slider` (the bands of the `equalizer`) sits at the level of its fill, measured against `--wmp-equalizer-slider-height` (before, it stayed near the bottom); `now-playing-artist`, `queue-item-artist`, `queue-item-duration` and `equalizer-scale` are no longer dimmed with `opacity`, the last three take `--wmp-color-text-muted` instead; an `equalizer` in the state `off` fades only the `slider-fill`s and `slider-thumb`s of its bands, no longer the whole `equalizer-bands`, so scale, values and band names keep their contrast.
    - Additions without a version change: the review inbox of the administration. The entry `btn-review-inbox` of `header` (states `pending`, `empty`, `active`; a `badge` `unreviewed` with the number) without a grid area of its own, the empty cell for it in the base layouts of `header`; the page `data-view="admin-review"` with `review-filters` (the `segmented-control`s `review-filter` and `review-sort`), `review-bulk`, `review-list`, `review-item`, `review-info`, `review-title`, `review-meta` and `review-tags` and their states; the page of a song `data-view="admin-review-track"` with `review-actions`, `review-nav` and the state `finished` of `empty-state`; the tokens `unreviewed`, `reviewed` and `missing-tag` of `badge`, the entry `admin-review` of `admin-nav`, further values of `data-item` and `data-field`, and the icon slots `review-inbox`, `admin-review`, `tags-missing`, `review-done`, `review-skip`, `review-previous` and `review-next`.
    - Additions without a version change: PINs of the profiles. On the profile selection the lock symbol `profile-lock` in `profile-tile` (state `protected`) and the PIN entry `pin-entry` with `pin-entry-title`, `pin-entry-actions` and the digit pad `pin-pad` (`pin-field`, `pin-dots` with `data-count`, `pin-dot`, `pin-keys`, `pin-key` with `data-key`) and their states; the PIN page `data-view="settings-pin"` with the `data-field` values `pin`, `pin-confirmation` and `pin-status`, the `section` `pin` of the settings page, the `badge` token `pin` in `user-meta`, further values of `data-item` and the icon slots `profile-lock`, `pin-delete`, `pin-submit`, `has-pin` and `reset-pin`.
    - Additions without a version change: pictures of the profiles. `avatar-image` in `avatar` and the state `image` of `avatar`; the avatar dialog (`dialog` `avatar`) with `avatar-editor` and its states, the built-in pictures `avatar-presets`, `avatar-preset` and `avatar-preset-image`, the cropping `avatar-crop` (state `dragging`), `avatar-crop-frame`, `avatar-crop-image` and `avatar-crop-preview` with the runtime variables `--wmp-crop-scale`, `--wmp-crop-x` and `--wmp-crop-y`; the `section` `avatar` of the settings page with the `form-note` `avatar-status`, further values of `data-item` and `data-field` and the icon slot `change-avatar`.
    - Additions without a version change: the visualization A-Force and the quality of the visualizations. The value `aforce` of `data-module`, the attribute `data-quality` of `visualization` (`low`, `medium`, `high`), the `segmented-control` `visualization-module` (`segment`s `milkdrop` and `aforce`) at the end of `visualization-controls`, and on the settings page the `field` `visualization-quality` (a `segmented-control` with the `segment`s `auto`, `low`, `medium` and `high`).
    - Additions without a version change: the visualization BlackCap. The value `blackcap` of `data-module` and the `segment` `blackcap` at the end of the `segmented-control` `visualization-module`.
    - Additions without a version change: the backup page of the administration (`backup-status` with its states, `backup-list`, `backup-item` with `data-kind` and the state `busy`, `backup-info`, `backup-name`, `backup-meta`, `backup-actions`, `data-view="admin-backups"`, the entry `admin-backups` of `admin-nav`, the job `database-backup`, the tokens `schedule`, `manual` and `migration` of `badge`, further values of `data-item` and `data-field`) with the icon slots `admin-backups` and `backup`.
    - Additions without a version change: the back button `btn-detail-back` of the detail pages (album, artist, genre, year, song, playlist, "Recently played") before `detail-header` and of the metadata editor in `dialog-header`, with the icon slot `detail-back`. Pages with lists stay in the background while another page is shown and keep their content and position for back and forward.
    - Additions without a version change: the file selection per song in the administration. The page `data-view="admin-files"` with `file-selection-filters` (the `segmented-control`s `file-filter` and `file-sort`), `file-selection-list`, `file-selection-item` and its states, `file-selection-info` and `file-selection-title`; the page of the files of a song `data-view="admin-track-files"` with the radio groups `file-choices` (an active element with `indicator`) and `file-choice` and their states; `file-path` and `file-meta` in these parts, the tokens `selected`, `missing`, `embedded`, `active` and `best` of `badge`, the entry `admin-files` of `admin-nav`, the `link` `choose-files` and the `button` `reset-file-selection`, with the icon slot `admin-files`.
    - Additions without a version change: lyrics. The `stage` is a size container (`wavemp-stage`) and shows the `segment`s of `stage-actions` with their icons only below `32rem`. The `segment` `lyrics` at the end of the `segmented-control` `stage-view` with the icon slot `view-lyrics`, the value `lyrics` of `data-kind` on `stage-view` and of the state of `stage`; the parts `lyrics` (states `synchronized` and `static`, `data-words`), `lyrics-lines`, `lyrics-line` (states `past`, `active` and `upcoming`, `data-index`, `data-empty`, `aria-current`), `lyrics-line-button` and `lyrics-word` (states `past`, `active` and `upcoming`); the runtime variables `--wmp-line-progress` and `--wmp-word-progress` and `--wmp-item-count` and `--wmp-active-index` on `lyrics`; the variables `--wmp-lyrics-color`, `--wmp-lyrics-muted-color`, `--wmp-lyrics-active-scale` and `--wmp-lyrics-transition-duration`. For admins the `section` `lyrics` on the page of a song with the `form-note` `lyrics-status` and the `button` `download-lyrics` (icon slot `download-lyrics`), the `field` `download-lyrics` on the library page of the administration, the job `lyrics-download` and the token `lyrics` of the `badge` of a file.
    - Additions without a version change: cover rules. For admins the `section` `cover-rule` on the page of an album and of a song with a `form` holding `cover-preview` (states `loading`, `ready`, `empty`), the `field` `cover-rule` (a `segmented-control` with the `segment`s `inherit`, `album-first` and `track-first`) and the `button` `save-cover-rule`; on the library page of the administration the `field` `cover-priority` (a `segmented-control` with the `segment`s `album-first` and `track-first`).
    - Additions without a version change: casting. In `mode-switch` the part `cast` (states `chromecast`, `airplay`, `available`, `insecure`, `disconnected`, `connecting`, `connected`, `no-devices`, `hint`) with `btn-cast` (states `disconnected`, `connecting`, `connected`) and `cast-hint` (states `open`, `closed`), the icon slot `cast`, `cast-status` in `now-playing-meta`, `data-kind="cast"` on `stage-notice`, and the `form-note` `cast-effects` on the settings page. While casting, `btn-crossfade`, `btn-equalizer`, the `segment` `visualization` of `stage-view` and the fields `replay-gain`, `equalizer`, `crossfade` and `crossfade-albums` of the settings are disabled.
    - Additions without a version change: scrobbling. On the settings page the `section` `scrobbling` with `scrobble-list`, `scrobble-item` (`data-item`, states `connected`, `not-connected`, `authorization-failed`, `unavailable` and `busy`), `scrobble-info`, `scrobble-name`, `scrobble-meta` and `scrobble-actions`, the `badge` tokens of these states in `scrobble-meta`, the token dialog `scrobbling-token`; the page `data-view="settings-scrobbling-lastfm"` (states `connecting` and `failed`) that Last.fm returns to; further values of `data-item` and `data-field`.
    - Additions without a version change: uploaded themes, see [Uploaded themes](#uploaded-themes). The theme page of the administration (`data-view="admin-themes"`, the entry `admin-themes` of `admin-nav` with its icon slot, the `section`s `theme-upload` and `themes`) with `theme-list`, `theme-item` (`data-item`, `data-variants`, state `busy`), `theme-info`, `theme-name`, `theme-meta`, `theme-actions` (`button`s `replace` and `delete`), the `theme-preview` of a `theme-item`, the `link` `theme-template`, the `button` `upload-theme` with the icon slot `upload` and the list of the problems of a rejected package (`theme-errors`, `theme-error` with the code as `data-item`, `theme-error-location`, `theme-error-message`). The theme picker of the settings page also lists the uploaded themes. The base lets the `admin-nav` wrap onto further rows instead of scrolling sideways, so all its pages fit on tablets as well.
    - Additions without a version change: the online search for album info. For admins the `button` `search-online` (icon slot `search-online`) in `detail-actions` of a song and an album opens the `dialog` `online-search` with `online-search` (attribute `data-owner`, states `loading`, `ready`, `applying`, `applied`, `disabled`, `unavailable`, `notFound`, `error`), `online-section` and `online-section-title`, the radio group `online-matches` (an active element with `indicator`) with `online-match` (state `selected`, runtime variable `--wmp-agreement`), `online-match-title`, `online-match-artist`, `online-match-album`, `online-match-release`, `online-match-detail` and `online-match-agreement`, and the table `online-compare` with `online-compare-head`, `online-compare-row` (`data-field`, `data-active`, states `missing`, `different`, `same`, `unknown` and for the cover `none`, `loading`, `ready`, `missing`, `error`), `online-compare-field`, `online-compare-current` and `online-compare-suggested`; on the library page of the administration the `section` `online-metadata` with the `form` `online-metadata-settings` and its `field`s.
    - Additions without a version change: keyboard shortcuts. The overview of the shortcuts (key ?, or the new entry `shortcuts` of the profile menu with the icon slot `keyboard-shortcuts`) is the `dialog` `shortcuts` with `shortcut-overview`, `shortcut-group`, `shortcut-group-title`, `shortcut-list`, `shortcut-item`, `shortcut-description`, `shortcut-keys`, `shortcut-combo`, `shortcut-key` (attribute `data-key`), `shortcut-key-separator` and `shortcut-hint`, with the variables `--wmp-key-color`, `--wmp-key-background`, `--wmp-key-border-color` and `--wmp-key-size`.
    - Additions without a version change: resuming playback. The part `resume-notice` in `transport` ("Continue listening from" another device, `role="status"`) with an `icon`, a `label` holding `resume-device`, and the `button`s `btn-resume` and `btn-dismiss-resume`; the icon slot `resume-device`.
    - Fixes without a version change: the bottom navigation. The mobile base lays out every `bottom-nav-item` the same way (`icon` above `label`, both centered, icons at the same height in all entries, at most two centered lines of label) and gives it a padding at the top and bottom, so an entry with a long label grows together with its highlight instead of pushing its icon out of it; the entry of Now Playing shows a short label and carries the full one as `title` and `aria-label`. The regression of the shipped themes photographs the bottom navigation of `phone-now-playing` on its own as well (`phone-now-playing-bottom-nav`).
- **Version 4:** fixes from the first test on phones and tablets. Changed: the `video` lies over the whole `video-stage` with a transparent background and always shows its picture whole and centered, also for portrait videos and in full screen; the free areas around it show the background of the `video-stage` and the new `video-backdrop`, so themes that styled the background of the `video` have to style the `video-stage` or the `video-backdrop` instead; `app` pads the safe areas at the top and at the sides (showing `--wmp-theme-color`) instead of the mobile `header`, and the transport bar on the desktop pads the safe area at the bottom; the page never scrolls, `sidebar` and `content` are containing blocks and contain their overscroll; the `list` is one grid whose `list-header`, `list-group`, `list-group-rows` and `list-row` are subgrids, so `list-group` no longer has grid areas and `list-header` no longer has a margin at its start, and the padding at the start and end of rows moved to their first and last `list-column` and `list-cell`; the `label` of the column header `favorite` is visually hidden; icons in buttons (`data-variant`) no longer inherit `--wmp-icon-fill` from their area but take the text color of the button, unless the theme sets `--wmp-icon-fill` on the button or its `icon`; mutually exclusive options are segmented controls: the buttons `btn-view-cover`, `btn-view-video` and `btn-view-visualization` are replaced by the `segment`s `cover`, `video` and `visualization` of the `segmented-control` `stage-view` in `stage-actions`, and the `button`s of `scope-switch` by the `segment`s `all-music` and `my-music` of the `segmented-control` `scope`, both checked with `aria-checked` instead of `aria-pressed`; `stage-actions` and `scope-switch` lost their `role="group"`; the ReplayGain mode on the settings page, the role in the dialog of a profile and the hardware acceleration on the transcoding page are segmented controls instead of `select`s; the `queue-list` shows only the last three played entries before the current one, and `queue-item-info` is a grid with the `cover` of the song in its first column, spanning title and artist. Added: the part `video-backdrop`, the attribute `data-orientation` on `video-stage`, the runtime variable `--wmp-video-aspect-ratio` and the variable `--wmp-theme-color`, which the app also hands to the browser as theme color; the toggle button `btn-crossfade` (states `on` and `off`, `aria-pressed`) between `btn-repeat` and `btn-stop` with the icon slot `crossfade`, in the mobile full-screen player in the second row between the volume and `btn-stop`; the parts `segmented-control` (`role="radiogroup"`, `data-item`, `aria-disabled`, `aria-invalid`, the runtime variables `--wmp-item-count`, `--wmp-active-index`, `--wmp-indicator-x` and `--wmp-indicator-width`) and `segment` (`role="radio"`, `aria-checked`) with an `indicator`, and the values `role` and `hardware-acceleration` of `data-field`; the collapsible sidebar on the desktop with the button `btn-sidebar-toggle`, the states `collapsed` and `expanded` of `sidebar`, the variable `--wmp-sidebar-collapsed-width` and the icon slots `sidebar-collapse` and `sidebar-expand`; the `cover` in `queue-item-info` with the variable `--wmp-cover-size-queue` and the attribute `start` of `queue-list`.
    - Theme-capable groups: every group with one active entry (`tabs`, `bottom-nav`, `admin-nav`, `tree`, `color-picker` and `segmented-control`) has an `indicator` as first child and carries the runtime variables of its active entry, see [Active element of a group](#active-element-of-a-group). Changed: `tabs`, `bottom-nav`, `admin-nav`, `tree` and `color-picker` are containing blocks (`position: relative`) with a new first child; the `indicator` of a `tab` is `aria-hidden`. Added: the `indicator` of these groups, the runtime variables `--wmp-item-count`, `--wmp-active-index`, `--wmp-indicator-x` and `--wmp-indicator-width` on them and the new runtime variables `--wmp-indicator-y` and `--wmp-indicator-height` (also on `segmented-control`), `--wmp-item-count` and `--wmp-active-index` on `rating` and `playlist-cover`, and the documented states `on` and `off` of the `button` `power` of `equalizer-controls`.
- **Version 3:** cover, video and visualization on the stage, with a fade. Changed: `btn-video` is replaced by `btn-view-video`, one of the three buttons `btn-view-cover`, `btn-view-video` and `btn-view-visualization`, of which the chosen view is pressed; `stage-actions` is shown for every current song, not only for songs with a video; the `cover` and the `video-stage` of the stage no longer lie directly in `stage` but each in a `stage-view` inside `stage-views`, so themes that address `stage > cover`, `stage cover` or `stage > video-stage` have to use `stage-view > cover` and `stage-view > video-stage`; the `video` is muted and follows the music. Added: the state `visualization` of `stage`, the parts `stage-views`, `stage-view` (with `data-kind` and the states `active`, `loading` and `failed`), `stage-notice`, `visualization` (state `placeholder`) and the `btn-view-*` buttons, the variables `--wmp-stage-transition-duration` and `--wmp-stage-view-background`, and for admins the `section` `video-sync` on the page of a song with a video (`field` `video-offset`, `button` `save-video-offset`). The icon slots `view-cover`, `view-video` and `view-visualization` now belong to the content.
    - Additions without a version change: the versions on the settings page, a `section` `about` with a `stat-list` whose `stat-item`s carry `data-field` `app-version` and `server-version`.
    - Additions without a version change: equalizer, crossfade and sleep timer. The page `data-view="equalizer"` below Now Playing with the parts `equalizer` (states `on` and `off`), `equalizer-controls`, `equalizer-bands`, `equalizer-band` (`data-kind` `preamp` or `band`, `data-frequency`), `equalizer-value` and `equalizer-scale`; the vertical `slider` (`data-orientation`, `aria-orientation`) with the variable `--wmp-equalizer-slider-height`; in `mode-switch` the button `btn-equalizer` (states `on` and `off`) and the sleep timer `sleep-timer` (states `off`, `duration`, `end-of-track`, `end-of-queue` and `fading`) with `btn-sleep-timer` and `sleep-timer-remaining`; on mobile the full-screen player shows `mode-switch` below the transport controls; new values of `data-field` (`equalizer`, `crossfade`, `crossfade-albums`, `sleep-timer-fade`, `equalizer-preset`) and `data-item` (`power`, `reset`, `open-equalizer` and the entries of the sleep timer menu), `section-title` on the settings page and the icon slots `equalizer`, `sleep-timer` and `reset`.
- **Version 2:** favorites, ratings and the home page. Changed: the lists of songs have the new columns `rating` (stars) and `favorite` (heart) at their end, so the defaults of `--wmp-list-columns`, `--wmp-list-columns-playlist` and `--wmp-list-columns-recently-played` have two more columns; the new part `now-playing-actions` of `transport` takes the start of the grid area `mode-switch`, which now ends at the end of its cell (`justify-self: end`). Themes that set these variables have to add the new columns; themes that rearrange `transport` have to place `now-playing-actions`. Added: the parts `btn-favorite`, `rating`, `rating-star`, `scope-switch`, `now-playing-actions`, `shelf`, `shelf-header`, `shelf-title` and `shelf-actions`, their states, the attribute `data-value`, the home page (`data-view="home"`, tab and bottom navigation entry `home`), the library section `favorites`, the tile kind `track`, the `meta-item` `rating` on the page of a song, new values of `data-item` (menu entry `favorite`; detail action `favorite`; `all-music`, `my-music`; the rows `playlists`, `recently-played`, `recently-added`, `favorites`, `top-rated` of `shelf`), the sort key `sort-rating`, the variables `--wmp-favorite-color`, `--wmp-rating-color` and `--wmp-shelf-tile-width` and the icon slots `home`, `track`, `favorite`, `favorite-off`, `rating-star`, `rating-star-off`, `add-favorite` and `remove-favorite`; `tree-favorites` is no longer reserved.
    - Additions without a version change: videos. The `stage` shows the video of songs with one (`stage-actions`, `btn-video`, `video-stage`, `video`, `btn-fullscreen`, the states `video` and `cover` of `stage` and `fullscreen` of `video-stage`) and the icon slot `exit-fullscreen`; `fullscreen` is no longer reserved and belongs to the content. The notice `unsupported` of `transport-message` now means that the server cannot transcode the song.
    - Additions without a version change: the transcoding page of the administration (`transcoding-status`, `transcode-list`, `transcode-item`, `transcode-info`, `transcode-title`, `transcode-meta`, `transcode-actions`, `data-view="admin-transcoding"`, the entry `admin-transcoding` of `admin-nav`, further values of `data-item` and the tokens of `badge` and `transcode-item`) with the icon slot `admin-transcoding`.
- **Version 1:** first version with the app shell, the base components and the theme Midnight.
    - Additions without a version change: the profile selection (`profile-select`, `profile-select-title`, `profile-select-hint`, `profile-list`, `profile-item`, `profile-tile`, `avatar`, `avatar-initials`), the profile menu `btn-profile` with the new header area `btn-profile`, the settings page (`profile-summary`, `data-view="settings"`), the profile administration (`view-actions`, `user-list`, `user-item`, `user-info`, `user-name`, `user-meta`, `user-actions`, `data-view="admin-users"`), the base components `alert`, `form`, `select`, `field-hint`, `field-error`, `color-picker` and `color-swatch`, the icon slots `switch-profile` and `manage-profiles`, the variables `--wmp-profile-select-color`, `--wmp-profile-select-background`, `--wmp-avatar-color`, `--wmp-profile-secondary-opacity`, `--wmp-avatar-size`, `--wmp-avatar-size-l` and `--wmp-swatch-size` and the runtime variables `--wmp-profile-color` and `--wmp-swatch-color`.
    - Additions without a version change: the administration (`admin-nav`, `admin-nav-item`, `section`, `section-title`, `scan-status`, `progress`, `progress-track`, `progress-fill`, `stat-list`, `stat-item`, `stat-value`, `run-list`, `run-item`, `run-meta`, `issue-list`, `issue-item`, `issue-path`, `disclosure`, `disclosure-summary`, `job-list`, `job-item`, `job-info`, `job-name`, `job-meta`, `job-actions`, `data-view="admin-library"` and `data-view="admin-jobs"`), the base component `checkbox` with `data-variant="checkbox"` on `field`, the attribute `data-item` (`menu-item` already carried it, now it is documented), the states of `admin-nav-item`, `scan-status`, `job-item`, `run-item`, `progress` and the new tokens of `badge`, the icon slots `administration`, `admin-library`, `admin-jobs`, `scan` and `run-job`, the variables `--wmp-progress-height`, `--wmp-progress-track-background` and `--wmp-progress-fill-background` and the runtime variable `--wmp-progress-value`. The profile menu entry `manage-profiles` became `administration`.
    - Additions without a version change: the library with tiles (`tile-list`, `tile-item`, `tile`, `tile-title`, `tile-subtitle`, attribute `data-kind`), detail pages (`detail-header`, `detail-info`, `detail-title`, `data-view` `library-album`, `library-artist`, `library-genre`, `library-year`, `library-track`) and the search (`data-view="library-search"`), the part `cover-image`, the button `load-more` with the state `loading`, the files of a song for admins (`file-list`, `file-item`, `file-path`, `file-meta` and their states), the state `video-only` of `list-row` and `badge` (in addition to `has-video`, which keeps its meaning), `aria-busy` on `view`, `menuitemradio` entries with `aria-checked` in the sort options, further values of `data-field` and `data-item` (also on `section`), `link` in `meta-value`, `view` and `section`, the icon slots `album`, `artist`, `genre`, `year`, `go-to-album` and `go-to-artist` and the variables `--wmp-cover-size-l` and `--wmp-tile-width`. The sort button `sort` is active where a list can be sorted.
    - Additions without a version change: the metadata editor of a song for admins in a `dialog` (`detail-actions` with the `button` `edit-metadata`, `field-row`, `form-note`, `data-field` on its `field`s, the menu entry `edit-metadata` in the menu of a song). Disabled inputs (`input:disabled`) are greyed out by the base; an open `dialog` fits the screen and scrolls its `dialog-body`.
    - Additions without a version change: the cache page of the administration (`cache-usage`, `data-view="admin-cache"`, the entry `admin-cache` of `admin-nav`, further values of `data-item`) with the base component `meter` (`meter-track`, `meter-fill`, `role="meter"` with `aria-valuenow`), which uses the variables of `progress`, the runtime variable `--wmp-meter-value` and the icon slot `admin-cache`.
    - Additions without a version change: the player. The transport bar plays (`transport-message` with its states, the state `loading` of `transport`), Now Playing shows the current song (`stage-info`, `stage-title`, `stage-subtitle`) and the queue (`queue`, `queue-list`, `queue-item` with the states `current` and `played` and `aria-current`, `queue-item-info`, `queue-item-title`, `queue-item-artist`, `queue-item-duration`, `queue-item-actions`). The reserved state `playing` of `list-row` is now set. `data-field` on the `field`s of the settings, new values of `data-item` (menu entries `play`, `play-next`, `add-to-queue`; detail actions `play`, `shuffle`; queue buttons) and the icon slots `play-now`, `play-next`, `add-to-queue`, `shuffle-play`, `move-up`, `move-down`, `remove-from-queue` and `clear-queue`.
    - Additions without a version change: the playlists. Tiles of playlists (`data-kind` `playlist` and `recently-played`) with `playlist-cover` and `playlist-cover-slide`, the pages `data-view="playlist"` and `data-view="recently-played"` with `drag-handle` and the columns `handle`, `album` and `detail`, the dialog "Add to playlist" (`playlist-choices`, `playlist-choice`, `playlist-choice-count`), the states `busy` of `list` and `playlist-choice` and `active` of `playlist-cover-slide`, the attribute `data-count`, new values of `data-item` (menu entries `add-to-playlist`, `move-up`, `move-down`, `remove-from-playlist`; actions `rename`, `cover`, `remove-cover`, `delete`, `create-playlist`) the variables `--wmp-list-columns-playlist` and `--wmp-list-columns-recently-played` and the icon slots `tree-recently-played`, `tree-playlist`, `playlist`, `recently-played`, `drag-handle`, `add-to-playlist`, `remove-from-playlist` and `change-cover`.
