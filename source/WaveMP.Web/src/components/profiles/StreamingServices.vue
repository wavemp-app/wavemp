<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { type ServiceKey } from '@/api/generated/schema'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import ServiceKeyItem from '@/components/services/ServiceKeyItem.vue'
import YouTubeConnection from '@/components/profiles/YouTubeConnection.vue'
import { useFormat } from '@/composables/useFormat'
import { getServiceKeys } from '@/serviceKeys/serviceKeyApi'
import { useStreamingStore } from '@/stores/streaming'
import { getSpotifyAuthorization } from '@/streaming/api'
import {
    isAcceptedRedirectUri,
    spotifyAppsUrl,
    spotifyCallbackRoute,
    spotifyConnectionStateKey,
    spotifyRedirectUri,
    streamingErrorKey,
} from '@/streaming/presentation'

/**
 * The streaming services of the current profile: the Spotify app of the profile (its own
 * developer app with a guide) and the connection to the Spotify account, and whether Apple Music
 * is offered on this server, and the Google account for the import of playlists of YouTube Music.
 * WaveMP remote-controls these accounts; their music never passes it.
 */
const { t } = useI18n()
const router = useRouter()
const format = useFormat()
const streaming = useStreamingStore()

const keys = ref<ServiceKey[]>([])
const keysStatus = ref<'loading' | 'ready' | 'error'>('loading')
const busy = ref(false)
const message = ref<{ tone: 'error' | 'success'; text: string } | null>(null)

const redirectUri = computed(() =>
    spotifyRedirectUri(router.resolve({ name: spotifyCallbackRoute }).href, window.location.origin),
)
const redirectAccepted = computed(() => isAcceptedRedirectUri(redirectUri.value))
const values = computed(() => ({ 'spotify-redirect': redirectUri.value }))
const spotifyKey = computed(() => keys.value.find((key) => key.service === 'Spotify'))
const state = computed(() => streaming.spotifyState)
const connection = computed(() => streaming.spotifyConnection)
const connectedAt = computed(() =>
    connection.value?.connectedAt
        ? format.date(connection.value.connectedAt, { dateStyle: 'medium', timeStyle: 'short' })
        : '',
)

async function loadKeys(): Promise<void> {
    try {
        keys.value = (await getServiceKeys('profile'))?.services ?? []
        keysStatus.value = 'ready'
    } catch {
        keysStatus.value = 'error'
    }
}

function changed(key: ServiceKey): void {
    keys.value = [...keys.value.filter((entry) => entry.service !== key.service), key]
    void streaming.load()
}

function removed(): void {
    void loadKeys()
    void streaming.load()
}

async function connect(): Promise<void> {
    if (busy.value) {
        return
    }

    busy.value = true
    message.value = null
    try {
        const authorization = await getSpotifyAuthorization(redirectUri.value)
        if (!authorization?.url) {
            throw new Error('No authorization address')
        }

        window.location.assign(authorization.url)
    } catch (error) {
        message.value = { tone: 'error', text: t(streamingErrorKey(error)) }
        busy.value = false
    }
}

async function test(): Promise<void> {
    if (busy.value) {
        return
    }

    busy.value = true
    message.value = null
    try {
        const tested = await streaming.test()
        message.value =
            tested?.status === 'Connected'
                ? { tone: 'success', text: t('streaming.spotify.testWorking') }
                : { tone: 'error', text: t('streaming.errors.authorizationFailed') }
    } catch (error) {
        message.value = { tone: 'error', text: t(streamingErrorKey(error)) }
    } finally {
        busy.value = false
    }
}

async function disconnect(): Promise<void> {
    if (busy.value) {
        return
    }

    busy.value = true
    message.value = null
    try {
        await streaming.disconnect()
        message.value = { tone: 'success', text: t('streaming.spotify.disconnected') }
    } catch (error) {
        message.value = { tone: 'error', text: t(streamingErrorKey(error)) }
    } finally {
        busy.value = false
    }
}

onMounted(() => {
    void loadKeys()
    void streaming.load()
})
</script>

<template>
    <BaseAlert v-if="keysStatus === 'error'" tone="error" :message="t('services.loadError')" />
    <ul v-else data-part="service-list" :aria-label="t('streaming.settingsList')">
        <ServiceKeyItem
            :service="'Spotify'"
            :service-key="spotifyKey"
            :values="values"
            :disabled="keysStatus !== 'ready'"
            scope="profile"
            @changed="changed"
            @removed="removed"
        >
            <p v-if="!redirectAccepted" data-part="form-note" data-field="redirect-warning">
                {{ t('streaming.spotify.redirectWarning') }}
            </p>
            <div
                data-part="streaming-connection"
                data-item="spotify"
                :data-state="busy ? `${state} busy` : state"
            >
                <span data-part="service-meta">
                    <span data-part="badge" :data-state="state">
                        <span data-part="label">{{ t(spotifyConnectionStateKey(state)) }}</span>
                    </span>
                    <span v-if="connection?.accountName" data-part="label" data-field="account">{{
                        t('streaming.spotify.account', { name: connection.accountName })
                    }}</span>
                    <span v-if="connectedAt" data-part="label" data-field="connected-at">{{
                        t('streaming.spotify.connectedAt', { time: connectedAt })
                    }}</span>
                </span>
                <p
                    v-if="state === 'connected' && connection?.premium === false"
                    data-part="form-note"
                    data-field="premium"
                >
                    {{ t('streaming.spotify.premiumHint') }}
                </p>
                <p
                    v-if="state === 'authorization-failed'"
                    data-part="form-note"
                    data-field="authorization-failed"
                >
                    {{ t('streaming.spotify.authorizationFailedHint') }}
                </p>
                <div data-part="service-actions">
                    <BaseButton
                        v-if="state === 'not-connected' || state === 'authorization-failed'"
                        data-item="connect"
                        variant="primary"
                        icon="sign-in"
                        :label="
                            state === 'authorization-failed'
                                ? t('streaming.spotify.reconnect')
                                : t('streaming.spotify.connect')
                        "
                        :disabled="busy || !redirectAccepted"
                        @click="connect"
                    />
                    <BaseButton
                        v-if="state === 'connected'"
                        data-item="test-connection"
                        icon="test-service"
                        :label="t('streaming.spotify.test')"
                        :disabled="busy"
                        @click="test"
                    />
                    <BaseButton
                        v-if="state === 'connected' || state === 'authorization-failed'"
                        data-item="disconnect"
                        icon="sign-out"
                        :label="t('streaming.spotify.disconnect')"
                        :disabled="busy"
                        @click="disconnect"
                    />
                </div>
                <p v-if="state === 'connected'" data-part="form-note" data-field="revoke">
                    {{ t('streaming.spotify.revokeHint') }}
                    <a
                        data-part="link"
                        data-item="spotify-apps"
                        :href="spotifyAppsUrl"
                        target="_blank"
                        rel="noopener noreferrer"
                        >{{ t('streaming.spotify.revokeLink') }}</a
                    >
                </p>
                <BaseAlert
                    v-if="message"
                    data-field="connection-result"
                    :tone="message.tone"
                    :message="message.text"
                />
            </div>
        </ServiceKeyItem>
    </ul>
    <div
        data-part="streaming-connection"
        data-item="apple-music"
        :data-state="streaming.appleMusicAvailable ? 'available' : 'unavailable'"
    >
        <h3 data-part="service-name">{{ t('streaming.services.appleMusic') }}</h3>
        <span data-part="service-meta">
            <span
                data-part="badge"
                :data-state="streaming.appleMusicAvailable ? 'available' : 'unavailable'"
            >
                <span data-part="label">{{
                    streaming.appleMusicAvailable
                        ? t('streaming.appleMusic.available')
                        : t('streaming.appleMusic.unavailable')
                }}</span>
            </span>
        </span>
        <p data-part="form-note">
            {{
                streaming.appleMusicAvailable
                    ? t('streaming.appleMusic.availableHint')
                    : t('streaming.appleMusic.unavailableHint')
            }}
        </p>
        <p v-if="streaming.appleMusicAvailable" data-part="form-note">
            <BaseLink
                :to="{ name: 'streaming', params: { service: 'apple-music' } }"
                data-item="open-apple-music"
                >{{ t('streaming.appleMusic.open') }}</BaseLink
            >
        </p>
    </div>
    <p data-part="form-note" data-field="terms">{{ t('streaming.terms') }}</p>
    <YouTubeConnection />
</template>
