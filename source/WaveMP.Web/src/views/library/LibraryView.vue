<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type {
    Album,
    AlbumSort,
    Artist,
    ArtistSort,
    Genre,
    GenreSort,
    Year,
} from '@/api/generated/schema'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import FavoritesCollection from '@/components/collection/FavoritesCollection.vue'
import LibraryScopeSwitch from '@/components/collection/LibraryScopeSwitch.vue'
import LibrarySourceFilter from '@/components/library/LibrarySourceFilter.vue'
import ShuffleAllButton from '@/components/library/ShuffleAllButton.vue'
import TileCollection from '@/components/library/TileCollection.vue'
import TrackCollection, { type TrackFilter } from '@/components/library/TrackCollection.vue'
import { isMyMusic, sourceOf } from '@/collection/presentation'
import { useLibraryTiles } from '@/composables/useLibraryTiles'
import type { PagedListStatus } from '@/composables/usePagedList'
import { useViewRoute } from '@/composables/useViewRoute'
import {
    listAlbumGroups,
    listAlbums,
    listArtistGroups,
    listGenreGroups,
    listArtists,
    listGenres,
    listYears,
} from '@/library/api'
import { queryText } from '@/library/search'
import { effectiveSort, parseSort, sortContext } from '@/library/sorting'

/**
 * A section of the library: the songs grouped by album, the recently added songs (newest first),
 * the favorites of the profile, or albums, artists, genres and years as tiles. Search text (?q=,
 * not for years and favorites), sort order (?sort=, ?direction=) and the "my music" filter
 * (?myMusic=true, not for favorites) and the media folder (?source=<id>, not for favorites) come
 * from the query of the route. The lists show the groups the server gives their sort order:
 * albums by album artist, letter or year, artists and genres by letter, songs by album, artist,
 * genre, year or letter. The songs offer "shuffle all" (not while searching).
 */
const props = defineProps<{
    /** Section of the library (route parameter), e.g. "songs". */
    section: string
}>()

const { t } = useI18n()
const route = useViewRoute()
const tiles = useLibraryTiles()
const status = ref<PagedListStatus>('idle')

// Years and favorites cannot be searched, so their sections ignore a search text and offer none.
const filterable = computed(() => props.section !== 'years' && props.section !== 'favorites')
// The favorites belong to the "my music" anyway, so their section offers no switch.
const scoped = computed(() => props.section !== 'favorites')
const myMusic = computed(() => scoped.value && isMyMusic(route.value.query))
// Every section but the favorites can be filtered by media folder.
const bySource = computed(() =>
    ['songs', 'recently-added', 'albums', 'artists', 'genres', 'years'].includes(props.section),
)
const sourceId = computed(() => (bySource.value ? sourceOf(route.value.query) : undefined))
const trackFilter = computed<TrackFilter>(() => ({
    ...(myMusic.value ? { myMusic: true } : {}),
    ...(sourceId.value ? { sourceId: sourceId.value } : {}),
}))
const tileFiltered = computed(() => myMusic.value || !!sourceId.value)
const search = computed(() => (filterable.value ? queryText(route.value.query) : ''))
const sortState = computed(() => {
    const list = sortContext({ name: 'library-section', params: { section: props.section } })
    return list ? parseSort(list, route.value.query, search.value !== '') : {}
})
const reloadKey = computed(() =>
    JSON.stringify([
        search.value,
        sortState.value.sort,
        sortState.value.direction,
        myMusic.value,
        sourceId.value,
    ]),
)
const showAll = computed(() => {
    const query = { ...route.value.query }
    delete query.q
    return { name: 'library-section', params: { section: props.section }, query }
})

const labels: Record<string, string> = {
    'recently-added': 'library.recentlyAdded',
    favorites: 'library.favorites',
    artists: 'library.artists',
    albums: 'library.albums',
    songs: 'library.songs',
    genres: 'library.genres',
    years: 'library.years',
}
const label = computed(() => t(labels[props.section] ?? 'library.songs'))

function query(offset: number, limit: number) {
    return {
        offset,
        limit,
        q: search.value || undefined,
        direction: sortState.value.direction,
        myMusic: myMusic.value || undefined,
    }
}

function fetchAlbums(offset: number, limit: number) {
    return listAlbums({
        ...query(offset, limit),
        sort: sortState.value.sort as AlbumSort,
        sourceId: sourceId.value,
    })
}

function fetchAlbumGroups(offset: number, limit: number) {
    return listAlbumGroups({
        ...query(offset, limit),
        sort: sortState.value.sort as AlbumSort,
        sourceId: sourceId.value,
    })
}

function fetchArtists(offset: number, limit: number) {
    return listArtists({
        ...query(offset, limit),
        sort: sortState.value.sort as ArtistSort,
        sourceId: sourceId.value,
    })
}

function fetchArtistGroups(offset: number, limit: number) {
    return listArtistGroups({
        ...query(offset, limit),
        sort: sortState.value.sort as ArtistSort,
        sourceId: sourceId.value,
    })
}

/** Albums without album artist or year form an unknown group when sorted by them. */
const albumUnknown = computed(() =>
    effectiveSort('albums', sortState.value, search.value !== '').sort === 'Year'
        ? 'year'
        : 'artist',
)

function fetchGenres(offset: number, limit: number) {
    return listGenres({
        ...query(offset, limit),
        sort: sortState.value.sort as GenreSort,
        sourceId: sourceId.value,
    })
}

function fetchGenreGroups(offset: number, limit: number) {
    return listGenreGroups({
        ...query(offset, limit),
        sort: sortState.value.sort as GenreSort,
        sourceId: sourceId.value,
    })
}

function fetchYears(offset: number, limit: number) {
    return listYears({
        offset,
        limit,
        direction: sortState.value.direction,
        myMusic: myMusic.value || undefined,
        sourceId: sourceId.value,
    })
}
</script>

<template>
    <div
        data-part="view"
        data-view="library"
        :data-section="section"
        :aria-busy="status === 'loading' ? 'true' : undefined"
    >
        <LibraryScopeSwitch v-if="scoped" />
        <LibrarySourceFilter v-if="bySource" />
        <ShuffleAllButton
            v-if="section === 'songs' && !search"
            :my-music="myMusic"
            :source-id="sourceId"
        />
        <template v-if="search">
            <BaseAlert tone="info" :message="t('library.filteredBy', { query: search })" />
            <BaseLink :to="showAll">{{ t('library.showAll') }}</BaseLink>
        </template>
        <TrackCollection
            v-if="section === 'songs'"
            :label="label"
            :filter="trackFilter"
            :search="search"
            :sort="sortState.sort"
            :direction="sortState.direction"
            @status="status = $event"
        />
        <TrackCollection
            v-else-if="section === 'recently-added'"
            :label="label"
            :filter="trackFilter"
            :search="search"
            sort="FirstSeenAt"
            direction="Desc"
            @status="status = $event"
        />
        <FavoritesCollection
            v-else-if="section === 'favorites'"
            :label="label"
            @status="status = $event"
        />
        <TileCollection
            v-else-if="section === 'albums'"
            :label="label"
            :fetch-page="fetchAlbums"
            :to-tile="(item: Album) => tiles.album(item, { myMusic })"
            :group-of="(item: Album) => item.group"
            :unknown="albumUnknown"
            :fetch-groups="fetchAlbumGroups"
            :reload-key="reloadKey"
            :search="search"
            :filtered="tileFiltered"
            @status="status = $event"
        />
        <TileCollection
            v-else-if="section === 'artists'"
            :label="label"
            :fetch-page="fetchArtists"
            :to-tile="(item: Artist) => tiles.artist(item, { myMusic })"
            :group-of="(item: Artist) => item.group"
            :fetch-groups="fetchArtistGroups"
            :reload-key="reloadKey"
            :search="search"
            :filtered="tileFiltered"
            @status="status = $event"
        />
        <TileCollection
            v-else-if="section === 'genres'"
            :label="label"
            :fetch-page="fetchGenres"
            :to-tile="(item: Genre) => tiles.genre(item)"
            :group-of="(item: Genre) => item.group"
            :fetch-groups="fetchGenreGroups"
            :reload-key="reloadKey"
            :search="search"
            :filtered="tileFiltered"
            @status="status = $event"
        />
        <TileCollection
            v-else-if="section === 'years'"
            :label="label"
            :fetch-page="fetchYears"
            :to-tile="(item: Year) => tiles.year(item)"
            :reload-key="reloadKey"
            :filtered="tileFiltered"
            @status="status = $event"
        />
    </div>
</template>
