<script setup lang="ts">
import { onBeforeUnmount, ref, shallowRef, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import {
    ProblemCodeObject,
    WantedTrackSortObject,
    WantedTrackStateObject,
    type WantedTrack,
    type WantedTrackSort,
    type WantedTrackState,
} from '@/api/generated/models'
import { problemCodeOf } from '@/api/problems'
import AdminNav from '@/components/admin/AdminNav.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import LoadMore from '@/components/library/LoadMore.vue'
import WantedTrackFilters from '@/components/wanted/WantedTrackFilters.vue'
import WantedTrackList from '@/components/wanted/WantedTrackList.vue'
import { usePagedList } from '@/composables/usePagedList'
import { searchDelay } from '@/composables/useSearchField'
import { normalizeQuery } from '@/library/search'
import {
    attachWantedTrack,
    dismissWantedTrackMatch,
    listWantedTracks,
    setWantedTrackDeclined,
    type WantedTrackQuery,
} from '@/wanted/api'

/**
 * Admin page: the wanted songs, songs of imported playlists the library has no file of. Lists who
 * wants each song in which playlist and since when; a song is marked as "will not be added" (it
 * stays greyed out in the playlists, marked) or wanted again. A song of the library that may be the
 * wanted one under other tags stands beside it; the admin confirms it, dismisses it or corrects its
 * tags. With trackId (from the review inbox), only the wanted songs that song may be are listed.
 */
const props = defineProps<{
    trackId?: string
}>()

const { t } = useI18n()
const titleId = useId()

const state = ref<WantedTrackState>(
    props.trackId ? WantedTrackStateObject.PossibleMatches : WantedTrackStateObject.Wanted,
)
const sort = ref<WantedTrackSort>(WantedTrackSortObject.CreatedAt)
const search = ref('')
const query = ref('')
const pending = shallowRef<ReadonlySet<string>>(new Set())
const error = ref<string | null>(null)
let timer: ReturnType<typeof setTimeout> | undefined

function currentQuery(): WantedTrackQuery {
    return {
        state: state.value,
        sort: sort.value,
        ...(query.value ? { q: query.value } : {}),
        ...(props.trackId ? { trackId: props.trackId } : {}),
    }
}

const list = usePagedList((offset, limit) => listWantedTracks({ ...currentQuery(), offset, limit }))

function reload(): Promise<void> {
    error.value = null
    return list.reload()
}

watch([state, sort, () => props.trackId], () => void reload())
watch(search, (value) => {
    clearTimeout(timer)
    timer = setTimeout(() => {
        const next = normalizeQuery(value)
        if (next !== query.value) {
            query.value = next
            void reload()
        }
    }, searchDelay)
})

void reload()
onBeforeUnmount(() => clearTimeout(timer))

/** Replaces a song of the list, or removes it (undefined); the total follows. */
function replace(id: string, next: WantedTrack | undefined): void {
    const items = list.items.value
    const index = items.findIndex((item) => item.id === id)
    if (index < 0) {
        return
    }

    list.items.value = next
        ? items.map((item, position) => (position === index ? next : item))
        : items.filter((_, position) => position !== index)
    if (!next) {
        list.total.value = Math.max(0, list.total.value - 1)
    }
}

/** Runs a change of a song; the song is busy until it is done. */
async function change(id: string, run: () => Promise<void>, failureKey: string): Promise<void> {
    if (pending.value.has(id)) {
        return
    }

    pending.value = new Set([...pending.value, id])
    error.value = null
    try {
        await run()
    } catch (failure) {
        const code = problemCodeOf(failure)
        if (code === ProblemCodeObject.WantedNot_found) {
            // Found by a scan or confirmed elsewhere in the meantime: the song is no longer wanted.
            replace(id, undefined)
        } else {
            error.value = t(
                code === ProblemCodeObject.TrackNot_found
                    ? 'wantedTracks.errors.trackGone'
                    : failureKey,
            )
        }
    } finally {
        const next = new Set(pending.value)
        next.delete(id)
        pending.value = next
    }
}

function decline(id: string, declined: boolean): void {
    void change(
        id,
        async () => {
            const updated = await setWantedTrackDeclined(id, declined)
            // The song keeps its place until the list loads again, so the admin can undo the change.
            replace(id, updated ?? undefined)
        },
        'wantedTracks.errors.declineFailed',
    )
}

function confirm(id: string, trackId: string): void {
    void change(
        id,
        async () => {
            await attachWantedTrack(id, trackId)
            replace(id, undefined)
        },
        'wantedTracks.errors.confirmFailed',
    )
}

function dismiss(id: string, trackId: string): void {
    void change(
        id,
        async () => {
            await dismissWantedTrackMatch(id, trackId)
            const item = list.items.value.find((entry) => entry.id === id)
            if (item) {
                replace(id, {
                    ...item,
                    possibleMatches: (item.possibleMatches ?? []).filter(
                        (match) => match.track?.id !== trackId,
                    ),
                })
            }
        },
        'wantedTracks.errors.dismissFailed',
    )
}
</script>

<template>
    <div data-part="view" data-view="admin-wanted">
        <AdminNav />
        <section data-part="section" data-item="wanted" :aria-labelledby="titleId">
            <h2 :id="titleId" data-part="section-title">{{ t('wantedTracks.title') }}</h2>
            <p data-part="form-note">{{ t('wantedTracks.hint') }}</p>
            <div v-if="trackId" data-part="view-actions" data-item="wanted-track-filter">
                <p data-part="form-note">{{ t('wantedTracks.trackFilter') }}</p>
                <BaseLink data-item="all-wanted" :to="{ name: 'admin-wanted' }">
                    {{ t('wantedTracks.showAll') }}
                </BaseLink>
            </div>
            <WantedTrackFilters v-model:search="search" v-model:state="state" v-model:sort="sort" />
            <BaseAlert v-if="error" tone="error" :message="error" />
            <div v-if="list.status.value === 'error'" data-part="empty-state">
                <p data-part="empty-state-title">{{ t('wantedTracks.loadError') }}</p>
                <BaseButton :label="t('library.retry')" @click="reload" />
            </div>
            <div
                v-else-if="list.status.value === 'ready' && list.items.value.length === 0"
                data-part="empty-state"
            >
                <p data-part="empty-state-title">
                    {{ query || trackId ? t('wantedTracks.noMatches') : t('wantedTracks.empty') }}
                </p>
                <p v-if="!query && !trackId" data-part="empty-state-text">
                    {{ t('wantedTracks.emptyText') }}
                </p>
            </div>
            <template v-else-if="list.items.value.length > 0">
                <WantedTrackList
                    :items="list.items.value"
                    :label="t('wantedTracks.listLabel')"
                    :pending="pending"
                    :busy="list.status.value === 'loading'"
                    @decline="decline"
                    @confirm="confirm"
                    @dismiss="dismiss"
                />
                <LoadMore
                    v-if="list.hasMore.value"
                    :loading="list.loadingMore.value"
                    @load="list.loadMore()"
                />
            </template>
        </section>
    </div>
</template>
