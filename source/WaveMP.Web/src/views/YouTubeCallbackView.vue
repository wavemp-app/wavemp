<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { useYouTubeStore } from '@/stores/youTube'
import { youTubeErrorKey } from '@/youtube/presentation'

/**
 * Google sends the browser back here after the user allowed (or refused) WaveMP, with a code and
 * the state of the request in the query. The server exchanges the code for the connection of the
 * profile; then the page goes on to the playlists, where the import starts.
 */
const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const youTube = useYouTubeStore()

const state = ref<'connecting' | 'failed'>('connecting')
const error = ref('')

function query(name: string): string {
    const value = route.query[name]
    return typeof value === 'string' ? value.trim() : ''
}

onMounted(async () => {
    const code = query('code')
    const requestState = query('state')
    if (query('error') !== '' || code === '' || requestState === '') {
        state.value = 'failed'
        error.value = t('youtube.errors.canceled')
        return
    }

    try {
        await youTube.connect(code, requestState)
        await router.replace({ name: 'playlists' })
    } catch (failure) {
        state.value = 'failed'
        error.value = t(youTubeErrorKey(failure))
    }
})
</script>

<template>
    <div
        data-part="view"
        data-view="settings-streaming-youtube"
        :data-state="state"
        :aria-busy="state === 'connecting' ? 'true' : undefined"
    >
        <p v-if="state === 'connecting'" data-part="form-note" data-field="youtube-status">
            {{ t('youtube.connecting') }}
        </p>
        <template v-else>
            <BaseAlert tone="error" :message="error" />
            <p data-part="form-note">
                <BaseLink
                    :to="{ name: 'settings', hash: '#streaming' }"
                    data-item="back-to-settings"
                    >{{ t('streaming.backToSettings') }}</BaseLink
                >
            </p>
        </template>
    </div>
</template>
