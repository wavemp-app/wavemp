<script setup lang="ts">
import { computed, onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { useFormat } from '@/composables/useFormat'
import { useYouTubeStore } from '@/stores/youTube'
import { getYouTubeAuthorization } from '@/youtube/api'
import {
    googleConnectionsUrl,
    isAcceptedGoogleRedirectUri,
    youTubeCallbackRoute,
    youTubeConnectionStateKey,
    youTubeErrorKey,
    youTubeRedirectUri,
} from '@/youtube/presentation'

/**
 * The Google account of the current profile for the import of playlists of YouTube Music: its
 * state, connect (through the OAuth client the admin set up on the server), test and disconnect.
 * WaveMP only reads the playlists of the account; it neither plays nor downloads anything.
 */
const { t } = useI18n()
const router = useRouter()
const format = useFormat()
const youTube = useYouTubeStore()

const busy = ref(false)
const message = ref<{ tone: 'error' | 'success'; text: string } | null>(null)

const redirectUri = computed(() =>
    youTubeRedirectUri(router.resolve({ name: youTubeCallbackRoute }).href, window.location.origin),
)
const redirectAccepted = computed(() => isAcceptedGoogleRedirectUri(redirectUri.value))
const state = computed(() => youTube.state)
const connection = computed(() => youTube.connection)
const connectedAt = computed(() =>
    connection.value?.connectedAt
        ? format.date(connection.value.connectedAt, { dateStyle: 'medium', timeStyle: 'short' })
        : '',
)
const hintKey = computed(() => {
    switch (state.value) {
        case 'not-configured':
            return 'youtube.notConfiguredHint'
        case 'authorization-failed':
            return 'youtube.authorizationFailedHint'
        default:
            return ''
    }
})

async function run(action: () => Promise<void>): Promise<void> {
    if (busy.value) {
        return
    }

    busy.value = true
    message.value = null
    try {
        await action()
    } catch (error) {
        message.value = { tone: 'error', text: t(youTubeErrorKey(error)) }
    } finally {
        busy.value = false
    }
}

function connect(): Promise<void> {
    return run(async () => {
        const authorization = await getYouTubeAuthorization(redirectUri.value)
        if (!authorization?.url) {
            throw new Error('No authorization address')
        }

        window.location.assign(authorization.url)
    })
}

function test(): Promise<void> {
    return run(async () => {
        const tested = await youTube.test()
        message.value =
            tested?.status === 'Connected'
                ? { tone: 'success', text: t('youtube.testWorking') }
                : { tone: 'error', text: t('youtube.authorizationFailedHint') }
    })
}

function disconnect(): Promise<void> {
    return run(async () => {
        await youTube.disconnect()
        message.value = { tone: 'success', text: t('youtube.disconnected') }
    })
}

onMounted(() => {
    void youTube.load()
})
</script>

<template>
    <div
        data-part="streaming-connection"
        data-item="youtube"
        :data-state="busy ? `${state} busy` : state"
        :aria-busy="youTube.status === 'loading' ? 'true' : undefined"
    >
        <h3 data-part="service-name">{{ t('youtube.title') }}</h3>
        <span data-part="service-meta">
            <span data-part="badge" :data-state="state">
                <span data-part="label">{{ t(youTubeConnectionStateKey(state)) }}</span>
            </span>
            <span v-if="connection?.accountName" data-part="label" data-field="account">{{
                t('youtube.account', { name: connection.accountName })
            }}</span>
            <span v-if="connectedAt" data-part="label" data-field="connected-at">{{
                t('youtube.connectedAt', { time: connectedAt })
            }}</span>
        </span>
        <p data-part="form-note" data-field="hint">{{ t('youtube.hint') }}</p>
        <BaseAlert
            v-if="youTube.status === 'error'"
            data-field="load-error"
            tone="error"
            :message="t('youtube.errors.unavailable')"
        />
        <p v-if="hintKey" data-part="form-note" :data-field="state">{{ t(hintKey) }}</p>
        <p
            v-if="state !== 'not-configured' && state !== 'connected' && !redirectAccepted"
            data-part="form-note"
            data-field="redirect-warning"
        >
            {{ t('youtube.redirectWarning') }}
        </p>
        <div v-if="state !== 'not-configured'" data-part="service-actions">
            <BaseButton
                v-if="state === 'not-connected' || state === 'authorization-failed'"
                data-item="connect"
                variant="primary"
                icon="sign-in"
                :label="
                    state === 'authorization-failed' ? t('youtube.reconnect') : t('youtube.connect')
                "
                :disabled="busy || !redirectAccepted"
                @click="connect"
            />
            <BaseButton
                v-if="state === 'connected'"
                data-item="test-connection"
                icon="test-service"
                :label="t('youtube.test')"
                :disabled="busy"
                @click="test"
            />
            <BaseButton
                v-if="state === 'connected' || state === 'authorization-failed'"
                data-item="disconnect"
                icon="sign-out"
                :label="t('youtube.disconnect')"
                :disabled="busy"
                @click="disconnect"
            />
        </div>
        <p v-if="state === 'connected'" data-part="form-note" data-field="import">
            <BaseLink :to="{ name: 'playlists' }" data-item="open-playlists">{{
                t('youtube.importHint')
            }}</BaseLink>
        </p>
        <p v-if="state === 'connected'" data-part="form-note" data-field="revoke">
            {{ t('youtube.revokeHint') }}
            <a
                data-part="link"
                data-item="google-connections"
                :href="googleConnectionsUrl"
                target="_blank"
                rel="noopener noreferrer"
                >{{ t('youtube.revokeLink') }}</a
            >
        </p>
        <BaseAlert
            v-if="message"
            data-field="connection-result"
            :tone="message.tone"
            :message="message.text"
        />
    </div>
</template>
