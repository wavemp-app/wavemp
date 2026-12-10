<script setup lang="ts">
import { ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Genre } from '@/api/generated/schema'
import BaseLink from '@/components/base/BaseLink.vue'
import { useInView } from '@/composables/useInView'
import { genreChipLimit, genreChipsOf } from '@/collection/genreChips'
import { listGenres } from '@/library/api'

/**
 * The largest genres of the library as a row of chips at the top of the home page, each a link to
 * the page of its genre. The base hides the row; a theme that shows it (THEMING.md, genre-chips)
 * makes it load: the genres are only requested once the row is shown. Without genres, or when
 * they cannot be loaded, the row stays empty, since it only offers shortcuts. Given genres (the
 * component overview) show at once, without a request.
 */
const props = defineProps<{
    /** Genres to show instead of loading them. */
    genres?: readonly Genre[]
}>()

const { t } = useI18n()
const root = ref<HTMLElement | null>(null)
const shown = useInView(root)
const genres = ref<readonly Genre[]>(props.genres ? genreChipsOf(props.genres) : [])
const status = ref<'idle' | 'loading' | 'ready' | 'error'>(props.genres ? 'ready' : 'idle')

async function load(): Promise<void> {
    status.value = 'loading'
    try {
        const page = await listGenres({ sort: 'TrackCount', limit: genreChipLimit })
        genres.value = genreChipsOf(page?.items ?? [])
        status.value = 'ready'
    } catch {
        status.value = 'error'
    }
}

watch(
    shown,
    (visible) => {
        if (visible && status.value === 'idle') {
            void load()
        }
    },
    { immediate: true },
)
</script>

<template>
    <nav
        ref="root"
        data-part="genre-chips"
        :aria-label="t('home.genres')"
        :data-state="status === 'ready' && genres.length === 0 ? 'empty' : status"
    >
        <ul v-if="genres.length > 0" data-part="chip-list">
            <li v-for="genre in genres" :key="genre.name ?? ''" data-part="chip-item">
                <BaseLink
                    part="chip"
                    :to="{ name: 'library-genre', params: { genre: genre.name ?? '' } }"
                >
                    <span data-part="label">{{ genre.name }}</span>
                </BaseLink>
            </li>
        </ul>
    </nav>
</template>
