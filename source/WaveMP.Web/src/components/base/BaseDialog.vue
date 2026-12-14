<script setup lang="ts">
import { onDeactivated, onMounted, ref, useId, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from './BaseButton.vue'

/**
 * Modal dialog on the native <dialog> element: focus handling and Escape come from the browser.
 * The slot header-start puts e.g. a back button in front of the title.
 *
 * The dialog never grows beyond the screen and never scrolls itself; header and footer stay in
 * sight. With scroll "body" (the default) the body scrolls; with scroll "list" only the long list
 * in the body scrolls (organize-items, playlist-choices, own-album-choices or track-picker-list),
 * and the parts around it stay in sight. The choice is in data-scroll, so a theme can tell both
 * apart.
 */
withDefaults(
    defineProps<{
        title: string
        /** What scrolls when the content is taller than the dialog: the body or its long list. */
        scroll?: 'body' | 'list'
    }>(),
    { scroll: 'body' },
)

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const titleId = useId()
const dialog = ref<HTMLDialogElement | null>(null)

function sync(): void {
    const element = dialog.value
    if (!element) {
        return
    }

    if (open.value && !element.open) {
        element.showModal?.()
    } else if (!open.value && element.open) {
        element.close?.()
    }
}

watch(open, sync)
onMounted(sync)

function close(): void {
    open.value = false
}

// A page kept alive in the background takes its dialogs out of the document: they close.
onDeactivated(close)
</script>

<template>
    <dialog
        ref="dialog"
        data-part="dialog"
        :data-scroll="scroll"
        :aria-labelledby="titleId"
        @close="close"
    >
        <div data-part="dialog-header">
            <slot name="header-start" />
            <h2 :id="titleId" data-part="dialog-title">{{ title }}</h2>
            <BaseButton
                part="btn-close"
                variant="icon"
                icon="close"
                :label="t('dialog.close')"
                @click="close"
            />
        </div>
        <div data-part="dialog-body">
            <slot />
        </div>
        <div v-if="$slots.footer" data-part="dialog-footer">
            <slot name="footer" />
        </div>
    </dialog>
</template>
