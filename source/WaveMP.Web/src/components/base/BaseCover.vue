<script setup lang="ts">
import { computed } from 'vue'
import type { PartName } from '@/themes/parts'
import BaseIcon from './BaseIcon.vue'

/** Cover of a track or album. Without an image it shows the placeholder of the theme. */
const props = withDefaults(
    defineProps<{
        placeholder?: boolean
        /** URL of the picture; decorative, the name of the album or track is shown next to it. */
        src?: string | null
        /** Part of the element: the cover, or a decorative copy of it such as artwork-backdrop. */
        part?: PartName
        /** Whether the browser loads the picture only when it comes near the viewport. */
        lazy?: boolean
    }>(),
    { placeholder: true, src: null, part: 'cover', lazy: false },
)

const isPlaceholder = computed(() => !props.src && props.placeholder)
</script>

<template>
    <span
        :data-part="part"
        :data-state="isPlaceholder ? 'placeholder' : undefined"
        aria-hidden="true"
    >
        <img
            v-if="src"
            data-part="cover-image"
            :src="src"
            alt=""
            draggable="false"
            :loading="lazy ? 'lazy' : undefined"
        />
        <slot v-else-if="placeholder || $slots.default">
            <BaseIcon name="cover-placeholder" />
        </slot>
    </span>
</template>
