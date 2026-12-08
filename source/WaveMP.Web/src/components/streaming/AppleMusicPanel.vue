<script setup lang="ts">
import { computed, onMounted, ref, shallowRef, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import StreamingList from '@/components/streaming/StreamingList.vue'
import StreamingRemote from '@/components/streaming/StreamingRemote.vue'
import { useStreamingStore } from '@/stores/streaming'
import { streamingPageSize, type StreamingRow } from '@/streaming/presentation'

/**
 * Apple Music on its page: the user signs in with the Apple ID of the subscription, then the
 * playlists of the library play in this browser through MusicKit, the official player of Apple.
 */
const { t } = useI18n()
const streaming = useStreamingStore()

const service = computed(() => t('streaming.services.appleMusic'))
const rows = shallowRef<StreamingRow[]>([])
const total = ref(0)
const loading = ref(false)
const listError = ref<string | null>(null)

const state = computed(() => {
    if (streaming.appleMusicStatus === 'loading' || streaming.appleMusicStatus === 'idle') {
        return 'loading'
    }

    if (!streaming.appleMusic) {
        return 'unavailable'
    }

    return streaming.appleMusicAuthorized ? 'signed-in' : 'signed-out'
})

async function loadPage(): Promise<void> {
    const music = streaming.appleMusic
    if (!music || !streaming.appleMusicAuthorized) {
        return
    }

    loading.value = true
    listError.value = null
    try {
        const page = await music.playlists(rows.value.length, streamingPageSize)
        const next = page.items.map<StreamingRow>((playlist) => ({
            kind: 'playlist',
            id: playlist.id,
            uri: playlist.id,
            title: playlist.name,
            detail: '',
            thumbnailUrl: playlist.artworkUrl,
            playable: true,
        }))
        rows.value = [...rows.value, ...next]
        total.value =
            next.length === 0 ? rows.value.length : Math.max(page.total, rows.value.length)
    } catch {
        listError.value = 'streaming.errors.unavailable'
    } finally {
        loading.value = false
    }
}

/** Plays on at Apple Music; the transport bar shows it. */
function resume(): void {
    streaming.activate('apple-music')
    streaming.play()
}

function reload(): void {
    rows.value = []
    total.value = 0
    void loadPage()
}

watch(
    () => streaming.appleMusicAuthorized,
    () => reload(),
)

onMounted(async () => {
    await streaming.startAppleMusic()
    reload()
})
</script>

<template>
    <div data-part="streaming-panel" data-item="apple-music" :data-state="state">
        <BaseAlert
            v-if="streaming.appleMusicError"
            tone="error"
            :message="t(streaming.appleMusicError)"
        />
        <div v-if="state === 'signed-out'" data-part="empty-state" :data-state="state">
            <p data-part="empty-state-title">{{ t('streaming.appleMusic.signInTitle') }}</p>
            <p data-part="empty-state-text">{{ t('streaming.appleMusic.signInText') }}</p>
            <div data-part="view-actions">
                <BaseButton
                    data-item="sign-in"
                    variant="primary"
                    icon="sign-in"
                    :label="t('streaming.appleMusic.signIn')"
                    @click="streaming.authorizeAppleMusic()"
                />
            </div>
        </div>
        <template v-else-if="state === 'signed-in'">
            <StreamingRemote
                :now="streaming.appleMusicNow"
                :service="service"
                @play="resume"
                @pause="streaming.appleMusic?.pause()"
                @previous="streaming.appleMusic?.previous()"
                @next="streaming.appleMusic?.next()"
                @seek="streaming.appleMusic?.seek($event)"
                @volume="streaming.appleMusic?.setVolume($event)"
            >
                <p data-part="form-note" data-field="this-browser">
                    {{ t('streaming.appleMusic.thisBrowser') }}
                </p>
            </StreamingRemote>
            <section
                data-part="section"
                data-item="streaming-library"
                :aria-label="t('streaming.collections.playlists')"
            >
                <BaseAlert v-if="listError" tone="error" :message="t(listError)" />
                <StreamingList
                    :rows="rows"
                    :label="t('streaming.collections.playlists')"
                    :loading="loading"
                    :more="rows.length < total"
                    @play="(row) => streaming.playAppleMusicPlaylist(row.id)"
                    @load="loadPage"
                />
                <div data-part="view-actions">
                    <BaseButton
                        data-item="sign-out"
                        icon="sign-out"
                        :label="t('streaming.appleMusic.signOut')"
                        @click="streaming.signOutAppleMusic()"
                    />
                </div>
            </section>
        </template>
    </div>
</template>
