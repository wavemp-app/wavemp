<script setup lang="ts">
import { computed, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import BaseSlider from '@/components/base/BaseSlider.vue'
import { useFormat } from '@/composables/useFormat'
import type { StreamingNowPlaying } from '@/streaming/presentation'

/**
 * The remote control of a streaming service on its page: what plays there with its artwork, the
 * position, the controls and the volume. The slot takes the choice of the device.
 */
const props = withDefaults(
    defineProps<{
        now: StreamingNowPlaying
        /** Name of the service, e.g. "Spotify". */
        service: string
        disabled?: boolean
    }>(),
    { disabled: false },
)

const emit = defineEmits<{
    play: []
    pause: []
    previous: []
    next: []
    seek: [seconds: number]
    volume: [volume: number]
}>()

const { t } = useI18n()
const format = useFormat()
const titleId = useId()

const idle = computed(() => props.now.playback === 'idle')
const playing = computed(() => props.now.playback === 'playing')
const positionText = computed(
    () => `${format.duration(props.now.position)} / ${format.duration(props.now.duration)}`,
)
</script>

<template>
    <section data-part="streaming-remote" :data-state="now.playback" :aria-labelledby="titleId">
        <BaseCover :src="now.artworkUrl ?? null" />
        <div data-part="streaming-now">
            <h2 :id="titleId" data-part="streaming-title">
                {{ now.title ?? t('streaming.remote.nothingPlaying', { service }) }}
            </h2>
            <p v-if="now.artist" data-part="streaming-artist">{{ now.artist }}</p>
            <p data-part="streaming-source">
                {{
                    now.device
                        ? t('streaming.transport.sourceOnDevice', { service, device: now.device })
                        : t('streaming.transport.source', { service })
                }}
            </p>
        </div>
        <div data-part="streaming-seek" :data-state="idle ? 'disabled' : undefined">
            <BaseSlider
                :model-value="now.position"
                :min="0"
                :max="Math.max(now.duration, 1)"
                :step="1"
                :large-step="10"
                :label="t('player.seek')"
                :value-text="positionText"
                :disabled="idle || disabled"
                @update:model-value="emit('seek', $event)"
            />
            <span data-part="transport-time" aria-hidden="true">
                <span data-part="time-elapsed">{{ format.duration(now.position) }}</span>
                <span data-part="time-duration">{{ format.duration(now.duration) }}</span>
            </span>
        </div>
        <div data-part="streaming-controls" role="group" :aria-label="t('player.controls')">
            <BaseButton
                data-item="previous"
                variant="icon"
                icon="previous"
                :label="t('player.previous')"
                :disabled="idle || disabled"
                @click="emit('previous')"
            />
            <BaseButton
                data-item="play"
                variant="primary"
                :icon="playing ? 'pause' : 'play'"
                :label="playing ? t('player.pause') : t('player.play')"
                :state="now.playback"
                :disabled="idle || disabled"
                @click="playing ? emit('pause') : emit('play')"
            />
            <BaseButton
                data-item="next"
                variant="icon"
                icon="next"
                :label="t('player.next')"
                :disabled="idle || disabled"
                @click="emit('next')"
            />
        </div>
        <div v-if="now.volume !== undefined" data-part="streaming-volume">
            <BaseSlider
                :model-value="now.volume"
                :step="0.05"
                :large-step="0.1"
                :label="t('player.volume')"
                :value-text="format.percent(now.volume)"
                :disabled="disabled"
                @update:model-value="emit('volume', $event)"
            />
        </div>
        <slot />
        <a
            v-if="now.externalUrl"
            data-part="link"
            data-item="open-external"
            :href="now.externalUrl"
            target="_blank"
            rel="noopener noreferrer"
        >
            <BaseIcon name="open-external" />
            <span data-part="label">{{ t('streaming.remote.openAt', { service }) }}</span>
        </a>
    </section>
</template>
