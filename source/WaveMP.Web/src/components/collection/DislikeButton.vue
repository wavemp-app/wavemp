<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import { useCollectionStore } from '@/stores/collection'

/**
 * Thumbs down of a song for the profile (toggle button), next to the heart: random selections
 * (shuffle all, autoplay) never choose the song, while an album, a playlist or the song itself
 * still play it. Heart and thumbs down exclude each other; one tap takes it back. It shows the
 * state of the API (isDisliked) unless the profile changed it since. In lists it is no tab stop
 * (focusable false), since the rows are; the menu of a song offers the same.
 */
const props = withDefaults(
    defineProps<{
        id: string
        /** State of the API, isDisliked of the track. */
        disliked?: boolean | null
        focusable?: boolean
    }>(),
    { disliked: false, focusable: true },
)

const { t } = useI18n()
const collection = useCollectionStore()
const on = computed(() => collection.isDisliked(props.id, props.disliked))

function toggle(): void {
    void collection.toggleDislike(props.id, props.disliked)
}
</script>

<template>
    <BaseButton
        part="btn-dislike"
        variant="icon"
        :icon="on ? 'dislike' : 'dislike-off'"
        :label="t('collection.dislike')"
        :pressed="on"
        :state="on ? 'on' : 'off'"
        :tabindex="focusable ? undefined : -1"
        @click.stop="toggle"
        @dblclick.stop
        @pointerdown.stop
    />
</template>
