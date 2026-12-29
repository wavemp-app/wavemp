<script setup lang="ts">
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'

/**
 * The controls of the video or the visualization in full screen: the button that leaves the full
 * screen and, in the own full screen of the app on the iPhone, the one that hands the video to the
 * full screen of the system with its controls. They show for a few seconds after entering, a tap,
 * a movement of the mouse or a key (shown), then they hide (hidden), so nothing covers the
 * picture; the base lets taps through hidden controls, so the first tap only shows them.
 */
withDefaults(
    defineProps<{
        /** Whether the controls are shown right now. */
        shown?: boolean
        /** Whether the video can go to the full screen of the system (iPhone). */
        system?: boolean
    }>(),
    { shown: true, system: false },
)

const emit = defineEmits<{
    /** Leaves the full screen. */
    close: []
    /** Shows the video in the full screen of the system. */
    system: []
}>()

const { t } = useI18n()
</script>

<template>
    <div
        data-part="fullscreen-controls"
        role="group"
        :aria-label="t('nowPlaying.fullscreenControls')"
        :data-state="shown ? 'shown' : 'hidden'"
    >
        <BaseButton
            v-if="system"
            part="btn-system-fullscreen"
            variant="icon"
            icon="system-fullscreen"
            :label="t('nowPlaying.systemFullscreen')"
            @click.stop="emit('system')"
        />
        <BaseButton
            part="btn-fullscreen-close"
            variant="icon"
            icon="exit-fullscreen"
            :label="t('nowPlaying.exitFullscreen')"
            @click.stop="emit('close')"
        />
    </div>
</template>
