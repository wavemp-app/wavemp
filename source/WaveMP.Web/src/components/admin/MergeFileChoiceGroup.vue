<script setup lang="ts">
import { computed, nextTick, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { MergeChoiceKind, MergeFileChoice } from '@/admin/trackMerges'
import { nextSegmentIndex, segmentTabStop } from '@/components/base/segmented'
import { useFormat } from '@/composables/useFormat'
import { indicatorVariables, useIndicator } from '@/composables/useIndicator'
import { durationSeconds, fileKindKey, fileKindToken } from '@/library/presentation'

/**
 * The audio files or videos of the songs of a merge as a radio group: which one the merged song
 * keeps, each with its quality, and the one WaveMP proposes. Clicking a file chooses it. Like the
 * segmented control, the group holds an indicator part and tells themes the position of the
 * checked option (--wmp-active-index, --wmp-item-count, --wmp-indicator-x, -y, -width, -height).
 */
const props = withDefaults(
    defineProps<{
        kind: MergeChoiceKind
        choices: readonly MergeFileChoice[]
        /** Element with the accessible name of the group. */
        labelledby: string
        /** While the merge is asked again the group stays focusable but does nothing. */
        disabled?: boolean
    }>(),
    { disabled: false },
)

const emit = defineEmits<{
    choose: [fileId: string]
}>()

const { t } = useI18n()
const format = useFormat()

const group = ref<HTMLElement | null>(null)
const checked = computed(() => props.choices.findIndex((choice) => choice.checked))
// The arrow keys only move the focus, since every choice asks the server again; Space and Enter
// choose.
const focused = ref<number | null>(null)
const tabStop = computed(() =>
    focused.value !== null && focused.value < props.choices.length
        ? focused.value
        : segmentTabStop(
              checked.value,
              props.choices.map(() => false),
          ),
)
const indicator = useIndicator(group, '[aria-checked="true"]', () => [
    checked.value,
    props.choices.length,
])

function choose(choice: MergeFileChoice): void {
    if (!props.disabled && !choice.checked) {
        emit('choose', choice.file.id)
    }
}

async function onKeydown(event: KeyboardEvent): Promise<void> {
    const next = nextSegmentIndex(
        event.key,
        tabStop.value,
        props.choices.map(() => false),
    )
    if (next === null) {
        return
    }

    event.preventDefault()
    focused.value = next
    await nextTick()
    group.value?.querySelectorAll<HTMLElement>('[data-part="file-choice"]')[next]?.focus()
}

/** Leaving the group puts the tab stop back on the checked option. */
function onFocusOut(event: FocusEvent): void {
    if (!(event.relatedTarget instanceof Node && group.value?.contains(event.relatedTarget))) {
        focused.value = null
    }
}

/** Format, bitrate, resolution, length, tags and size of a file. */
function details(choice: MergeFileChoice): string[] {
    const file = choice.file
    const values = [file.relativePath.split('.').pop()?.toUpperCase() ?? '']
    if (file.bitrate) {
        values.push(t('files.bitrate', { value: format.number(Math.round(file.bitrate / 1000)) }))
    }

    if (file.width && file.height) {
        values.push(
            t('files.resolution', {
                width: format.number(file.width, { useGrouping: false }),
                height: format.number(file.height, { useGrouping: false }),
            }),
        )
    }

    const seconds = durationSeconds(file.durationMilliseconds)
    if (seconds !== null) {
        values.push(format.duration(seconds))
    }

    values.push(t('trackMerge.tags', { count: format.number(file.tagCount) }))
    values.push(format.fileSize(file.sizeBytes))
    return values.filter((value) => value !== '')
}
</script>

<template>
    <div
        ref="group"
        data-part="file-choices"
        role="radiogroup"
        :data-item="kind === 'Audio' ? 'audio' : 'video'"
        :aria-labelledby="labelledby"
        :aria-disabled="disabled ? 'true' : undefined"
        :style="indicatorVariables(choices.length, checked, indicator)"
        @keydown="onKeydown"
        @focusout="onFocusOut"
    >
        <span data-part="indicator" aria-hidden="true"></span>
        <button
            v-for="(choice, index) in choices"
            :key="choice.file.id"
            type="button"
            data-part="file-choice"
            role="radio"
            data-item="file"
            :data-state="choice.proposed ? 'proposed' : undefined"
            :aria-checked="choice.checked ? 'true' : 'false'"
            :aria-disabled="disabled ? 'true' : undefined"
            :tabindex="index === tabStop ? 0 : -1"
            @focus="focused = index"
            @click="choose(choice)"
        >
            <span data-part="file-path">{{ choice.file.relativePath }}</span>
            <span data-part="file-meta">
                <span data-part="badge" :data-state="fileKindToken(choice.file.kind)">
                    <span data-part="label">{{ t(fileKindKey(choice.file.kind)) }}</span>
                </span>
                <span v-if="choice.proposed" data-part="badge" data-state="proposed">
                    <span data-part="label">{{ t('trackMerge.proposed') }}</span>
                </span>
                <span
                    v-for="(detail, detailIndex) in details(choice)"
                    :key="detailIndex"
                    data-part="label"
                >
                    {{ detail }}
                </span>
            </span>
        </button>
    </div>
</template>
