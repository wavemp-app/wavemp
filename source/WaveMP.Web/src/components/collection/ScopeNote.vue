<script setup lang="ts">
import type { RouteLocationRaw } from 'vue-router'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseLink from '@/components/base/BaseLink.vue'

/**
 * The note of a page of an album or artist in the "my music" of the profile: the page shows only
 * the songs of the "my music", and the link leads to the same page of the whole library.
 */
defineProps<{
    /** What the page shows. */
    message: string
    /** The same page without the "my music". */
    to: RouteLocationRaw
    /** Label of the link. */
    linkLabel: string
}>()
</script>

<template>
    <div data-part="scope-note" data-scope="my-music">
        <BaseAlert tone="info" :message="message" />
        <BaseLink :to="to" data-item="show-all">{{ linkLabel }}</BaseLink>
    </div>
</template>
