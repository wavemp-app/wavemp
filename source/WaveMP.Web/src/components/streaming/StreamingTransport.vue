<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseMarquee from '@/components/base/BaseMarquee.vue'
import BaseSlider from '@/components/base/BaseSlider.vue'
import { useFormat } from '@/composables/useFormat'
import { useStreamingStore } from '@/stores/streaming'
import { streamingServicePresentation, type StreamingServiceId } from '@/streaming/presentation'

/**
 * The transport bar while a streaming service plays: the same parts as the bar of the own player
 * (transport with data-source), so a theme styles both alike. WaveMP only remotes the service here;
 * the audio plays at the service (another device of the account, or MusicKit in this browser).
 */
const props = defineProps<{
    service: StreamingServiceId
}>()

const { t } = useI18n()
const router = useRouter()
const format = useFormat()
const streaming = useStreamingStore()

const now = computed(() => streaming.nowPlaying)
const name = computed(() => t(streamingServicePresentation(props.service).nameKey))
const playing = computed(() => now.value.playback === 'playing')
const idle = computed(() => now.value.playback === 'idle')
const tokens = computed(() => [now.value.playback, 'streaming'].join(' '))
const error = computed(() =>
    props.service === 'spotify' ? streaming.spotifyError : streaming.appleMusicError,
)
const source = computed(() =>
    now.value.device
        ? t('streaming.transport.sourceOnDevice', { service: name.value, device: now.value.device })
        : t('streaming.transport.source', { service: name.value }),
)
const positionText = computed(
    () => `${format.duration(now.value.position)} / ${format.duration(now.value.duration)}`,
)

function togglePlayback(): void {
    if (playing.value) {
        streaming.pause()
    } else {
        streaming.play()
    }
}

function openService(): void {
    void router.push({ name: 'streaming', params: { service: props.service } })
}
</script>

<template>
    <section
        data-part="transport"
        :data-source="service"
        :data-state="tokens"
        :aria-label="t('streaming.transport.label', { service: name })"
    >
        <div data-part="seek" :data-state="idle ? 'disabled' : undefined">
            <BaseSlider
                :model-value="now.position"
                :min="0"
                :max="Math.max(now.duration, 1)"
                :step="1"
                :large-step="10"
                :label="t('player.seek')"
                :value-text="positionText"
                :disabled="idle"
                @update:model-value="streaming.seek($event)"
            />
        </div>
        <span
            data-part="transport-time"
            aria-hidden="true"
            :data-state="idle ? 'empty' : undefined"
        >
            <span data-part="time-elapsed">{{ format.duration(now.position) }}</span>
            <span data-part="time-duration">{{ format.duration(now.duration) }}</span>
        </span>
        <button
            type="button"
            data-part="now-playing-mini"
            :data-state="now.title ? undefined : 'empty'"
            @click="openService"
        >
            <span data-part="player-media" data-state="cover">
                <BaseCover :src="now.thumbnailUrl ?? now.artworkUrl ?? null" />
            </span>
            <span data-part="now-playing-meta">
                <BaseMarquee
                    part="now-playing-title"
                    :text="now.title ?? t('streaming.transport.nothingPlaying', { service: name })"
                />
                <BaseMarquee part="now-playing-artist" :text="now.artist ?? ''" />
                <span data-part="streaming-source" :data-source="service">{{ source }}</span>
            </span>
            <span data-part="label">{{ t('streaming.transport.open', { service: name }) }}</span>
        </button>
        <p data-part="transport-message" role="status" :data-state="error ? 'error' : 'empty'">
            {{ error ? t(error) : '' }}
        </p>
        <div data-part="transport-controls" role="group" :aria-label="t('player.controls')">
            <BaseButton
                part="btn-prev"
                variant="icon"
                icon="previous"
                :label="t('player.previous')"
                :disabled="idle"
                @click="streaming.previous()"
            />
            <BaseButton
                part="btn-play"
                variant="round"
                :icon="playing ? 'pause' : 'play'"
                :label="playing ? t('player.pause') : t('player.play')"
                :state="now.playback"
                :disabled="idle"
                @click="togglePlayback"
            />
            <BaseButton
                part="btn-next"
                variant="icon"
                icon="next"
                :label="t('player.next')"
                :disabled="idle"
                @click="streaming.next()"
            />
            <div v-if="now.volume !== undefined" data-part="volume">
                <BaseSlider
                    :model-value="now.volume"
                    :step="0.05"
                    :large-step="0.1"
                    :label="t('player.volume')"
                    :value-text="format.percent(now.volume)"
                    @update:model-value="streaming.setVolume($event)"
                />
            </div>
        </div>
        <div data-part="mode-switch" role="group" :aria-label="t('player.modes')">
            <BaseButton
                part="btn-own-music"
                variant="icon"
                icon="own-music"
                :label="t('streaming.transport.ownMusic')"
                @click="streaming.deactivate()"
            />
        </div>
    </section>
</template>
