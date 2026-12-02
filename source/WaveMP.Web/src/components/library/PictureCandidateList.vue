<script setup lang="ts">
import { computed, nextTick, reactive, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ArtistPictureCandidate } from '@/api/generated/models'
import { nextSegmentIndex, segmentTabStop } from '@/components/base/segmented'
import { useFormat } from '@/composables/useFormat'
import { indicatorVariables, useIndicator } from '@/composables/useIndicator'
import BaseCover from '@/components/base/BaseCover.vue'
import { creditPartsOf, previewExpired } from '@/library/artistPictures'

/**
 * Pictures of an artist found online, as a radio group: each with its preview, the service, the
 * author, the license and the size in pixels, all as text. The preview comes from the signed,
 * short-lived previewUrl of the server, which fetches and converts the picture once; the browser
 * never loads a picture from a service, which also keeps the address of the viewer away from them.
 * A preview that cannot be loaded shows the placeholder of the theme; once the addresses expired,
 * the list emits expired so the dialog lists the candidates again. Nothing is taken over before
 * the admin confirms. Like the other radio groups, the list holds an indicator part and tells
 * themes the position of the chosen picture. v-model is the id of the candidate.
 */
const props = defineProps<{
    candidates: readonly ArtistPictureCandidate[]
    /** Element with the accessible name of the group. */
    labelledby: string
    disabled?: boolean
}>()

const selected = defineModel<string | null>({ default: null })

const emit = defineEmits<{
    /** A preview failed after its signed address expired; new addresses need a new list. */
    expired: []
}>()

const { t } = useI18n()
const format = useFormat()

const group = ref<HTMLElement | null>(null)
const checked = computed(() =>
    props.candidates.findIndex((candidate) => candidate.id === selected.value),
)
const tabStop = computed(() =>
    segmentTabStop(
        checked.value,
        props.candidates.map(() => false),
    ),
)
const indicator = useIndicator(group, '[aria-checked="true"]', () => [
    checked.value,
    props.candidates.length,
])

/**
 * Candidates whose preview cannot be loaded; they show the placeholder. The error event of a
 * picture does not bubble, so the candidate listens in the capture phase.
 */
const failed = reactive(new Set<string>())

watch(
    () => props.candidates,
    () => failed.clear(),
)

function onPreviewError(candidate: ArtistPictureCandidate): void {
    if (candidate.id) {
        failed.add(candidate.id)
    }

    // A new list brings new addresses and shows the previews again.
    if (previewExpired(candidate, new Date())) {
        emit('expired')
    }
}

function choose(candidate: ArtistPictureCandidate): void {
    if (!props.disabled && candidate.id) {
        selected.value = candidate.id
    }
}

async function onKeydown(event: KeyboardEvent): Promise<void> {
    const next = nextSegmentIndex(
        event.key,
        tabStop.value,
        props.candidates.map(() => false),
    )
    if (next === null || props.disabled) {
        return
    }

    event.preventDefault()
    const candidate = props.candidates[next]
    if (candidate) {
        choose(candidate)
    }
    await nextTick()
    group.value?.querySelectorAll<HTMLElement>('[data-part="picture-candidate"]')[next]?.focus()
}

/** What each candidate shows, as text: service, author, license and size. */
const rows = computed(() =>
    props.candidates.map((candidate, index) => {
        const credit = creditPartsOf(candidate)
        return {
            key: candidate.id ?? String(index),
            candidate,
            provider: t(credit?.providerKey ?? 'artistPictures.providers.wikimedia'),
            author: credit?.author ?? null,
            license: credit?.license ?? null,
            size:
                candidate.width && candidate.height
                    ? t('artistPictures.online.size', {
                          width: format.number(candidate.width),
                          height: format.number(candidate.height),
                      })
                    : null,
        }
    }),
)
</script>

<template>
    <div
        ref="group"
        data-part="picture-candidate-list"
        role="radiogroup"
        :aria-labelledby="labelledby"
        :aria-disabled="disabled ? 'true' : undefined"
        :style="indicatorVariables(candidates.length, checked, indicator)"
        @keydown="onKeydown"
    >
        <span data-part="indicator" aria-hidden="true"></span>
        <button
            v-for="({ key, candidate, provider, author, license, size }, index) in rows"
            :key="key"
            type="button"
            data-part="picture-candidate"
            role="radio"
            :data-provider="candidate.provider ?? undefined"
            :data-state="candidate.id === selected ? 'selected' : undefined"
            :aria-checked="candidate.id === selected ? 'true' : 'false'"
            :aria-disabled="disabled ? 'true' : undefined"
            :tabindex="index === tabStop ? 0 : -1"
            @click="choose(candidate)"
            @error.capture="onPreviewError(candidate)"
        >
            <BaseCover
                :src="candidate.id && !failed.has(candidate.id) ? candidate.previewUrl : null"
                lazy
            />
            <span data-part="picture-candidate-provider">{{ provider }}</span>
            <span v-if="author" data-part="picture-candidate-author">{{ author }}</span>
            <span v-if="license" data-part="picture-candidate-license">{{ license }}</span>
            <span v-if="size" data-part="picture-candidate-size">{{ size }}</span>
        </button>
    </div>
</template>
