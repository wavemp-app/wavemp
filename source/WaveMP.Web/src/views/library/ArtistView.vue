<script setup lang="ts">
import { computed, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import { type Album, type Artist } from '@/api/generated/schema'
import { statusOf } from '@/api/problems'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import FavoriteButton from '@/components/collection/FavoriteButton.vue'
import ScopeNote from '@/components/collection/ScopeNote.vue'
import ArtistCredit from '@/components/library/ArtistCredit.vue'
import ArtistAliasDialog from '@/components/library/ArtistAliasDialog.vue'
import ArtistPicture from '@/components/library/ArtistPicture.vue'
import ArtistPictureDialog from '@/components/library/ArtistPictureDialog.vue'
import DetailHeader from '@/components/library/DetailHeader.vue'
import MetaItem from '@/components/library/MetaItem.vue'
import TileCollection from '@/components/library/TileCollection.vue'
import TrackCollection from '@/components/library/TrackCollection.vue'
import { useDetailTitle } from '@/composables/useDetailTitle'
import { useFormat } from '@/composables/useFormat'
import { useLibraryTiles } from '@/composables/useLibraryTiles'
import type { PagedListStatus } from '@/composables/usePagedList'
import { useViewRoute } from '@/composables/useViewRoute'
import { isMyMusic, withMyMusic } from '@/collection/presentation'
import { getArtist, listArtistAlbums } from '@/library/api'
import { useSessionStore } from '@/stores/session'

/**
 * An artist with its picture (with the credit of a picture from an online service), its albums
 * (also those it only contributes to), its songs and the heart that marks it as favorite. Admins
 * change the picture and the aliases (other names the search finds the artist by) in dialogs.
 * Opened from the "my music" (?myMusic=true), the page shows only the albums and songs of the
 * artist that belong to the "my music" of the profile, with their numbers from the server, and
 * links to the whole artist; its album tiles open the albums in the "my music" as well.
 */
const props = defineProps<{
    id: string
}>()

const { t } = useI18n()
const format = useFormat()
const tiles = useLibraryTiles()
const albumsTitleId = useId()
const songsTitleId = useId()
const session = useSessionStore()
const editingPicture = ref(false)
const editingAliases = ref(false)

const artist = ref<Artist | null>(null)
const status = ref<'loading' | 'ready' | 'notFound' | 'error'>('loading')
const albumsStatus = ref<PagedListStatus>('idle')
const songsStatus = ref<PagedListStatus>('idle')
let generation = 0

const busy = computed(
    () =>
        status.value === 'loading' ||
        albumsStatus.value === 'loading' ||
        songsStatus.value === 'loading',
)
const route = useViewRoute()
const myMusic = computed(() => isMyMusic(route.value.query))
const scope = computed(() => (myMusic.value ? { myMusic: true } : {}))
const filter = computed(() => ({ artistId: props.id, ...scope.value }))
const wholeArtist = computed(() => ({
    name: 'library-artist',
    params: { id: props.id },
    query: withMyMusic(route.value.query, false),
}))
const back = computed(() => ({
    name: 'library-section',
    params: { section: 'artists' },
    query: myMusic.value ? { myMusic: 'true' } : undefined,
}))

async function load(): Promise<void> {
    const current = ++generation
    status.value = 'loading'
    try {
        const loaded = await getArtist(props.id, scope.value)
        if (current !== generation) {
            return
        }

        artist.value = loaded ?? null
        status.value = loaded ? 'ready' : 'notFound'
    } catch (error) {
        if (current === generation) {
            artist.value = null
            status.value = statusOf(error) === 404 ? 'notFound' : 'error'
        }
    }
}

/** The picture changed: the answer of the API holds the artist, otherwise it is loaded again. */
async function onPictureChanged(changed?: Artist): Promise<void> {
    if (changed?.id === props.id && !myMusic.value) {
        artist.value = changed
        return
    }

    try {
        const loaded = await getArtist(props.id, scope.value)
        if (loaded) {
            artist.value = loaded
        }
    } catch {
        // The page keeps what it shows; the next visit loads the artist again.
    }
}

const showsOnlinePicture = computed(() => artist.value?.picture?.kind === 'Online')

function fetchAlbums(offset: number, limit: number) {
    return listArtistAlbums(props.id, { offset, limit, sort: 'Year', ...scope.value })
}

watch([() => props.id, myMusic], load, { immediate: true })
useDetailTitle(() => (status.value === 'ready' ? artist.value?.name : null))
</script>

<template>
    <div data-part="view" data-view="library-artist" :aria-busy="busy ? 'true' : undefined">
        <div v-if="status === 'notFound'" data-part="empty-state">
            <p data-part="empty-state-text">{{ t('library.artistNotFound') }}</p>
            <BaseLink :to="{ name: 'library-section', params: { section: 'artists' } }">
                {{ t('library.toLibrary') }}
            </BaseLink>
        </div>
        <div v-else-if="status === 'error'" data-part="empty-state">
            <p data-part="empty-state-title">{{ t('library.loadError') }}</p>
            <BaseButton :label="t('library.retry')" @click="load" />
        </div>
        <template v-else-if="artist">
            <DetailHeader :title="artist.name ?? ''" :back="back">
                <template #media>
                    <ArtistPicture :id="artist.id" :picture="artist.picture" />
                </template>
                <MetaItem field="albums" :label="t('list.albums')">
                    {{ format.number(artist.albumCount ?? 0) }}
                </MetaItem>
                <MetaItem field="tracks" :label="t('list.songs')">
                    {{ format.number(artist.trackCount ?? 0) }}
                </MetaItem>
                <ArtistCredit v-if="showsOnlinePicture" :credit="artist.picture?.onlineCredit" />
                <template #actions>
                    <FavoriteButton
                        data-item="favorite"
                        type="Artist"
                        :id="artist.id ?? id"
                        :favorite="artist.isFavorite"
                    />
                    <BaseButton
                        v-if="session.isAdmin"
                        data-item="artist-picture"
                        icon="change-cover"
                        :label="t('artistPictures.change')"
                        @click="editingPicture = true"
                    />
                    <BaseButton
                        v-if="session.isAdmin"
                        data-item="artist-aliases"
                        icon="edit-aliases"
                        :label="t('artistAliases.open')"
                        @click="editingAliases = true"
                    />
                </template>
            </DetailHeader>
            <ScopeNote
                v-if="myMusic"
                :message="t('collection.scope.artistNote')"
                :to="wholeArtist"
                :link-label="t('collection.scope.wholeArtist')"
            />
            <section
                v-if="(artist.albumCount ?? 0) > 0"
                data-part="section"
                data-item="albums"
                :aria-labelledby="albumsTitleId"
            >
                <h2 :id="albumsTitleId" data-part="section-title">
                    {{ t('library.albumsTitle') }}
                </h2>
                <TileCollection
                    :label="t('library.albumsTitle')"
                    :fetch-page="fetchAlbums"
                    :to-tile="(item: Album) => tiles.album(item, { myMusic })"
                    :reload-key="`${id}:${myMusic}`"
                    filtered
                    @status="albumsStatus = $event"
                />
            </section>
            <section data-part="section" data-item="tracks" :aria-labelledby="songsTitleId">
                <h2 :id="songsTitleId" data-part="section-title">{{ t('library.songsTitle') }}</h2>
                <TrackCollection
                    :label="t('library.songsTitle')"
                    :filter="filter"
                    @status="songsStatus = $event"
                />
            </section>
            <ArtistPictureDialog
                v-if="session.isAdmin"
                v-model:open="editingPicture"
                :artist="artist"
                @changed="onPictureChanged"
            />
            <ArtistAliasDialog
                v-if="session.isAdmin"
                v-model:open="editingAliases"
                :artist="artist"
            />
        </template>
    </div>
</template>
