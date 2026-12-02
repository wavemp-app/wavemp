<script setup lang="ts">
import { useId } from 'vue'
import { useI18n } from 'vue-i18n'
import TileList, { type Tile } from './TileList.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import { useFormat } from '@/composables/useFormat'
import {
    groupKindOf,
    otherGroupLetter,
    type GroupRun,
    type UnknownGroupKind,
} from '@/library/listGroups'

/**
 * Tiles in the groups of the server, each a section with a heading and the tiles of the group:
 * albums by album artist, letter or year, artists and genres by letter. Each group carries the
 * position of its first entry in the whole list (data-position), also when the list is loaded from
 * the middle. With groupJump (at least two groups) the headings are buttons that open the overview
 * of the groups.
 */
const props = withDefaults(
    defineProps<{
        groups: readonly GroupRun<Tile>[]
        /** What an "unknown" group misses: the album artist or the year. */
        unknown?: UnknownGroupKind
        /** Accessible name of all groups together. */
        label: string
        /** data-state tokens of the groups, e.g. "zoomed-out" while the overview is open. */
        state?: string
        /** The headings open the overview of the groups (btn-group-jump). */
        groupJump?: boolean
        /** Whether the overview of the groups is open. */
        groupJumpOpen?: boolean
    }>(),
    { unknown: 'artist', state: undefined, groupJump: false, groupJumpOpen: false },
)

const emit = defineEmits<{
    /** The heading of a group was chosen: open the overview of the groups. */
    'group-jump': [position: number, opener: HTMLElement]
}>()

const { t } = useI18n()
const format = useFormat()
const listId = useId()

function titleId(index: number): string {
    return `${listId}-group-${index}`
}

function unknownTitle(): string {
    return props.unknown === 'year' ? t('library.unknownYear') : t('library.unknownArtist')
}

function title(run: GroupRun<Tile>): string {
    const group = run.group
    switch (groupKindOf(group.kind)) {
        case 'artist':
            return group.artist?.name || t('library.unknownArtist')
        case 'genre':
            return group.genre?.name || t('library.unknownGenre')
        case 'year':
            return typeof group.year === 'number'
                ? format.year(group.year)
                : t('library.unknownYear')
        case 'letter':
            return group.letter ?? otherGroupLetter
        case 'album':
            return group.album?.title || t('library.unknownAlbum')
        default:
            return unknownTitle()
    }
}

/** "#" is read out as what it stands for. */
function accessibleTitle(run: GroupRun<Tile>): string | undefined {
    return groupKindOf(run.group.kind) === 'letter' && run.group.letter === otherGroupLetter
        ? t('library.otherLetter')
        : undefined
}
</script>

<template>
    <div data-part="tile-groups" role="group" :aria-label="label" :data-state="state">
        <section
            v-for="(group, index) in groups"
            :key="group.id"
            data-part="tile-group"
            :data-kind="groupKindOf(group.group.kind)"
            :data-position="group.position"
            :aria-labelledby="titleId(index)"
        >
            <div data-part="tile-group-header">
                <h2
                    :id="titleId(index)"
                    data-part="tile-group-title"
                    :aria-label="groupJump ? undefined : accessibleTitle(group)"
                >
                    <button
                        v-if="groupJump"
                        type="button"
                        data-part="btn-group-jump"
                        aria-haspopup="dialog"
                        :aria-expanded="groupJumpOpen ? 'true' : 'false'"
                        :aria-label="accessibleTitle(group)"
                        :title="t('list.groupJump')"
                        @click="
                            emit('group-jump', group.position, $event.currentTarget as HTMLElement)
                        "
                    >
                        <span data-part="label">{{ title(group) }}</span>
                        <BaseIcon name="group-jump" />
                    </button>
                    <template v-else>{{ title(group) }}</template>
                </h2>
            </div>
            <TileList :tiles="group.items" :label="accessibleTitle(group) ?? title(group)" />
        </section>
    </div>
</template>
