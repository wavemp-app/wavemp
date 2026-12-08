<script setup lang="ts">
import { computed, onMounted } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRoute, useRouter } from 'vue-router'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseSegmentedControl, {
    type SegmentOption,
} from '@/components/base/BaseSegmentedControl.vue'
import AppleMusicPanel from '@/components/streaming/AppleMusicPanel.vue'
import SpotifyPanel from '@/components/streaming/SpotifyPanel.vue'
import { useStreamingStore } from '@/stores/streaming'
import {
    isStreamingServiceId,
    streamingServicePresentation,
    streamingServices,
    type StreamingServiceId,
} from '@/streaming/presentation'

/**
 * The page of a streaming service, apart from the own music: WaveMP remotes the account of the
 * profile at the service. What plays there never passes WaveMP and is never saved by it.
 */
const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const streaming = useStreamingStore()

const service = computed<StreamingServiceId>(() =>
    isStreamingServiceId(route.params.service) ? route.params.service : 'spotify',
)
const name = computed(() => t(streamingServicePresentation(service.value).nameKey))

/** The services the profile can open: Spotify once its app is set up, Apple Music once offered. */
const offered = computed(() =>
    streamingServices.filter((entry) =>
        entry.id === 'spotify'
            ? streaming.spotifyState !== 'not-configured'
            : streaming.appleMusicAvailable,
    ),
)
const options = computed<SegmentOption[]>(() =>
    offered.value.map((entry) => ({ value: entry.id, label: t(entry.nameKey) })),
)
const selected = computed({
    get: () => service.value,
    set: (value: string) => void router.push({ name: 'streaming', params: { service: value } }),
})
const available = computed(() => offered.value.some((entry) => entry.id === service.value))

onMounted(() => {
    void streaming.load()
})
</script>

<template>
    <div
        data-part="view"
        data-view="streaming"
        :data-source="service"
        :data-state="streaming.status"
        :aria-busy="streaming.status === 'loading' || undefined"
    >
        <BaseSegmentedControl
            v-if="options.length > 1"
            v-model="selected"
            item="streaming-service"
            :label="t('streaming.title')"
            :options="options"
        />
        <p data-part="streaming-notice" :data-source="service">
            {{ t('streaming.notice', { service: name }) }}
        </p>
        <div v-if="streaming.active" data-part="view-actions">
            <BaseButton
                data-item="own-music"
                icon="own-music"
                :label="t('streaming.transport.ownMusic')"
                @click="streaming.deactivate()"
            />
        </div>
        <template v-if="streaming.status === 'error'">
            <BaseAlert tone="error" :message="t('streaming.loadError')" />
            <div data-part="view-actions">
                <BaseButton
                    data-item="retry"
                    :label="t('library.retry')"
                    @click="streaming.load()"
                />
            </div>
        </template>
        <template v-else-if="streaming.status === 'ready'">
            <div v-if="!available" data-part="empty-state" data-state="not-configured">
                <p data-part="empty-state-title">
                    {{ t('streaming.notSetUpTitle', { service: name }) }}
                </p>
                <p data-part="empty-state-text">
                    {{
                        service === 'spotify'
                            ? t('streaming.spotify.setUpText')
                            : t('streaming.appleMusic.setUpText')
                    }}
                </p>
                <p v-if="service === 'spotify'" data-part="empty-state-text">
                    <BaseLink
                        :to="{ name: 'settings', hash: '#streaming' }"
                        data-item="streaming-settings"
                        >{{ t('streaming.openSettings') }}</BaseLink
                    >
                </p>
            </div>
            <SpotifyPanel v-else-if="service === 'spotify'" />
            <AppleMusicPanel v-else />
        </template>
    </div>
</template>
