<script setup lang="ts">
import { computed } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseIcon from '@/components/base/BaseIcon.vue'
import type { RadioReason } from '@/api/generated/schema'

/**
 * Why the radio chose a song ("Why this song"), as the server names it: a code the note shows
 * translated, with the code in data-reason so a theme can style each reason (see THEMING.md).
 */
const props = defineProps<{
    reason: RadioReason
}>()

const { t } = useI18n()

/** The message of each reason of the API. */
const messageKeys: Record<RadioReason, string> = {
    SameArtist: 'radio.reasons.sameArtist',
    RelatedArtist: 'radio.reasons.relatedArtist',
    SameGenre: 'radio.reasons.sameGenre',
    CloseGenre: 'radio.reasons.closeGenre',
    SameMood: 'radio.reasons.sameMood',
    SamePlaylist: 'radio.reasons.samePlaylist',
    OftenHeardTogether: 'radio.reasons.oftenHeardTogether',
    OftenPlayed: 'radio.reasons.oftenPlayed',
    YourTaste: 'radio.reasons.yourTaste',
    Similar: 'radio.reasons.similar',
    Discovery: 'radio.reasons.discovery',
    PlayedEarlier: 'radio.reasons.playedEarlier',
    NoCloserSongs: 'radio.reasons.noCloserSongs',
}

const text = computed(() => t(messageKeys[props.reason]))
</script>

<template>
    <span data-part="radio-reason" :data-reason="reason" :title="t('radio.reasonTitle')">
        <BaseIcon name="radio" />
        <span data-part="label">{{ text }}</span>
    </span>
</template>
