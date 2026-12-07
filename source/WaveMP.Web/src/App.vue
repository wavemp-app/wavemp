<script setup lang="ts">
import { onMounted, watch } from 'vue'
import { RouterView, useRoute, useRouter } from 'vue-router'
import AppPage from '@/components/shell/AppPage.vue'
import AppShell from '@/components/shell/AppShell.vue'
import { useLocaleSync } from '@/composables/useLocaleSync'
import { useThemeSync } from '@/composables/useThemeSync'
import { useSessionStore } from '@/stores/session'

const route = useRoute()
const router = useRouter()
const session = useSessionStore()

useLocaleSync()
useThemeSync()

// The session can end while a page is open (rejected token): then the profile selection opens
// and leads back to the page afterwards.
watch(
    () => session.isAuthenticated,
    (authenticated) => {
        if (!authenticated && !route.meta.public) {
            void router.replace({ name: 'profiles', query: { redirect: route.fullPath } })
        }
    },
)

// The remembered profile may have changed on another device (name, role, language).
onMounted(() => {
    if (session.isAuthenticated) {
        void session.refresh()
    }
})
</script>

<template>
    <!--
        The strip under the status bar belongs to the page, not to a view: one element from the start
        on, kept over every change between the profile selection and the app. iOS takes the color of the
        opaque status bar of the installed app from it and on the iPad did not take it from a strip that
        a view added later (layout.css). The strip at the right edge is shown only while the status bar
        is beside the page (themes/statusBar.ts).
    -->
    <div data-part="status-bar-backdrop" aria-hidden="true"></div>
    <div data-part="status-bar-side" aria-hidden="true"></div>
    <RouterView v-if="route.meta.bare" />
    <AppShell v-else>
        <AppPage />
    </AppShell>
</template>
