<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import { listRandomTracks } from '@/collection/api'
import { usePlayerStore } from '@/stores/player'

/**
 * "Shuffle all": plays songs of the whole library (or of the "my music" and the media folder the
 * page is filtered by) that the server draws at random for the profile. The server never draws a
 * song with the thumbs down and draws songs with more stars more often, so the songs play in the
 * order of the draw, not shuffled again.
 */
const props = defineProps<{
    myMusic?: boolean
    sourceId?: string
}>()

/** Songs drawn at once; the maximum of the API. */
const drawnSongs = 100

const { t } = useI18n()
const player = usePlayerStore()
const status = ref<'idle' | 'loading' | 'empty' | 'error'>('idle')

async function shuffleAll(): Promise<void> {
    status.value = 'loading'
    try {
        const page = await listRandomTracks({
            limit: drawnSongs,
            myMusic: props.myMusic || undefined,
            sourceId: props.sourceId,
        })
        const tracks = (page?.items ?? []).filter((track) => track.hasAudio)
        if (tracks.length === 0) {
            status.value = 'empty'
            return
        }

        player.playTracks(tracks, 0, { shuffle: false })
        status.value = 'idle'
    } catch {
        status.value = 'error'
    }
}
</script>

<template>
    <div data-part="library-actions" :aria-busy="status === 'loading' ? 'true' : undefined">
        <BaseButton
            data-item="shuffle-all"
            icon="shuffle-play"
            :label="t('library.shuffleAll')"
            :disabled="status === 'loading'"
            @click="shuffleAll"
        />
        <BaseAlert v-if="status === 'error'" tone="error" :message="t('library.shuffleAllError')" />
        <BaseAlert v-else-if="status === 'empty'" :message="t('library.shuffleAllEmpty')" />
    </div>
</template>
