<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Mood } from '@/api/generated/models'
import BaseLink from '@/components/base/BaseLink.vue'
import { useInView } from '@/composables/useInView'
import { moodChipLimit, moodChipsOf } from '@/collection/genreChips'
import { listMoods } from '@/library/api'

/**
 * The largest moods of the library as a row of chips next to the genre chips of the home page,
 * each a link to the page of its mood. Like the genre chips, the base hides the row and a theme
 * that shows it (THEMING.md, mood-chips) makes it load. The row only shows when the library has
 * moods: without moods, or when they cannot be loaded, it is hidden. Given moods (the component
 * overview) show at once, without a request.
 */
const props = defineProps<{
    /** Moods to show instead of loading them. */
    moods?: readonly Mood[]
}>()

const { t } = useI18n()
const root = ref<HTMLElement | null>(null)
const shown = useInView(root)
const moods = ref<readonly Mood[]>(props.moods ? moodChipsOf(props.moods) : [])
const status = ref<'idle' | 'loading' | 'ready' | 'error'>(props.moods ? 'ready' : 'idle')
const state = computed(() =>
    status.value === 'ready' && moods.value.length === 0 ? 'empty' : status.value,
)

async function load(): Promise<void> {
    status.value = 'loading'
    try {
        const page = await listMoods({ sort: 'TrackCount', limit: moodChipLimit })
        moods.value = moodChipsOf(page?.items ?? [])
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
        data-part="mood-chips"
        :aria-label="t('home.moods')"
        :data-state="state"
        :hidden="state === 'empty' || state === 'error'"
    >
        <ul v-if="moods.length > 0" data-part="chip-list">
            <li v-for="mood in moods" :key="mood.name ?? ''" data-part="chip-item">
                <BaseLink
                    part="chip"
                    :to="{ name: 'library-mood', params: { mood: mood.name ?? '' } }"
                >
                    <span data-part="label">{{ mood.name }}</span>
                </BaseLink>
            </li>
        </ul>
    </nav>
</template>
