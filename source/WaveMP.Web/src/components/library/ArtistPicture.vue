<script setup lang="ts">
import { computed } from 'vue'
import type { ArtistPicture } from '@/api/generated/schema'
import BaseCover from '@/components/base/BaseCover.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import { artistPictureViewOf } from '@/library/artistPictures'
import LibraryCover from './LibraryCover.vue'

/**
 * Picture of an artist: its one picture (from its folder, uploaded or taken over from an online
 * service; a cover with data-kind="artist"), otherwise a cover with the icon of artists. Covers of
 * its albums are never shown in its place. The picture loads in the size it is shown with, times
 * the pixel density of the screen.
 */
const props = defineProps<{
    id: string | null | undefined
    picture: ArtistPicture | null | undefined
}>()

const view = computed(() => artistPictureViewOf(props.picture))
</script>

<template>
    <LibraryCover
        v-if="view.kind === 'picture'"
        kind="artist"
        data-kind="artist"
        :id="id"
        :available="!!id"
        :version="view.version"
    />
    <BaseCover v-else data-kind="artist" :placeholder="false">
        <BaseIcon name="artist" />
    </BaseCover>
</template>
