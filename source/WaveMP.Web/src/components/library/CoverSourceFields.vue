<script setup lang="ts">
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { LibraryCover as LibraryCoverModel, TrackCoverState } from '@/api/generated/schema'
import { problemCodeOf, retryAfterSecondsOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import ImageSourceField from '@/components/images/ImageSourceField.vue'
import PictureVersionList from '@/components/images/PictureVersionList.vue'
import { useRetryMessage } from '@/composables/useRetryMessage'
import {
    getTrackCoverState,
    keepTrackEmbeddedCover,
    setCoverFromRelease,
    setLibraryCover,
    type CoverOwner,
} from '@/library/api'
import { canKeepEmbedded, coverToken, trackCoverStateKeys } from '@/library/pictureSearch'
import { coverUploadProblem } from '@/playlists/presentation'
import { libraryCoverKinds, useCoversStore } from '@/stores/covers'
import LibraryCover from './LibraryCover.vue'
import ReleasePictureSearch from './ReleasePictureSearch.vue'

/** How setting the chosen picture ended. */
export type CoverSourceResult = 'none' | 'media-folder' | 'data-folder' | 'failed'

/** The picture chosen to become the one picture of the album or song. */
type Choice =
    | { readonly kind: 'file'; readonly file: File }
    | { readonly kind: 'release'; readonly releaseId: string }
    | { readonly kind: 'embedded' }

/**
 * The one picture of an album or song with its picture search, for admins in the editor of the
 * album or song and in the review area (section cover-source). It shows the current picture
 * (cover-current; for a song what it shows, data-shown album, own or none, and where its own
 * cover comes from, data-own file, data-folder, embedded or none, with its own cover in cover-own
 * while the picture of its album hides it). A new picture comes from a file, a drop, a paste or
 * an address (see ImageSourceField), from the front cover of a release found online (see
 * ReleasePictureSearch), or, for a song, from the cover embedded in its file (keep-embedded). The
 * chosen picture shows in cover-source until it is set with the button save-cover or the save
 * button around, which calls save. The server writes it under the fixed name (cover.jpg of the
 * album, Song.jpg of the song) next to the media files; a picture it replaces goes to the trash
 * and is kept as a checked copy, which picture-versions lists and restores. Where the media
 * folder cannot be written, it keeps the picture in its data folder and the section says so
 * (form-note storage with the state data-folder).
 */
const props = withDefaults(
    defineProps<{
        owner: CoverOwner
        id: string
        /** Forgets a chosen picture when it becomes false (e.g. when the dialog closes). */
        active?: boolean
    }>(),
    { active: true },
)

const emit = defineEmits<{
    saved: []
}>()

const { t } = useI18n()
const retryMessage = useRetryMessage()
const covers = useCoversStore()
const titleId = useId()
const source = ref<InstanceType<typeof ImageSourceField> | null>(null)
const search = ref<InstanceType<typeof ReleasePictureSearch> | null>(null)

const choice = ref<Choice | null>(null)
const releaseId = ref<string | null>(null)
const previewSrc = ref<string | null>(null)
const busy = ref(false)
const error = ref<string | null>(null)
const result = ref<CoverSourceResult>('none')
const coverState = ref<TrackCoverState | null>(null)
// Loads the replaced pictures again after a new picture was set.
const versionsKey = ref(0)
let stateGeneration = 0

const pending = computed(() => !!choice.value)
const stateKeys = computed(() => trackCoverStateKeys(coverState.value))
const keepable = computed(() => props.owner === 'track' && canKeepEmbedded(coverState.value))
/** The own cover of a song that the picture of its album hides. */
const hiddenOwn = computed(
    () =>
        props.owner === 'track' &&
        coverState.value?.shown === 'Album' &&
        coverState.value.own !== 'None',
)

function setPreview(file: File | null): void {
    if (previewSrc.value) {
        URL.revokeObjectURL(previewSrc.value)
    }

    previewSrc.value = file ? URL.createObjectURL(file) : null
}

function choose(next: Choice | null): void {
    choice.value = next
    setPreview(next?.kind === 'file' ? next.file : null)
    if (next?.kind !== 'release') {
        releaseId.value = null
    }
}

async function loadState(): Promise<void> {
    const current = ++stateGeneration
    if (props.owner !== 'track' || !props.active) {
        coverState.value = null
        return
    }

    try {
        const loaded = (await getTrackCoverState(props.id)) ?? null
        if (current === stateGeneration) {
            coverState.value = loaded
        }
    } catch {
        if (current === stateGeneration) {
            coverState.value = null
        }
    }
}

function reset(): void {
    choose(null)
    busy.value = false
    error.value = null
    result.value = 'none'
    source.value?.reset()
    void loadState()
}

watch(
    () => [props.active, props.id, props.owner] as const,
    () => reset(),
    { immediate: true },
)

// A release chosen in the search becomes the chosen picture; another choice forgets it.
watch(releaseId, (id) => {
    if (id) {
        choose({ kind: 'release', releaseId: id })
        result.value = 'none'
        error.value = null
    } else if (choice.value?.kind === 'release') {
        choose(null)
    }
})

onBeforeUnmount(() => setPreview(null))

function onChoose(file: File): void {
    result.value = 'none'
    const problem = coverUploadProblem(file)
    if (problem) {
        error.value = t(problem === 'type' ? 'coverSource.errors.type' : 'coverSource.errors.size')
        return
    }

    error.value = null
    choose({ kind: 'file', file })
}

function chooseEmbedded(): void {
    result.value = 'none'
    error.value = null
    choose({ kind: 'embedded' })
}

function failureMessage(failure: unknown): string {
    switch (problemCodeOf(failure)) {
        case 'cover.unsupported_format':
            return t('coverSource.errors.type')
        case 'cover.too_large':
            return t('coverSource.errors.size')
        case 'cover.unreadable':
            return t('coverSource.errors.unreadable')
        case 'cover.no_embedded':
            return t('coverSource.errors.noEmbedded')
        case 'picture.backup_failed':
            return t('coverSource.errors.backupFailed')
        case 'album.not_found':
        case 'track.not_found':
            return t('coverSource.errors.notFound')
        case 'lookup.cover_not_found':
            return t('coverSource.errors.releaseWithoutCover')
        case 'lookup.disabled':
            return t('pictureSearch.disabled')
        case 'lookup.unavailable':
            return t('coverSource.errors.coverArtUnavailable')
        case 'lookup.rate_limited':
            return retryMessage(
                'coverSource.errors.coverArtRateLimited',
                retryAfterSecondsOf(failure),
            )
        default:
            return t('coverSource.errors.failed')
    }
}

async function write(chosen: Choice): Promise<LibraryCoverModel | undefined> {
    switch (chosen.kind) {
        case 'file':
            return setLibraryCover(
                props.owner,
                props.id,
                await chosen.file.arrayBuffer(),
                chosen.file.type,
            )
        case 'release':
            return setCoverFromRelease(props.owner, props.id, chosen.releaseId)
        default:
            return keepTrackEmbeddedCover(props.id)
    }
}

/** Sets the chosen picture; 'none' when no picture was chosen. */
async function save(): Promise<CoverSourceResult> {
    const chosen = choice.value
    if (!chosen || busy.value) {
        return chosen ? 'failed' : 'none'
    }

    busy.value = true
    error.value = null
    try {
        const cover = await write(chosen)
        choose(null)
        search.value?.reset()
        covers.invalidate([...libraryCoverKinds])
        result.value = cover?.storage === 'DataFolder' ? 'data-folder' : 'media-folder'
        versionsKey.value++
        void loadState()
        emit('saved')
    } catch (failure) {
        error.value = failureMessage(failure)
        result.value = 'failed'
    } finally {
        busy.value = false
    }

    return result.value
}

/** A replaced picture was put back: the covers show it from now on. */
function onRestored(): void {
    result.value = 'none'
    error.value = null
    covers.invalidate([...libraryCoverKinds])
    void loadState()
    emit('saved')
}

/**
 * The picture changed elsewhere (e.g. the online search of the review inbox applied a cover):
 * the section loads what the song shows and its replaced pictures again.
 */
function refresh(): void {
    versionsKey.value++
    void loadState()
}

defineExpose({ pending, busy, save, refresh })
</script>

<template>
    <section
        data-part="section"
        data-item="cover-source"
        :data-owner="owner"
        :aria-labelledby="titleId"
        :aria-busy="busy ? 'true' : undefined"
    >
        <h3 :id="titleId" data-part="section-title">{{ t('coverSource.title') }}</h3>
        <p data-part="form-note" data-item="cover-source-hint">
            {{ owner === 'album' ? t('coverSource.hintAlbum') : t('coverSource.hintTrack') }}
        </p>
        <div data-part="cover-current-list">
            <figure
                data-part="cover-current"
                :data-shown="coverState ? coverToken(coverState.shown) : undefined"
                :data-own="coverState ? coverToken(coverState.own) : undefined"
            >
                <LibraryCover
                    :kind="owner"
                    :id="id"
                    :available="owner === 'album' || (!!coverState && coverState.shown !== 'None')"
                />
                <figcaption data-part="label">
                    {{
                        owner === 'album'
                            ? t('coverSource.current')
                            : coverState
                              ? t(stateKeys.shown)
                              : t('coverSource.current')
                    }}
                </figcaption>
            </figure>
            <figure v-if="hiddenOwn" data-part="cover-own">
                <LibraryCover kind="track-own" :id="id" :available="true" />
                <figcaption data-part="label">{{ t(stateKeys.own) }}</figcaption>
            </figure>
        </div>
        <p
            v-if="coverState && !hiddenOwn && coverState.shown === 'Own'"
            data-part="form-note"
            data-item="cover-own-source"
        >
            {{ t(stateKeys.own) }}
        </p>
        <ImageSourceField ref="source" :disabled="busy" @choose="onChoose">
            <figure v-if="choice" data-part="cover-source" :data-state="`chosen-${choice.kind}`">
                <BaseCover v-if="previewSrc" :src="previewSrc" />
                <figcaption data-part="label">
                    {{ t(`coverSource.chosen.${choice.kind}`) }}
                </figcaption>
            </figure>
            <template #actions>
                <BaseButton
                    v-if="keepable"
                    data-item="keep-embedded"
                    icon="change-cover"
                    :label="t('coverSource.keepEmbedded')"
                    :disabled="busy || choice?.kind === 'embedded'"
                    @click="chooseEmbedded"
                />
                <BaseButton
                    v-if="pending"
                    data-item="discard-cover"
                    icon="delete"
                    :label="t('coverSource.discard')"
                    :disabled="busy"
                    @click="choose(null)"
                />
                <BaseButton
                    v-if="pending"
                    data-item="save-cover"
                    icon="change-cover"
                    :label="t('coverSource.save')"
                    :disabled="busy"
                    @click="save"
                />
            </template>
        </ImageSourceField>
        <ReleasePictureSearch
            ref="search"
            v-model="releaseId"
            :owner="owner"
            :id="id"
            :active="active"
            :disabled="busy"
        />
        <BaseAlert v-if="error" tone="error" :message="error" />
        <BaseAlert
            v-else-if="result === 'media-folder'"
            tone="success"
            :message="t('coverSource.saved')"
        />
        <p
            v-else-if="result === 'data-folder'"
            data-part="form-note"
            data-item="storage"
            data-state="data-folder"
            role="status"
        >
            {{ t('coverSource.savedInData') }}
        </p>
        <PictureVersionList
            :owner="owner"
            :id="id"
            :active="active"
            :reload-key="versionsKey"
            :disabled="busy"
            @restored="onRestored"
        />
    </section>
</template>
