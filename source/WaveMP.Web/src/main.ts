import { createApp } from 'vue'
import { createPinia } from 'pinia'

import './styles/index.css'
import App from './App.vue'
import router, { historyEntries } from './router'
import { historyEntriesKey } from './router/entries'
import { createWaveMpI18n } from './i18n'
import { registerDefaultShortcuts } from './shortcuts/defaults'
import { appLocale } from './i18n/locales'
import { useSessionStore } from './stores/session'
import { shownTheme } from './composables/useThemeSync'
import { defaultThemeChoice } from './themes/choice'
import { firstThemeChoice } from './themes/deviceTheme'
import { readCustomThemes } from './themes/custom'
import { applyTheme, customThemes, darkModeMediaQuery, restoreThemeColor } from './themes/themes'
import { watchStatusBarSide } from './themes/statusBar'
import { rememberLaunchTheme, restoreScrollAfterRestart } from './themes/launchStatusBar'

// The remembered profile is restored before the first navigation, so the route guard knows it.
const pinia = createPinia()
const session = useSessionStore(pinia)
session.restore()

// The language of the profile applies once one is selected; before that the browser language
// (useLocaleSync keeps it in line afterwards).
const locale = appLocale(session.isAuthenticated ? session.language : null)
document.documentElement.lang = locale

// index.html loads the default theme; the remembered theme of this device (its own one, otherwise
// the theme of the profile) replaces it before the first paint of the app (useThemeSync follows
// changes afterwards). Uploaded themes come from the
// remembered list until the list of the server is loaded. Until the stylesheet of the theme is
// loaded, the status bar shows the theme color of the last start.
restoreThemeColor()
customThemes.value = readCustomThemes()
const systemDark = window.matchMedia?.(darkModeMediaQuery).matches ?? false
const firstTheme = shownTheme(
    session.isAuthenticated && session.profile
        ? firstThemeChoice(session.profile.id, session.theme)
        : defaultThemeChoice,
    systemDark,
)
applyTheme(firstTheme.id, firstTheme.variant)
// The installed app on the iPad keeps the status bar of this theme while it runs; a change of the
// theme on the settings page starts the app again (themes/launchStatusBar.ts).
rememberLaunchTheme()

// A status bar beside the page (outer screen of a foldable iPhone) gets a strip of its own
// (statusBar.ts, layout.css).
watchStatusBarSide()

// The keyboard shortcuts are defined before the app starts: conflicting ones throw here.
registerDefaultShortcuts()

const app = createApp(App)

app.use(pinia)
app.use(router)
app.use(createWaveMpI18n(locale))
app.provide(historyEntriesKey, historyEntries)

// Mount after the first navigation, so that pages without the shell never show it.
// After a restart for the status bar the page returns to its place.
void router.isReady().then(() => {
    app.mount('#app')
    restoreScrollAfterRestart()
})
