<script setup lang="ts">
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
    ProblemCodeObject,
    type Artist,
    type ArtistPictureCandidate,
    type MusicBrainzArtistMatch,
} from '@/api/generated/models'
import { problemCodeOf, retryAfterSecondsOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import BaseProgress from '@/components/base/BaseProgress.vue'
import ImageSourceField from '@/components/images/ImageSourceField.vue'
import PictureVersionList from '@/components/images/PictureVersionList.vue'
import BaseSegmentedControl, {
    type SegmentOption,
} from '@/components/base/BaseSegmentedControl.vue'
import AvatarCropper from '@/components/profiles/AvatarCropper.vue'
import { useRetryMessage } from '@/composables/useRetryMessage'
import {
    fetchCandidatePreview,
    listMusicBrainzMatches,
    listPictureCandidates,
    removeOnlineArtistPicture,
    removeUploadedArtistPicture,
    takeOverPicture,
    uploadArtistPicture,
} from '@/library/artistPictureApi'
import {
    pictureFailureKey,
    pictureSourceRows,
    takeOverCropOf,
    type PictureSourceRow,
} from '@/library/artistPictures'
import {
    avatarUploadProblem,
    cropRectangle,
    initialCrop,
    type AvatarCrop,
} from '@/profiles/avatarCrop'
import { drawCrop, loadPicture, releasePicture, type LoadedPicture } from '@/profiles/avatarImage'
import { artistPictureSlotKinds, useCoversStore } from '@/stores/covers'
import ArtistCredit from './ArtistCredit.vue'
import ArtistMatchList from './ArtistMatchList.vue'
import LibraryCover from './LibraryCover.vue'
import PictureCandidateList from './PictureCandidateList.vue'

/**
 * Changes the picture of an artist (admins). The sources of the picture are listed in the order
 * in which they win (picture-sources): the picture in the artist folder, the uploaded picture, the
 * online picture and the album covers, each with its state, so the admin sees which one viewers
 * get and why a stored picture does not show. Upload: a JPEG, PNG or WebP picture is cropped to a
 * square like an avatar and uploaded. Online: only on request, the artist is looked up in
 * MusicBrainz (or the one chosen last time is used), then its pictures on Wikimedia Commons and,
 * with a key, fanart.tv are shown with previews; the chosen picture can be cropped and is taken
 * over only on confirmation. A failure of a service tells whether it cannot be reached, limits the
 * requests for a while (try again later) or has no usable picture; details stay in the server log.
 * The dialog stays open after a change and shows the new state; emits changed with the artist from
 * the answer, or without one when the page must load it again.
 */
const props = defineProps<{
    artist: Artist
}>()

const emit = defineEmits<{
    changed: [artist?: Artist]
}>()

const open = defineModel<boolean>('open', { default: false })

type Mode = 'upload' | 'online'
type LookupFailure = 'unavailable' | 'rateLimited' | 'error'
type MatchState = 'idle' | 'loading' | 'ready' | 'disabled' | LookupFailure
type CandidateState = 'idle' | 'loading' | 'ready' | LookupFailure
type PreviewState = 'idle' | 'loading' | 'ready' | 'noPicture' | LookupFailure

const { t } = useI18n()
const retryMessage = useRetryMessage()
const covers = useCoversStore()
const sourcesTitleId = useId()
const matchesTitleId = useId()
const candidatesTitleId = useId()
const cropTitleId = useId()

const mode = ref<Mode>('upload')
const busy = ref(false)
const error = ref<string | null>(null)
const success = ref<string | null>(null)

// Upload
const upload = ref<LoadedPicture | null>(null)
const uploadCrop = ref<AvatarCrop>({ x: 0, y: 0, zoom: 1 })
// Loads the replaced pictures again after an upload replaced the picture in the artist folder.
const versionsKey = ref(0)

// Online lookup
const matchState = ref<MatchState>('idle')
// Seconds until the limiting service may be asked again, per step, when the server names them.
const matchRetryAfter = ref<number | undefined>(undefined)
const candidateRetryAfter = ref<number | undefined>(undefined)
const previewRetryAfter = ref<number | undefined>(undefined)
const matches = ref<MusicBrainzArtistMatch[]>([])
const showMatches = ref(false)
const selectedMatch = ref<string | null>(null)
const candidateState = ref<CandidateState>('idle')
const candidates = ref<ArtistPictureCandidate[]>([])
const selectedCandidate = ref<string | null>(null)
const previewState = ref<PreviewState>('idle')
const preview = ref<LoadedPicture | null>(null)
const previewCrop = ref<AvatarCrop>({ x: 0, y: 0, zoom: 1 })
let lookupGeneration = 0
let previewGeneration = 0
let refreshing = false
// The MusicBrainz artist of the shown candidates (null: the one remembered for the artist).
let candidatesOf: string | null = null

const artistId = computed(() => props.artist.id ?? '')
const picture = computed(() => props.artist.picture ?? null)
const sources = computed(() => pictureSourceRows(picture.value))
const hasUploaded = computed(() => picture.value?.hasUploadedPicture ?? false)
const hasOnline = computed(() => picture.value?.hasOnlinePicture ?? false)
const remembered = computed(() => picture.value?.musicBrainzArtistId ?? null)
const chosenCandidate = computed(
    () => candidates.value.find((candidate) => candidate.id === selectedCandidate.value) ?? null,
)

const modeOptions = computed<SegmentOption[]>(() => [
    { value: 'upload', item: 'upload', label: t('artistPictures.modes.upload'), icon: 'upload' },
    {
        value: 'online',
        item: 'online',
        label: t('artistPictures.modes.online'),
        icon: 'search-online',
    },
])

const canUpload = computed(() => mode.value === 'upload' && !!upload.value && !busy.value)
const canTakeOver = computed(
    () =>
        mode.value === 'online' &&
        !!chosenCandidate.value?.id &&
        previewState.value !== 'loading' &&
        // The service has no usable picture for it any more, so the take-over would fail as well.
        previewState.value !== 'noPicture' &&
        !busy.value,
)

/** The text of the state of a source in the list of sources. */
function stateText(row: PictureSourceRow): string {
    if (row.state === 'active') {
        return t('artistPictures.sources.shown')
    }

    if (row.state === 'missing') {
        return t(`artistPictures.sources.missing.${row.source}`)
    }

    if (row.source === 'albums') {
        return t('artistPictures.sources.fallback')
    }

    return row.hiddenBy
        ? t(`artistPictures.sources.hiddenBy.${row.hiddenBy}`)
        : t('artistPictures.sources.stored')
}

function setUpload(next: LoadedPicture | null): void {
    releasePicture(upload.value)
    upload.value = next
    uploadCrop.value = next ? initialCrop(next) : { x: 0, y: 0, zoom: 1 }
}

function setPreview(next: LoadedPicture | null): void {
    releasePicture(preview.value)
    preview.value = next
    previewCrop.value = next ? initialCrop(next) : { x: 0, y: 0, zoom: 1 }
}

function resetLookup(): void {
    lookupGeneration++
    previewGeneration++
    matchState.value = 'idle'
    matches.value = []
    showMatches.value = false
    selectedMatch.value = null
    candidateState.value = 'idle'
    candidates.value = []
    selectedCandidate.value = null
    previewState.value = 'idle'
    setPreview(null)
}

function reset(): void {
    busy.value = false
    error.value = null
    success.value = null
    setUpload(null)
    resetLookup()
    mode.value = hasOnline.value && !hasUploaded.value ? 'online' : 'upload'
}

watch(open, (isOpen) => {
    if (isOpen) {
        reset()
    } else {
        setUpload(null)
        resetLookup()
    }
})

watch(mode, () => {
    error.value = null
    success.value = null
})

onBeforeUnmount(() => {
    setUpload(null)
    setPreview(null)
})

/** A picture from a file, a drop, a paste or an address (see ImageSourceField), to be cropped. */
async function onChoose(file: File): Promise<void> {
    error.value = null
    success.value = null
    const problem = avatarUploadProblem(file)
    if (problem) {
        error.value = t(
            problem === 'type' ? 'artistPictures.errors.type' : 'artistPictures.errors.size',
        )
        return
    }

    try {
        setUpload(await loadPicture(file))
    } catch {
        setUpload(null)
        error.value = t('artistPictures.errors.unreadable')
    }
}

/** Runs a change; afterwards the pictures of the artist are loaded again. */
async function run(action: () => Promise<Artist | undefined>, done: string): Promise<boolean> {
    if (busy.value) {
        return false
    }

    busy.value = true
    error.value = null
    success.value = null
    try {
        const changed = await action()
        covers.invalidate(['artist', ...artistPictureSlotKinds])
        success.value = done
        emit('changed', changed)
        return true
    } catch (failure) {
        error.value = retryMessage(
            pictureFailureKey(problemCodeOf(failure)),
            retryAfterSecondsOf(failure),
        )
        return false
    } finally {
        busy.value = false
    }
}

async function saveUpload(): Promise<void> {
    const loaded = upload.value
    if (!loaded) {
        return
    }

    let stored: Artist | undefined
    const saved = await run(async () => {
        const blob = await drawCrop(loaded, cropRectangle(uploadCrop.value, loaded))
        stored = await uploadArtistPicture(artistId.value, blob, 'artist.png')
        return stored
    }, t('artistPictures.upload.saved'))
    if (saved) {
        setUpload(null)
        versionsKey.value++
        // An artist with a folder of its own gets the picture there (it shows as the picture of
        // the folder); otherwise the server keeps it in its data folder as uploaded picture.
        const inData = stored?.picture?.hasUploadedPicture ?? true
        success.value = t(
            inData ? 'artistPictures.upload.savedInData' : 'artistPictures.upload.savedInFolder',
        )
    }
}

/** A replaced picture was put back into the artist folder; the dialog shows the new state. */
function onRestored(): void {
    error.value = null
    success.value = null
    covers.invalidate(['artist', ...artistPictureSlotKinds])
    emit('changed')
}

function removeUploaded(): Promise<boolean> {
    return run(async () => {
        await removeUploadedArtistPicture(artistId.value)
        return undefined
    }, t('artistPictures.upload.removed'))
}

function removeOnline(): Promise<boolean> {
    return run(async () => {
        await removeOnlineArtistPicture(artistId.value)
        return undefined
    }, t('artistPictures.online.removed'))
}

function lookupState(failure: unknown): 'disabled' | 'noPicture' | LookupFailure {
    switch (problemCodeOf(failure)) {
        case ProblemCodeObject.ArtistPicture_lookup_disabled:
            return 'disabled'
        case ProblemCodeObject.ArtistPicture_lookup_unavailable:
            return 'unavailable'
        case ProblemCodeObject.ArtistPicture_lookup_rate_limited:
            return 'rateLimited'
        case ProblemCodeObject.ArtistPicture_lookup_no_picture:
            return 'noPicture'
        default:
            return 'error'
    }
}

/** The message of a failed lookup of artists (MusicBrainz) or of pictures (the other services). */
function lookupMessage(state: MatchState | CandidateState, of: 'matches' | 'candidates'): string {
    if (state === 'unavailable') {
        return of === 'matches'
            ? t('artistPictures.online.musicBrainzUnavailable')
            : t('artistPictures.online.servicesUnavailable')
    }

    if (state === 'rateLimited') {
        return of === 'matches'
            ? retryMessage('artistPictures.online.musicBrainzRateLimited', matchRetryAfter.value)
            : retryMessage('artistPictures.online.servicesRateLimited', candidateRetryAfter.value)
    }

    return t('artistPictures.online.failed')
}

/** The note of a crop without its preview. */
function previewMessage(state: PreviewState): string {
    switch (state) {
        case 'unavailable':
            return t('artistPictures.online.previewUnavailable')
        case 'rateLimited':
            return retryMessage('artistPictures.online.previewRateLimited', previewRetryAfter.value)
        case 'noPicture':
            return t('artistPictures.online.previewNoPicture')
        default:
            return t('artistPictures.online.previewFailed')
    }
}

/** Starts the lookup: the artist chosen last time, otherwise the artists of MusicBrainz. */
function find(): Promise<void> {
    error.value = null
    success.value = null
    return remembered.value ? loadCandidates(null) : loadMatches()
}

async function loadMatches(): Promise<void> {
    const current = ++lookupGeneration
    showMatches.value = true
    matchState.value = 'loading'
    candidateState.value = 'idle'
    candidates.value = []
    selectedCandidate.value = null
    try {
        const page = await listMusicBrainzMatches(artistId.value)
        if (current !== lookupGeneration) {
            return
        }

        matches.value = (page?.items ?? []).filter((match) => !!match.musicBrainzArtistId)
        matchState.value = 'ready'
        const first = matches.value.find((match) => match.isRemembered) ?? matches.value[0] ?? null
        selectedMatch.value = first?.musicBrainzArtistId ?? null
        if (selectedMatch.value) {
            void loadCandidates(selectedMatch.value)
        }
    } catch (failure) {
        if (current === lookupGeneration) {
            const state = lookupState(failure)
            matchRetryAfter.value = retryAfterSecondsOf(failure)
            matchState.value = state === 'noPicture' ? 'error' : state
        }
    }
}

/** Loads the pictures of the MusicBrainz artist (null: the one remembered for the artist). */
async function loadCandidates(musicBrainzArtistId: string | null): Promise<void> {
    const current = ++lookupGeneration
    previewGeneration++
    candidatesOf = musicBrainzArtistId
    candidateState.value = 'loading'
    candidates.value = []
    selectedCandidate.value = null
    previewState.value = 'idle'
    setPreview(null)
    try {
        const page = await listPictureCandidates(artistId.value, musicBrainzArtistId)
        if (current !== lookupGeneration) {
            return
        }

        candidates.value = (page?.items ?? []).filter((candidate) => !!candidate.id)
        candidateState.value = 'ready'
        selectedCandidate.value = candidates.value[0]?.id ?? null
    } catch (failure) {
        if (current !== lookupGeneration) {
            return
        }

        const state = lookupState(failure)
        if (state === 'disabled') {
            matchState.value = 'disabled'
            candidateState.value = 'idle'
        } else {
            candidateRetryAfter.value = retryAfterSecondsOf(failure)
            candidateState.value = state === 'noPicture' ? 'error' : state
        }
    }
}

/**
 * The signed addresses of the previews expired while the dialog was open: lists the same pictures
 * again (the server answers from its cache) for new addresses and keeps the chosen picture.
 */
async function refreshCandidates(): Promise<void> {
    if (refreshing || candidateState.value !== 'ready') {
        return
    }

    refreshing = true
    const current = lookupGeneration
    try {
        const page = await listPictureCandidates(artistId.value, candidatesOf)
        if (current === lookupGeneration && page?.items) {
            candidates.value = page.items.filter((candidate) => !!candidate.id)
        }
    } catch {
        // The previews keep their placeholders; the lookup itself still works.
    } finally {
        refreshing = false
    }
}

/** Choosing another MusicBrainz artist shows its pictures. */
function onMatchChosen(id: string | null): void {
    if (id && id !== selectedMatch.value) {
        selectedMatch.value = id
        void loadCandidates(id)
    }
}

/** Loads the preview of the chosen picture for cropping. */
async function loadPreview(candidateId: string | null): Promise<void> {
    const current = ++previewGeneration
    setPreview(null)
    if (!candidateId) {
        previewState.value = 'idle'
        return
    }

    previewState.value = 'loading'
    try {
        const buffer = await fetchCandidatePreview(artistId.value, candidateId, 500)
        if (current !== previewGeneration) {
            return
        }

        if (!buffer || buffer.byteLength === 0) {
            previewState.value = 'noPicture'
            return
        }

        const loaded = await loadPicture(new Blob([buffer], { type: 'image/webp' }))
        if (current !== previewGeneration) {
            releasePicture(loaded)
            return
        }

        setPreview(loaded)
        previewState.value = 'ready'
    } catch (failure) {
        if (current !== previewGeneration) {
            return
        }

        const state = lookupState(failure)
        previewRetryAfter.value = retryAfterSecondsOf(failure)
        previewState.value = state === 'disabled' ? 'error' : state
        if (problemCodeOf(failure) === ProblemCodeObject.ArtistPicture_candidate_not_found) {
            error.value = t('artistPictures.errors.candidateExpired')
        }
    }
}

watch(selectedCandidate, (id) => void loadPreview(id))

/** Loads the preview of the chosen picture again after the service failed. */
function retryPreview(): void {
    void loadPreview(selectedCandidate.value)
}

async function takeOver(): Promise<void> {
    const candidate = chosenCandidate.value
    if (!candidate?.id) {
        return
    }

    const loaded = preview.value
    const crop = loaded ? takeOverCropOf(previewCrop.value, loaded) : null
    const candidateId = candidate.id
    const saved = await run(
        () => takeOverPicture(artistId.value, candidateId, crop),
        t('artistPictures.online.saved'),
    )
    if (saved) {
        resetLookup()
    }
}
</script>

<template>
    <BaseDialog v-model:open="open" data-item="artist-picture" :title="t('artistPictures.title')">
        <div
            v-if="open"
            data-part="artist-picture-editor"
            :data-state="mode"
            :aria-busy="busy ? 'true' : undefined"
        >
            <section
                data-part="online-section"
                data-item="sources"
                :aria-labelledby="sourcesTitleId"
            >
                <h3 :id="sourcesTitleId" data-part="online-section-title">
                    {{ t('artistPictures.sources.title') }}
                </h3>
                <ol data-part="picture-sources">
                    <li
                        v-for="row in sources"
                        :key="row.source"
                        data-part="picture-source"
                        :data-source="row.source"
                        :data-state="row.state"
                        :aria-current="row.state === 'active' ? 'true' : undefined"
                    >
                        <span data-part="picture-source-name">
                            {{ t(`artistPictures.sources.names.${row.source}`) }}
                        </span>
                        <span data-part="picture-source-state">{{ stateText(row) }}</span>
                    </li>
                </ol>
            </section>
            <BaseSegmentedControl
                v-model="mode"
                item="artist-picture-mode"
                :options="modeOptions"
                :label="t('artistPictures.mode')"
                :disabled="busy"
            />
            <BaseAlert v-if="error" tone="error" :message="error" />
            <BaseAlert v-if="success" tone="success" :message="success" />
            <section v-if="mode === 'upload'" data-part="online-section" data-item="upload">
                <AvatarCropper
                    v-if="upload"
                    v-model="uploadCrop"
                    :src="upload.url"
                    :picture="upload"
                    :disabled="busy"
                />
                <template v-else>
                    <LibraryCover
                        v-if="hasUploaded"
                        kind="artist-uploaded"
                        data-kind="artist"
                        :id="artistId"
                        :available="true"
                    />
                    <p data-part="form-note">{{ t('artistPictures.upload.hint') }}</p>
                </template>
                <ImageSourceField
                    :disabled="busy"
                    :choose-label="
                        upload
                            ? t('artistPictures.upload.chooseOther')
                            : t('artistPictures.upload.choose')
                    "
                    @choose="onChoose"
                >
                    <template #actions>
                        <BaseButton
                            v-if="hasUploaded && !upload"
                            data-item="remove-uploaded"
                            icon="delete"
                            :label="t('artistPictures.upload.remove')"
                            :disabled="busy"
                            @click="removeUploaded"
                        />
                    </template>
                </ImageSourceField>
                <PictureVersionList
                    owner="artist"
                    :id="artistId"
                    :active="open"
                    :reload-key="versionsKey"
                    :disabled="busy"
                    @restored="onRestored"
                />
            </section>
            <template v-else>
                <section
                    v-if="hasOnline && candidateState === 'idle' && matchState === 'idle'"
                    data-part="online-section"
                    data-item="online-picture"
                >
                    <LibraryCover
                        kind="artist-online"
                        data-kind="artist"
                        :id="artistId"
                        :available="true"
                    />
                    <ArtistCredit :credit="picture?.onlineCredit" />
                </section>
                <template v-if="matchState === 'disabled'">
                    <BaseAlert tone="info" :message="t('artistPictures.online.disabled')" />
                    <BaseLink data-item="artist-picture-settings" :to="{ name: 'admin-library' }">
                        {{ t('artistPictures.online.toSettings') }}
                    </BaseLink>
                </template>
                <template v-else>
                    <p
                        v-if="matchState === 'idle' && candidateState === 'idle'"
                        data-part="form-note"
                        data-item="online-privacy"
                    >
                        {{ t('artistPictures.online.hint') }}
                    </p>
                    <section
                        v-if="showMatches"
                        data-part="online-section"
                        data-item="matches"
                        :data-state="matchState"
                        :aria-busy="matchState === 'loading' ? 'true' : undefined"
                    >
                        <h3 :id="matchesTitleId" data-part="online-section-title">
                            {{ t('artistPictures.online.matches') }}
                        </h3>
                        <BaseProgress
                            v-if="matchState === 'loading'"
                            :label="t('artistPictures.online.searchingArtists')"
                        />
                        <BaseAlert
                            v-else-if="
                                matchState === 'unavailable' ||
                                matchState === 'rateLimited' ||
                                matchState === 'error'
                            "
                            tone="error"
                            :message="lookupMessage(matchState, 'matches')"
                        />
                        <BaseAlert
                            v-else-if="matches.length === 0"
                            tone="info"
                            :message="t('artistPictures.online.noMatches')"
                        />
                        <ArtistMatchList
                            v-else
                            :model-value="selectedMatch"
                            :matches="matches"
                            :labelledby="matchesTitleId"
                            :disabled="busy"
                            @update:model-value="onMatchChosen"
                        />
                    </section>
                    <section
                        v-if="candidateState !== 'idle'"
                        data-part="online-section"
                        data-item="candidates"
                        :data-state="candidateState"
                        :aria-busy="candidateState === 'loading' ? 'true' : undefined"
                    >
                        <h3 :id="candidatesTitleId" data-part="online-section-title">
                            {{ t('artistPictures.online.candidates') }}
                        </h3>
                        <BaseProgress
                            v-if="candidateState === 'loading'"
                            :label="t('artistPictures.online.searchingPictures')"
                        />
                        <BaseAlert
                            v-else-if="
                                candidateState === 'unavailable' ||
                                candidateState === 'rateLimited' ||
                                candidateState === 'error'
                            "
                            tone="error"
                            :message="lookupMessage(candidateState, 'candidates')"
                        />
                        <BaseAlert
                            v-else-if="candidates.length === 0"
                            tone="info"
                            :message="t('artistPictures.online.noPictures')"
                        />
                        <template v-else>
                            <PictureCandidateList
                                v-model="selectedCandidate"
                                :candidates="candidates"
                                :labelledby="candidatesTitleId"
                                :disabled="busy"
                                @expired="refreshCandidates"
                            />
                            <ArtistCredit v-if="chosenCandidate" :credit="chosenCandidate" />
                        </template>
                    </section>
                    <section
                        v-if="chosenCandidate && previewState !== 'idle'"
                        data-part="online-section"
                        data-item="crop"
                        :data-state="previewState"
                        :aria-labelledby="cropTitleId"
                    >
                        <h3 :id="cropTitleId" data-part="online-section-title">
                            {{ t('artistPictures.online.crop') }}
                        </h3>
                        <BaseProgress
                            v-if="previewState === 'loading'"
                            :label="t('artistPictures.online.loadingPreview')"
                        />
                        <AvatarCropper
                            v-else-if="preview"
                            v-model="previewCrop"
                            :src="preview.url"
                            :picture="preview"
                            :disabled="busy"
                        />
                        <template v-else>
                            <p data-part="form-note" data-item="preview-failure">
                                {{ previewMessage(previewState) }}
                            </p>
                            <div v-if="previewState !== 'noPicture'" data-part="view-actions">
                                <BaseButton
                                    data-item="retry-preview"
                                    :label="t('artistPictures.online.retryPreview')"
                                    :disabled="busy"
                                    @click="retryPreview"
                                />
                            </div>
                        </template>
                    </section>
                    <div data-part="view-actions">
                        <BaseButton
                            v-if="matchState === 'idle' && candidateState === 'idle'"
                            data-item="find-online"
                            icon="search-online"
                            :label="t('artistPictures.online.find')"
                            :disabled="busy"
                            @click="find"
                        />
                        <BaseButton
                            v-else-if="
                                !showMatches ||
                                matchState !== 'ready' ||
                                candidateState === 'unavailable' ||
                                candidateState === 'rateLimited' ||
                                candidateState === 'error'
                            "
                            data-item="change-match"
                            icon="search-online"
                            :label="
                                remembered && !showMatches
                                    ? t('artistPictures.online.otherArtist')
                                    : t('artistPictures.online.searchAgain')
                            "
                            :disabled="
                                busy || matchState === 'loading' || candidateState === 'loading'
                            "
                            @click="loadMatches"
                        />
                        <BaseButton
                            v-if="hasOnline"
                            data-item="remove-online"
                            icon="delete"
                            :label="t('artistPictures.online.remove')"
                            :disabled="busy"
                            @click="removeOnline"
                        />
                    </div>
                </template>
            </template>
        </div>
        <template #footer>
            <BaseButton :label="t('dialog.close')" :disabled="busy" @click="open = false" />
            <BaseButton
                v-if="mode === 'upload'"
                variant="primary"
                data-item="save-upload"
                :label="t('artistPictures.upload.save')"
                :disabled="!canUpload"
                @click="saveUpload"
            />
            <BaseButton
                v-else
                variant="primary"
                data-item="take-over"
                :label="t('artistPictures.online.takeOver')"
                :disabled="!canTakeOver"
                @click="takeOver"
            />
        </template>
    </BaseDialog>
</template>
