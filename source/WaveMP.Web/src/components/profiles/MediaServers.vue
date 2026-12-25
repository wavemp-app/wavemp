<script setup lang="ts">
import { computed, onMounted, reactive, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { MediaServer, MediaServerKind } from '@/api/generated/schema'
import { validationErrorsOf, memberOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import { useFormat } from '@/composables/useFormat'
import { validationMessage } from '@/i18n/validation'
import {
    mediaServerConnectionState,
    mediaServerErrorField,
    mediaServerErrorKey,
    mediaServerFormKeys,
    mediaServerKinds,
    mediaServerNameKey,
    mediaServerServiceOf,
    mediaServerStateKey,
    needsUserName,
    type MediaServerField,
} from '@/mediaServers/presentation'
import { useMediaServersStore } from '@/stores/mediaServers'

/**
 * The media servers of the current profile (Plex, Jellyfin, Emby, Navidrome and other Subsonic
 * servers) for the import of their playlists: the state of each connection with Connect, Test and
 * Disconnect. The server signs in at the media server and keeps the address and the credentials
 * encrypted; it never sends them back, so the form always starts empty.
 */
const { t } = useI18n()
const format = useFormat()
const mediaServers = useMediaServersStore()
const formId = useId()

const busy = ref<MediaServerKind | null>(null)
const result = ref<{ kind: MediaServerKind; tone: 'error' | 'success'; text: string } | null>(null)
const dialogOpen = ref(false)
const editing = ref<MediaServerKind>('Plex')
const form = reactive({ address: '', userName: '', secret: '' })
const errors = reactive<Partial<Record<MediaServerField, string>>>({})
const formError = ref<string | null>(null)

const rows = computed(() =>
    mediaServerKinds.map((kind) => {
        const server = mediaServers.serverOf(kind)
        return { kind, server, state: mediaServerConnectionState(server) }
    }),
)
const editingKeys = computed(() => mediaServerFormKeys(editing.value))
const editingName = computed(() => t(mediaServerNameKey(editing.value)))

function connectedAt(server: MediaServer | undefined): string {
    return server?.connectedAt
        ? format.date(server.connectedAt, { dateStyle: 'medium', timeStyle: 'short' })
        : ''
}

function clearErrors(): void {
    errors.address = undefined
    errors.userName = undefined
    errors.secret = undefined
    formError.value = null
}

function openConnect(kind: MediaServerKind): void {
    editing.value = kind
    form.address = ''
    form.userName = ''
    form.secret = ''
    clearErrors()
    result.value = null
    dialogOpen.value = true
}

function validate(): boolean {
    clearErrors()
    if (!form.address.trim()) {
        errors.address = t('validation.required')
    }

    if (needsUserName(editing.value) && !form.userName.trim()) {
        errors.userName = t('validation.required')
    }

    if (!form.secret.trim()) {
        errors.secret = t('validation.required')
    }

    return !errors.address && !errors.userName && !errors.secret
}

async function save(): Promise<void> {
    if (busy.value !== null || !validate()) {
        return
    }

    const kind = editing.value
    busy.value = kind
    try {
        await mediaServers.connect(kind, {
            address: form.address.trim(),
            userName: form.userName.trim(),
            secret: form.secret,
        })
        dialogOpen.value = false
        form.secret = ''
        result.value = { kind, tone: 'success', text: t('mediaServers.connected') }
    } catch (error) {
        const fieldErrors = validationErrorsOf(error)
        for (const fieldError of fieldErrors) {
            const field = memberOf(fieldError.field) as MediaServerField
            if (field === 'address' || field === 'userName' || field === 'secret') {
                errors[field] = validationMessage(fieldError, (key, parameters) =>
                    t(key, parameters),
                )
            }
        }

        if (fieldErrors.length === 0) {
            const field = mediaServerErrorField(error)
            const message = t(mediaServerErrorKey(error), { server: editingName.value })
            if (field) {
                errors[field] = message
            } else {
                formError.value = message
            }
        }
    } finally {
        busy.value = null
    }
}

async function run(kind: MediaServerKind, action: () => Promise<void>): Promise<void> {
    if (busy.value !== null) {
        return
    }

    busy.value = kind
    result.value = null
    try {
        await action()
    } catch (error) {
        result.value = {
            kind,
            tone: 'error',
            text: t(mediaServerErrorKey(error), { server: t(mediaServerNameKey(kind)) }),
        }
    } finally {
        busy.value = null
    }
}

function test(kind: MediaServerKind): Promise<void> {
    return run(kind, async () => {
        const tested = await mediaServers.test(kind)
        result.value =
            tested?.status === 'Connected'
                ? { kind, tone: 'success', text: t('mediaServers.testWorking') }
                : { kind, tone: 'error', text: t('mediaServers.authorizationFailedHint') }
    })
}

function disconnect(kind: MediaServerKind): Promise<void> {
    return run(kind, async () => {
        await mediaServers.disconnect(kind)
        result.value = { kind, tone: 'success', text: t('mediaServers.disconnected') }
    })
}

onMounted(() => {
    void mediaServers.load()
})
</script>

<template>
    <BaseAlert
        v-if="mediaServers.status === 'error'"
        data-field="load-error"
        tone="error"
        :message="t('mediaServers.errors.loadFailed')"
    />
    <div v-if="mediaServers.status === 'error'" data-part="view-actions">
        <BaseButton data-item="retry" :label="t('library.retry')" @click="mediaServers.load()" />
    </div>
    <template v-else>
        <div
            v-for="row in rows"
            :key="row.kind"
            data-part="streaming-connection"
            :data-item="mediaServerServiceOf(row.kind)"
            :data-state="busy === row.kind ? `${row.state} busy` : row.state"
            :aria-busy="mediaServers.status === 'loading' ? 'true' : undefined"
        >
            <h3 data-part="service-name">{{ t(mediaServerNameKey(row.kind)) }}</h3>
            <span data-part="service-meta">
                <span data-part="badge" :data-state="row.state">
                    <span data-part="label">{{ t(mediaServerStateKey(row.state)) }}</span>
                </span>
                <span v-if="row.server?.serverName" data-part="label" data-field="server">{{
                    t('mediaServers.server', { name: row.server.serverName })
                }}</span>
                <span v-if="row.server?.accountName" data-part="label" data-field="account">{{
                    t('mediaServers.account', { name: row.server.accountName })
                }}</span>
                <span v-if="connectedAt(row.server)" data-part="label" data-field="connected-at">{{
                    t('mediaServers.connectedAt', { time: connectedAt(row.server) })
                }}</span>
            </span>
            <p
                v-if="row.state === 'authorization-failed'"
                data-part="form-note"
                data-field="authorization-failed"
            >
                {{ t('mediaServers.authorizationFailedHint') }}
            </p>
            <div data-part="service-actions">
                <BaseButton
                    data-item="connect"
                    :variant="row.state === 'connected' ? undefined : 'primary'"
                    icon="sign-in"
                    :label="
                        row.state === 'not-connected'
                            ? t('mediaServers.connect')
                            : t('mediaServers.reconnect')
                    "
                    :disabled="busy !== null || mediaServers.status !== 'ready'"
                    @click="openConnect(row.kind)"
                />
                <BaseButton
                    v-if="row.state === 'connected'"
                    data-item="test-connection"
                    icon="test-service"
                    :label="t('mediaServers.test')"
                    :disabled="busy !== null"
                    @click="test(row.kind)"
                />
                <BaseButton
                    v-if="row.state !== 'not-connected'"
                    data-item="disconnect"
                    icon="sign-out"
                    :label="t('mediaServers.disconnect')"
                    :disabled="busy !== null"
                    @click="disconnect(row.kind)"
                />
            </div>
            <p v-if="row.state === 'connected'" data-part="form-note" data-field="import">
                <BaseLink :to="{ name: 'playlists' }" data-item="open-playlists">{{
                    t('mediaServers.importHint')
                }}</BaseLink>
            </p>
            <BaseAlert
                v-if="result?.kind === row.kind"
                data-field="connection-result"
                :tone="result.tone"
                :message="result.text"
            />
        </div>
    </template>
    <BaseDialog
        v-model:open="dialogOpen"
        data-item="media-server-connect"
        :data-service="mediaServerServiceOf(editing)"
        :title="t('mediaServers.dialog.title', { server: editingName })"
    >
        <form :id="formId" data-part="form" novalidate @submit.prevent="save">
            <p data-part="form-note" data-field="hint">{{ t(editingKeys.hint) }}</p>
            <BaseTextField
                v-model="form.address"
                data-field="address"
                type="url"
                :label="t('mediaServers.dialog.address')"
                :placeholder="t(editingKeys.address)"
                :hint="t('mediaServers.dialog.addressHint')"
                :error="errors.address"
                :maxlength="2048"
                autocomplete="url"
                required
            />
            <BaseTextField
                v-if="needsUserName(editing)"
                v-model="form.userName"
                data-field="user-name"
                :label="t('mediaServers.dialog.userName')"
                :error="errors.userName"
                :maxlength="256"
                autocomplete="username"
                required
            />
            <BaseTextField
                v-model="form.secret"
                data-field="secret"
                type="password"
                :label="t(editingKeys.secret)"
                :error="errors.secret"
                :maxlength="1024"
                autocomplete="off"
                required
            />
            <p data-part="form-note" data-field="stored">{{ t('mediaServers.dialog.stored') }}</p>
            <BaseAlert
                v-if="formError"
                data-field="connect-error"
                tone="error"
                :message="formError"
            />
        </form>
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="dialogOpen = false" />
            <BaseButton
                type="submit"
                variant="primary"
                data-item="save-media-server"
                :form="formId"
                :label="
                    busy !== null ? t('mediaServers.dialog.connecting') : t('mediaServers.connect')
                "
                :disabled="busy !== null"
            />
        </template>
    </BaseDialog>
</template>
