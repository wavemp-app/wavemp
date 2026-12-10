<script setup lang="ts">
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
    LyricsVersionOriginObject,
    ProblemCodeObject,
    type LyricsVersion,
} from '@/api/generated/models'
import { problemCodeOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import { formatDate, formatFileSize } from '@/i18n/format'
import { lyricsTypeKey } from '@/lyrics/presentation'
import type { TrackLyrics } from '@/lyrics/timing'
import {
    listLyricsVersions,
    lyricsVersionPageSize,
    restoreLyricsVersion,
} from '@/lyrics/versionApi'

/**
 * The lyrics of a song that the admin replaced (by choosing lyrics in the search, uploading own
 * lyrics, restoring one or, for lyrics stored by the server, downloading them again), newest
 * first: lyrics files of the music folder and lyrics the server stored itself because the folder
 * of the song cannot be written. For each when, the file name (or that the server stored them)
 * and size, how the lyrics follow the music, their first lines and a button that restores them.
 * The server keeps them as verified copies in its data folder and keeps the current lyrics the
 * same way before it restores one. Shown only when there are such lyrics; emits restored with the
 * lyrics of the song afterwards.
 */
const props = withDefaults(
    defineProps<{
        trackId: string
        /** Change it after another replacement of the lyrics to load the list again. */
        reloadKey?: number
        disabled?: boolean
    }>(),
    { reloadKey: 0, disabled: false },
)

const emit = defineEmits<{
    restored: [lyrics: TrackLyrics | null]
}>()

type ListState = 'idle' | 'loading' | 'ready' | 'error'

const { t, locale } = useI18n()
const titleId = useId()

const state = ref<ListState>('idle')
const versions = ref<LyricsVersion[]>([])
const total = ref(0)
const restoring = ref<string | null>(null)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
let generation = 0

const shown = computed(() => versions.value.length > 0 || state.value === 'error')
const hasMore = computed(() => versions.value.length < total.value)
const busy = computed(() => !!restoring.value)

async function load(offset: number): Promise<void> {
    const current = offset === 0 ? ++generation : generation
    state.value = 'loading'
    try {
        const page = await listLyricsVersions(props.trackId, offset, lyricsVersionPageSize)
        if (current !== generation) {
            return
        }

        const items = page?.items ?? []
        versions.value = offset === 0 ? items : [...versions.value, ...items]
        total.value = page?.total ?? versions.value.length
        state.value = 'ready'
    } catch {
        if (current === generation) {
            state.value = 'error'
        }
    }
}

function reset(): void {
    error.value = null
    success.value = null
    restoring.value = null
    versions.value = []
    total.value = 0
    void load(0)
}

watch(() => [props.trackId, props.reloadKey] as const, reset, { immediate: true })

onBeforeUnmount(() => {
    generation++
})

function replacedAt(version: LyricsVersion): string {
    return version.replacedAt
        ? formatDate(version.replacedAt, locale.value, { dateStyle: 'medium', timeStyle: 'short' })
        : ''
}

function details(version: LyricsVersion): string {
    return t('lyricsVersions.details', {
        name:
            version.origin === LyricsVersionOriginObject.Database
                ? t('lyricsVersions.origins.database')
                : (version.fileName ?? ''),
        size: formatFileSize(version.size ?? 0, locale.value),
        type: t(lyricsTypeKey(version.type)),
    })
}

function failureKey(failure: unknown): string {
    switch (problemCodeOf(failure)) {
        case ProblemCodeObject.LyricsVersion_not_found:
            return 'lyricsVersions.errors.notFound'
        case ProblemCodeObject.LyricsVersion_damaged:
            return 'lyricsVersions.errors.damaged'
        case ProblemCodeObject.LyricsBackup_failed:
            return 'lyricsVersions.errors.backupFailed'
        case ProblemCodeObject.LyricsFile_not_writable:
            return 'lyricsVersions.errors.notWritable'
        case ProblemCodeObject.TrackNot_found:
            return 'lyricsVersions.errors.trackNotFound'
        default:
            return 'lyricsVersions.errors.failed'
    }
}

async function restore(version: LyricsVersion): Promise<void> {
    const versionId = version.id
    if (!versionId || busy.value || props.disabled) {
        return
    }

    restoring.value = versionId
    error.value = null
    success.value = null
    try {
        const lyrics = await restoreLyricsVersion(props.trackId, versionId)
        emit('restored', lyrics)
        await load(0)
        success.value = t('lyricsVersions.restored')
    } catch (failure) {
        error.value = t(failureKey(failure))
    } finally {
        restoring.value = null
    }
}

defineExpose({ busy, reload: () => load(0) })
</script>

<template>
    <section
        v-if="shown"
        data-part="lyrics-versions"
        :data-state="state"
        :aria-labelledby="titleId"
        :aria-busy="busy || state === 'loading' ? 'true' : undefined"
    >
        <h3 :id="titleId" data-part="lyrics-versions-title">{{ t('lyricsVersions.title') }}</h3>
        <p data-part="form-note" data-item="lyrics-versions-hint">
            {{ t('lyricsVersions.hint') }}
        </p>
        <BaseAlert v-if="error" tone="error" :message="error" />
        <BaseAlert v-else-if="success" tone="success" :message="success" />
        <BaseAlert
            v-if="state === 'error'"
            tone="error"
            :message="t('lyricsVersions.errors.loadFailed')"
        />
        <ul v-if="versions.length" data-part="lyrics-version-list">
            <li
                v-for="version in versions"
                :key="version.id ?? ''"
                data-part="lyrics-version"
                :data-state="
                    restoring === version.id ? 'restoring' : version.isCurrent ? 'current' : 'kept'
                "
                :data-type="version.type ?? undefined"
                :data-origin="version.origin ?? undefined"
                :aria-current="version.isCurrent ? 'true' : undefined"
            >
                <span data-part="lyrics-version-info">
                    <span data-part="lyrics-version-date">{{ replacedAt(version) }}</span>
                    <span data-part="lyrics-version-details">{{ details(version) }}</span>
                </span>
                <blockquote v-if="version.preview?.length" data-part="lyrics-version-preview">
                    <span
                        v-for="(line, index) in version.preview"
                        :key="index"
                        data-part="lyrics-version-line"
                        >{{ line }}</span
                    >
                </blockquote>
                <span v-if="version.isCurrent" data-part="lyrics-version-state">
                    {{ t('lyricsVersions.current') }}
                </span>
                <BaseButton
                    v-else
                    data-item="restore-lyrics"
                    icon="restore-lyrics"
                    :label="t('lyricsVersions.restore')"
                    :disabled="busy || disabled"
                    @click="restore(version)"
                />
            </li>
        </ul>
        <BaseButton
            v-if="hasMore"
            data-item="more-lyrics-versions"
            :label="t('lyricsVersions.more')"
            :disabled="state === 'loading'"
            @click="load(versions.length)"
        />
    </section>
</template>
