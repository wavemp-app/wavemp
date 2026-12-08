<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCover from '@/components/base/BaseCover.vue'
import LoadMore from '@/components/library/LoadMore.vue'
import { useFormat } from '@/composables/useFormat'
import type { StreamingRow } from '@/streaming/presentation'

/**
 * A list of a streaming service: playlists, albums or songs with their artwork from the service.
 * Playlists and albums open their songs; every playable row can be played at the service.
 */
const props = withDefaults(
    defineProps<{
        rows: readonly StreamingRow[]
        /** Accessible name of the list. */
        label: string
        loading?: boolean
        /** Whether the service has more rows than loaded. */
        more?: boolean
        /** The row that plays at the service, by its address. */
        current?: string | null
        disabled?: boolean
    }>(),
    { loading: false, more: false, current: null, disabled: false },
)

const emit = defineEmits<{
    play: [row: StreamingRow, index: number]
    open: [row: StreamingRow]
    load: []
}>()

const { t } = useI18n()
const format = useFormat()

function tokens(row: StreamingRow): string | undefined {
    const states = [
        ...(row.uri === props.current ? ['current'] : []),
        ...(row.playable ? [] : ['unavailable']),
    ]
    return states.length > 0 ? states.join(' ') : undefined
}
</script>

<template>
    <ul data-part="streaming-list" :aria-label="label" :aria-busy="loading ? 'true' : undefined">
        <li
            v-for="(row, index) in rows"
            :key="`${row.kind}:${row.id}`"
            data-part="streaming-item"
            :data-kind="row.kind"
            :data-state="tokens(row)"
            :aria-current="row.uri === current ? 'true' : undefined"
            :aria-disabled="row.playable ? undefined : 'true'"
        >
            <BaseCover :src="row.thumbnailUrl ?? null" lazy />
            <component
                :is="row.kind === 'track' ? 'div' : 'button'"
                data-part="streaming-item-info"
                :type="row.kind === 'track' ? undefined : 'button'"
                :disabled="row.kind === 'track' ? undefined : disabled"
                @click="row.kind === 'track' ? undefined : emit('open', row)"
            >
                <span data-part="streaming-item-title">{{ row.title }}</span>
                <span data-part="streaming-item-meta">{{ row.detail }}</span>
            </component>
            <span v-if="row.duration !== undefined" data-part="streaming-item-duration">{{
                format.duration(row.duration)
            }}</span>
            <BaseButton
                data-item="play"
                variant="icon"
                icon="play-now"
                :label="t('streaming.list.play', { title: row.title })"
                :disabled="disabled || !row.playable"
                @click="emit('play', row, index)"
            />
        </li>
    </ul>
    <div v-if="rows.length === 0 && !loading" data-part="empty-state">
        <p data-part="empty-state-text">{{ t('streaming.list.empty') }}</p>
    </div>
    <LoadMore v-if="more" :loading="loading" @load="emit('load')" />
</template>
