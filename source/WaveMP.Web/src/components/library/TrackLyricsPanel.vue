<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { LyricsLookup } from '@/api/generated/schema'
import { problemCodeOf, retryAfterSecondsOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import { useFormat } from '@/composables/useFormat'
import { useRetryMessage } from '@/composables/useRetryMessage'
import { downloadLyrics, getLyrics } from '@/lyrics/api'
import { forgetLyricsLookup, getLyricsLookup } from '@/lyrics/lookupApi'
import {
    downloadFailureOf,
    forgetFailureKey,
    lookupNoteKey,
    lyricsSourceKey,
    lyricsTypeKey,
} from '@/lyrics/presentation'
import type { TrackLyrics } from '@/lyrics/timing'
import LyricsSearchDialog from './LyricsSearchDialog.vue'
import LyricsUploadDialog from './LyricsUploadDialog.vue'
import LyricsVersionList from './LyricsVersionList.vue'

/**
 * The lyrics of a song for admins: which lyrics it has (how they follow the music and where they
 * come from, and whether they belong to another version of the song), a button that downloads them
 * from the online lyrics service, while the download is switched on in the library settings, and,
 * if the last lookup found no lyrics, when that was and a button that forgets the result, so the
 * next lyrics download looks the song up again at once. The download never replaces a lyrics file
 * next to the song; choosing lyrics in the search of the service or uploading own lyrics does,
 * after the server kept the old file. Below, the replaced lyrics files can be restored.
 */
const props = defineProps<{
    trackId: string
}>()

const emit = defineEmits<{
    /** New lyrics were saved for the song. */
    downloaded: [lyrics: TrackLyrics | null]
}>()

const { t } = useI18n()
const format = useFormat()
const retryMessage = useRetryMessage()

const lyrics = ref<TrackLyrics | null>(null)
const lookup = ref<LyricsLookup | null>(null)
const status = ref<'loading' | 'ready' | 'error'>('loading')
const downloading = ref(false)
const downloaded = ref(false)
const forgetting = ref(false)
const forgotten = ref(false)
const searchOpen = ref(false)
const uploadOpen = ref(false)
// Changed after every replacement of the lyrics, so the list of replaced lyrics loads again.
const versionsKey = ref(0)
// The message of a failed request; retryAfter is the wait of LRCLIB in seconds, when the server names it.
const failure = ref<{ labelKey: string; tone: 'info' | 'error'; retryAfter?: number } | null>(null)
let generation = 0

const summary = computed(() => {
    if (status.value === 'loading') {
        return t('trackLyrics.loading')
    }

    if (!lyrics.value) {
        return t('trackLyrics.none')
    }

    return t('trackLyrics.summary', {
        type: t(lyricsTypeKey(lyrics.value.type)),
        source: t(lyricsSourceKey(lyrics.value.source)),
        count: lyrics.value.lines.length,
    })
})

/** The note of a stored lookup that found no lyrics, or null. */
const lookupNote = computed(() => {
    const key = lookupNoteKey(lookup.value?.status)
    const checkedAt = lookup.value?.checkedAt
    return key && checkedAt ? t(key, { date: format.date(checkedAt) }) : null
})

const busy = computed(() => downloading.value || forgetting.value)

/** The stored lookup of the song; without it (or if it cannot be read) no note is shown. */
async function loadLookup(): Promise<LyricsLookup | null> {
    try {
        return await getLyricsLookup(props.trackId)
    } catch {
        return null
    }
}

function resetMessages(): void {
    downloaded.value = false
    forgotten.value = false
    failure.value = null
}

async function load(): Promise<void> {
    const current = ++generation
    status.value = 'loading'
    resetMessages()
    try {
        const [loaded, loadedLookup] = await Promise.all([getLyrics(props.trackId), loadLookup()])
        if (current === generation) {
            lyrics.value = loaded
            lookup.value = loadedLookup
            status.value = 'ready'
        }
    } catch {
        if (current === generation) {
            lyrics.value = null
            lookup.value = null
            status.value = 'error'
        }
    }
}

async function download(): Promise<void> {
    if (busy.value) {
        return
    }

    const current = generation
    downloading.value = true
    resetMessages()
    try {
        const result = await downloadLyrics(props.trackId)
        if (current === generation) {
            lyrics.value = result
            downloaded.value = true
            emit('downloaded', result)
        }
    } catch (error) {
        if (current === generation) {
            failure.value = {
                ...downloadFailureOf(problemCodeOf(error)),
                retryAfter: retryAfterSecondsOf(error),
            }
        }
    } finally {
        // The download stored a new result of the lookup; lyrics the server stored itself and that
        // it replaced are listed with the replaced lyrics.
        const loadedLookup = await loadLookup()
        if (current === generation) {
            lookup.value = loadedLookup
            versionsKey.value++
        }

        downloading.value = false
    }
}

/**
 * Lyrics chosen in the search or uploaded: the song shows them, the lookup is stored anew and a
 * replaced lyrics file shows up in the list of replaced files.
 */
async function onSaved(result: TrackLyrics | null): Promise<void> {
    versionsKey.value++
    await onRestored(result)
}

/** Lyrics restored from the list, which loads itself again. */
async function onRestored(result: TrackLyrics | null): Promise<void> {
    const current = generation
    resetMessages()
    lyrics.value = result
    emit('downloaded', result)
    const loadedLookup = await loadLookup()
    if (current === generation) {
        lookup.value = loadedLookup
    }
}

async function forget(): Promise<void> {
    if (busy.value) {
        return
    }

    const current = generation
    forgetting.value = true
    resetMessages()
    try {
        await forgetLyricsLookup(props.trackId)
        if (current === generation) {
            lookup.value = null
            forgotten.value = true
        }
    } catch (error) {
        const key = forgetFailureKey(problemCodeOf(error))
        if (current === generation) {
            if (key) {
                failure.value = { labelKey: key, tone: 'error' }
                lookup.value = await loadLookup()
            } else {
                lookup.value = null
                forgotten.value = true
            }
        }
    } finally {
        forgetting.value = false
    }
}

watch(() => props.trackId, load)

onMounted(load)
</script>

<template>
    <BaseAlert v-if="status === 'error'" tone="error" :message="t('trackLyrics.loadError')" />
    <div v-else data-part="form" :aria-busy="status === 'loading' || busy ? 'true' : undefined">
        <p data-part="form-note" data-item="lyrics-status" :data-state="lyrics ? 'found' : 'none'">
            {{ summary }}
        </p>
        <p
            v-if="lookupNote"
            data-part="form-note"
            data-item="lyrics-lookup"
            :data-state="lookup?.status === 'Instrumental' ? 'instrumental' : 'not-found'"
        >
            {{ lookupNote }}
        </p>
        <p
            v-if="lyrics?.fromOtherVersion && lyrics.type === 'Static'"
            data-part="form-note"
            data-item="lyrics-other-version"
        >
            {{ t('trackLyrics.otherVersion') }}
        </p>
        <p data-part="form-note">{{ t('trackLyrics.hint') }}</p>
        <BaseAlert v-if="downloaded" tone="success" :message="t('trackLyrics.downloaded')" />
        <BaseAlert v-if="forgotten" tone="success" :message="t('trackLyrics.lookup.forgotten')" />
        <BaseAlert
            v-if="failure"
            :tone="failure.tone"
            :message="retryMessage(failure.labelKey, failure.retryAfter)"
        />
        <div data-part="view-actions">
            <BaseButton
                data-item="download-lyrics"
                icon="download-lyrics"
                :label="downloading ? t('trackLyrics.downloading') : t('trackLyrics.download')"
                :disabled="status !== 'ready' || busy"
                @click="download"
            />
            <BaseButton
                data-item="search-lyrics"
                icon="search-online"
                :label="t('trackLyrics.search.open')"
                :disabled="status !== 'ready' || busy"
                @click="searchOpen = true"
            />
            <BaseButton
                data-item="upload-lyrics"
                icon="upload"
                :label="t('trackLyrics.upload.open')"
                :disabled="status !== 'ready' || busy"
                @click="uploadOpen = true"
            />
            <BaseButton
                v-if="lookupNote"
                data-item="forget-lyrics-lookup"
                icon="forget-lyrics-lookup"
                :label="
                    forgetting ? t('trackLyrics.lookup.forgetting') : t('trackLyrics.lookup.forget')
                "
                :disabled="status !== 'ready' || busy"
                @click="forget"
            />
        </div>
        <LyricsVersionList
            :track-id="trackId"
            :reload-key="versionsKey"
            :disabled="status !== 'ready' || busy"
            @restored="onRestored"
        />
        <!-- The dialogs exist only while they are open, so the page holds no hidden second form. -->
        <LyricsSearchDialog
            v-if="searchOpen"
            v-model:open="searchOpen"
            :track-id="trackId"
            @saved="onSaved"
        />
        <LyricsUploadDialog
            v-if="uploadOpen"
            v-model:open="uploadOpen"
            :track-id="trackId"
            @saved="onSaved"
        />
    </div>
</template>
