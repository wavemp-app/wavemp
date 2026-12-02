<script setup lang="ts">
import { computed, onBeforeUnmount, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { ProblemCodeObject, type PictureVersion } from '@/api/generated/models'
import { problemCodeOf } from '@/api/problems'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import { formatDate, formatFileSize } from '@/i18n/format'
import {
    fetchPictureVersion,
    listPictureVersions,
    pictureVersionPageSize,
    restorePictureVersion,
    type PictureVersionOwner,
} from '@/library/pictureVersionApi'

/**
 * The pictures that the admin replaced in the music folder (cover of an album, own cover of a
 * song, picture of an artist), newest first, each with its preview, the time it was replaced, its
 * file name and size, and a button that restores it. The server keeps them as verified copies in
 * its data folder and keeps the picture shown now the same way before it restores one. Shown only
 * when there are such pictures; emits restored after a restore, so the owner shows the new state.
 */
const props = withDefaults(
    defineProps<{
        owner: PictureVersionOwner
        id: string
        /** Loads the list again when it becomes true, or when reloadKey changes. */
        active?: boolean
        /** Change it after another replacement of the picture to load the list again. */
        reloadKey?: number
        disabled?: boolean
    }>(),
    { active: true, reloadKey: 0, disabled: false },
)

const emit = defineEmits<{
    restored: []
}>()

type ListState = 'idle' | 'loading' | 'ready' | 'error'

const { t, locale } = useI18n()
const titleId = useId()

const state = ref<ListState>('idle')
const versions = ref<PictureVersion[]>([])
const total = ref(0)
const previews = ref<Record<string, string>>({})
const restoring = ref<string | null>(null)
const error = ref<string | null>(null)
const success = ref<string | null>(null)
let generation = 0

const shown = computed(() => versions.value.length > 0 || state.value === 'error')
const hasMore = computed(() => versions.value.length < total.value)
const busy = computed(() => !!restoring.value)

function releasePreviews(): void {
    for (const url of Object.values(previews.value)) {
        URL.revokeObjectURL(url)
    }

    previews.value = {}
}

async function loadPreview(version: PictureVersion, current: number): Promise<void> {
    const versionId = version.id
    if (!versionId || previews.value[versionId]) {
        return
    }

    try {
        const content = await fetchPictureVersion(versionId)
        if (current !== generation || !content) {
            return
        }

        previews.value = {
            ...previews.value,
            [versionId]: URL.createObjectURL(new Blob([content])),
        }
    } catch {
        // Without a preview the entry shows the placeholder of the theme; it can still be restored.
    }
}

async function load(offset: number): Promise<void> {
    const current = offset === 0 ? ++generation : generation
    if (offset === 0) {
        releasePreviews()
    }

    state.value = 'loading'
    try {
        const page = await listPictureVersions(
            props.owner,
            props.id,
            offset,
            pictureVersionPageSize,
        )
        if (current !== generation) {
            return
        }

        const items = page?.items ?? []
        versions.value = offset === 0 ? items : [...versions.value, ...items]
        total.value = page?.total ?? versions.value.length
        state.value = 'ready'
        await Promise.all(items.map((version) => loadPreview(version, current)))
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
    if (props.active) {
        void load(0)
    } else {
        generation++
        state.value = 'idle'
        releasePreviews()
    }
}

watch(() => [props.active, props.id, props.owner, props.reloadKey] as const, reset, {
    immediate: true,
})

onBeforeUnmount(() => {
    generation++
    releasePreviews()
})

function replacedAt(version: PictureVersion): string {
    return version.replacedAt
        ? formatDate(version.replacedAt, locale.value, { dateStyle: 'medium', timeStyle: 'short' })
        : ''
}

function details(version: PictureVersion): string {
    return t('pictureVersions.details', {
        name: version.fileName ?? '',
        size: formatFileSize(version.size ?? 0, locale.value),
    })
}

function failureKey(failure: unknown): string {
    switch (problemCodeOf(failure)) {
        case ProblemCodeObject.PictureVersion_not_found:
            return 'pictureVersions.errors.notFound'
        case ProblemCodeObject.PictureVersion_damaged:
            return 'pictureVersions.errors.damaged'
        case ProblemCodeObject.PictureBackup_failed:
            return 'pictureVersions.errors.backupFailed'
        case ProblemCodeObject.AlbumNot_found:
        case ProblemCodeObject.TrackNot_found:
        case ProblemCodeObject.ArtistNot_found:
            return 'pictureVersions.errors.ownerNotFound'
        default:
            return 'pictureVersions.errors.failed'
    }
}

async function restore(version: PictureVersion): Promise<void> {
    const versionId = version.id
    if (!versionId || busy.value || props.disabled) {
        return
    }

    restoring.value = versionId
    error.value = null
    success.value = null
    try {
        await restorePictureVersion(props.owner, props.id, versionId)
        emit('restored')
        await load(0)
        success.value = t('pictureVersions.restored')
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
        data-part="picture-versions"
        :data-state="state"
        :aria-labelledby="titleId"
        :aria-busy="busy || state === 'loading' ? 'true' : undefined"
    >
        <h3 :id="titleId" data-part="picture-versions-title">{{ t('pictureVersions.title') }}</h3>
        <p data-part="form-note" data-item="picture-versions-hint">
            {{ t('pictureVersions.hint') }}
        </p>
        <BaseAlert v-if="error" tone="error" :message="error" />
        <BaseAlert v-else-if="success" tone="success" :message="success" />
        <BaseAlert
            v-if="state === 'error'"
            tone="error"
            :message="t('pictureVersions.errors.loadFailed')"
        />
        <ul v-if="versions.length" data-part="picture-version-list">
            <li
                v-for="version in versions"
                :key="version.id ?? ''"
                data-part="picture-version"
                :data-state="
                    restoring === version.id ? 'restoring' : version.isCurrent ? 'current' : 'kept'
                "
                :aria-current="version.isCurrent ? 'true' : undefined"
            >
                <BaseCover :src="version.id ? (previews[version.id] ?? null) : null" />
                <span data-part="picture-version-info">
                    <span data-part="picture-version-date">{{ replacedAt(version) }}</span>
                    <span data-part="picture-version-details">{{ details(version) }}</span>
                </span>
                <span v-if="version.isCurrent" data-part="picture-version-state">
                    {{ t('pictureVersions.current') }}
                </span>
                <BaseButton
                    v-else
                    data-item="restore-picture"
                    icon="restore-picture"
                    :label="t('pictureVersions.restore')"
                    :disabled="busy || disabled"
                    @click="restore(version)"
                />
            </li>
        </ul>
        <BaseButton
            v-if="hasMore"
            data-item="more-picture-versions"
            :label="t('pictureVersions.more')"
            :disabled="state === 'loading'"
            @click="load(versions.length)"
        />
    </section>
</template>
