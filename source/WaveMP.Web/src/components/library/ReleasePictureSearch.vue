<script setup lang="ts">
import { computed, nextTick, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { PictureCandidate } from '@/api/generated/schema'
import { problemCodeOf, retryAfterSecondsOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import { nextSegmentIndex, segmentTabStop } from '@/components/base/segmented'
import { useFormat } from '@/composables/useFormat'
import { indicatorVariables, useIndicator } from '@/composables/useIndicator'
import { useRetryMessage } from '@/composables/useRetryMessage'
import { searchPictureCandidates, type CoverOwner } from '@/library/api'
import { fetchReleaseCover } from '@/library/onlineMetadata'
import {
    pictureCandidateDetail,
    pictureSearchMessageKey,
    type PictureSearchState,
} from '@/library/pictureSearch'

/** State of the preview of a candidate. */
type PreviewState = 'loading' | 'ready' | 'missing' | 'error'

/**
 * The online part of the picture search of an album or song (picture-search), for admins in the
 * editor of the album or song and in the review area. Only on request (the button search-pictures)
 * the server looks the album or song up in MusicBrainz and lists the releases it may be on, each
 * once and the best first, as a radio group like the pictures of artists (picture-candidate-list):
 * each release with the preview of its front cover, its title, its artist and its date, country
 * and format as text. The previews come through the server, which loads them once from the Cover
 * Art Archive; the browser never loads a picture of the service. A release without a cover shows
 * the placeholder and cannot be chosen (data-state missing). v-model is the id of the chosen
 * release; the editor around applies it. Nothing changes before that.
 */
const props = withDefaults(
    defineProps<{
        owner: CoverOwner
        id: string
        /** Forgets the search when it becomes false (e.g. when the dialog closes). */
        active?: boolean
        disabled?: boolean
    }>(),
    { active: true, disabled: false },
)

const selected = defineModel<string | null>({ default: null })

const { t } = useI18n()
const format = useFormat()
const retryMessage = useRetryMessage()
const titleId = useId()
const group = ref<HTMLElement | null>(null)

const state = ref<PictureSearchState>('idle')
const candidates = ref<PictureCandidate[]>([])
const previews = ref<Record<string, { state: PreviewState; url: string | null }>>({})
const retryAfter = ref<number | undefined>(undefined)
let generation = 0

/** Previews loaded at the same time, so a long list does not flood the server. */
const previewConcurrency = 4

function freePreviews(): void {
    for (const preview of Object.values(previews.value)) {
        if (preview.url) {
            URL.revokeObjectURL(preview.url)
        }
    }

    previews.value = {}
}

function reset(): void {
    generation++
    freePreviews()
    candidates.value = []
    state.value = 'idle'
    retryAfter.value = undefined
    selected.value = null
}

watch(
    () => [props.active, props.id, props.owner] as const,
    () => reset(),
)

onBeforeUnmount(() => {
    generation++
    freePreviews()
})

async function loadPreview(releaseId: string, current: number): Promise<void> {
    let next: { state: PreviewState; url: string | null }
    try {
        const buffer = await fetchReleaseCover(releaseId)
        next =
            buffer && buffer.byteLength > 0
                ? { state: 'ready', url: URL.createObjectURL(new Blob([buffer])) }
                : { state: 'missing', url: null }
    } catch (failure) {
        const missing = problemCodeOf(failure) === 'lookup.cover_not_found'
        next = { state: missing ? 'missing' : 'error', url: null }
    }

    if (current !== generation) {
        if (next.url) {
            URL.revokeObjectURL(next.url)
        }
        return
    }

    previews.value = { ...previews.value, [releaseId]: next }
    if (next.state === 'missing' && selected.value === releaseId) {
        selected.value = null
    }
}

async function loadPreviews(ids: readonly string[], current: number): Promise<void> {
    const queue = [...ids]
    const worker = async (): Promise<void> => {
        for (let id = queue.shift(); id && current === generation; id = queue.shift()) {
            await loadPreview(id, current)
        }
    }

    await Promise.all(Array.from({ length: Math.min(previewConcurrency, ids.length) }, worker))
}

async function search(): Promise<void> {
    if (props.disabled || state.value === 'loading') {
        return
    }

    const current = ++generation
    freePreviews()
    candidates.value = []
    selected.value = null
    retryAfter.value = undefined
    state.value = 'loading'
    try {
        const found = (await searchPictureCandidates(props.owner, props.id))?.candidates ?? []
        if (current !== generation) {
            return
        }

        candidates.value = found
        previews.value = Object.fromEntries(
            found.map((candidate) => [candidate.releaseId, { state: 'loading', url: null }]),
        )
        state.value = found.length > 0 ? 'ready' : 'empty'
        void loadPreviews(
            found.map((candidate) => candidate.releaseId),
            current,
        )
    } catch (failure) {
        if (current !== generation) {
            return
        }

        const code = problemCodeOf(failure)
        retryAfter.value = code === 'lookup.rate_limited' ? retryAfterSecondsOf(failure) : undefined
        state.value =
            code === 'lookup.disabled'
                ? 'disabled'
                : code === 'lookup.unavailable'
                  ? 'unavailable'
                  : code === 'lookup.rate_limited'
                    ? 'rate-limited'
                    : code === 'track.not_found' || code === 'album.not_found'
                      ? 'not-found'
                      : 'error'
    }
}

const message = computed(() => {
    const key = pictureSearchMessageKey(state.value)
    if (!key) {
        return null
    }

    return state.value === 'rate-limited' ? retryMessage(key, retryAfter.value) : t(key)
})

function previewOf(candidate: PictureCandidate): { state: PreviewState; url: string | null } {
    return previews.value[candidate.releaseId] ?? { state: 'loading', url: null }
}

/** Releases whose cover is missing cannot be chosen. */
const unavailable = computed(() =>
    candidates.value.map((candidate) => previewOf(candidate).state === 'missing'),
)
const checked = computed(() =>
    candidates.value.findIndex((candidate) => candidate.releaseId === selected.value),
)
const tabStop = computed(() => segmentTabStop(checked.value, unavailable.value))
const indicator = useIndicator(group, '[aria-checked="true"]', () => [
    checked.value,
    candidates.value.length,
])

function choose(index: number): void {
    const candidate = candidates.value[index]
    if (!props.disabled && candidate && !unavailable.value[index]) {
        selected.value = candidate.releaseId
    }
}

async function onKeydown(event: KeyboardEvent): Promise<void> {
    const next = nextSegmentIndex(event.key, tabStop.value, unavailable.value)
    if (next === null || props.disabled) {
        return
    }

    event.preventDefault()
    choose(next)
    await nextTick()
    group.value?.querySelectorAll<HTMLElement>('[data-part="picture-candidate"]')[next]?.focus()
}

const rows = computed(() =>
    candidates.value.map((candidate, index) => {
        const preview = previewOf(candidate)
        const detail = pictureCandidateDetail(candidate, (year) => format.year(year))
        return {
            key: candidate.releaseId,
            index,
            title: candidate.album || t('pictureSearch.untitled'),
            artist: candidate.artist ?? null,
            detail: detail.length > 0 ? detail.join(' · ') : null,
            preview,
            state: [
                ...(candidate.releaseId === selected.value ? ['selected'] : []),
                ...(preview.state === 'ready' ? [] : [preview.state]),
            ].join(' '),
        }
    }),
)

defineExpose({ state, reset })
</script>

<template>
    <div
        data-part="picture-search"
        :data-owner="owner"
        :data-state="state"
        role="group"
        :aria-labelledby="titleId"
        :aria-busy="state === 'loading' ? 'true' : undefined"
    >
        <h4 :id="titleId" data-part="online-section-title">{{ t('pictureSearch.title') }}</h4>
        <p data-part="form-note" data-item="picture-search-privacy">
            {{ t('pictureSearch.privacy') }}
        </p>
        <div data-part="view-actions">
            <BaseButton
                data-item="search-pictures"
                icon="search-online"
                :label="state === 'idle' ? t('pictureSearch.search') : t('pictureSearch.again')"
                :disabled="disabled || state === 'loading'"
                @click="search"
            />
        </div>
        <BaseProgress v-if="state === 'loading'" :label="t('pictureSearch.loading')" />
        <BaseAlert
            v-else-if="message"
            :tone="state === 'empty' ? 'info' : 'error'"
            :message="message"
        />
        <BaseLink
            v-if="state === 'disabled'"
            data-item="picture-search-settings"
            :to="{ name: 'admin-library' }"
        >
            {{ t('pictureSearch.toSettings') }}
        </BaseLink>
        <div
            v-if="state === 'ready'"
            ref="group"
            data-part="picture-candidate-list"
            role="radiogroup"
            :aria-labelledby="titleId"
            :aria-disabled="disabled ? 'true' : undefined"
            :style="indicatorVariables(candidates.length, checked, indicator)"
            @keydown="onKeydown"
        >
            <span data-part="indicator" aria-hidden="true"></span>
            <button
                v-for="row in rows"
                :key="row.key"
                type="button"
                data-part="picture-candidate"
                role="radio"
                data-provider="cover-art-archive"
                :data-state="row.state || undefined"
                :aria-checked="row.key === selected ? 'true' : 'false'"
                :aria-disabled="disabled || unavailable[row.index] ? 'true' : undefined"
                :tabindex="row.index === tabStop ? 0 : -1"
                @click="choose(row.index)"
            >
                <BaseCover :src="row.preview.url" />
                <span data-part="picture-candidate-title">{{ row.title }}</span>
                <span v-if="row.artist" data-part="picture-candidate-artist">{{ row.artist }}</span>
                <span v-if="row.detail" data-part="picture-candidate-detail">{{ row.detail }}</span>
                <span v-if="row.preview.state === 'missing'" data-part="picture-candidate-note">
                    {{ t('pictureSearch.noCover') }}
                </span>
            </button>
        </div>
    </div>
</template>
