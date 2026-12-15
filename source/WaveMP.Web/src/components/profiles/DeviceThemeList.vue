<script setup lang="ts">
import { useId } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Device } from '@/api/generated/schema'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseIcon from '@/components/base/BaseIcon.vue'
import { deviceIconSlot } from '@/devices/presentation'
import { toThemeChoice } from '@/themes/choice'
import { hasVariants, resolveThemeId, themeById } from '@/themes/themes'

/**
 * The devices of the profile that show a theme of their own instead of the theme of the profile,
 * each with its theme and a button that lets it show the theme of the profile again. Controlled
 * through props and events only; DeviceThemes.vue loads the devices.
 */
const props = withDefaults(
    defineProps<{
        devices: readonly Device[]
        /** The id of this device. */
        currentId: string
        /** Whether the devices are loading, shown or could not be loaded. */
        status?: 'loading' | 'ready' | 'error'
        /** The device whose reset is being saved. */
        busy?: string | null
        /** The result of the last reset. */
        message?: { tone: 'error' | 'success'; text: string } | null
    }>(),
    { status: 'ready', busy: null, message: null },
)

const emit = defineEmits<{
    /** Asks to let a device show the theme of the profile again. */
    reset: [device: Device]
}>()

const { t } = useI18n()
const titleId = useId()

/** The theme of a device as text, e.g. "Petal, Dark"; the appearance only for two variants. */
function themeText(device: Device): string {
    const own = toThemeChoice(device.ownTheme)
    if (!own) {
        return ''
    }

    const theme = themeById(resolveThemeId(own.id))
    return hasVariants(theme)
        ? t('settings.deviceThemes.theme', {
              theme: theme.name,
              appearance: t(`settings.themeAppearances.${own.appearance}`),
          })
        : theme.name
}

function isCurrent(device: Device): boolean {
    return device.id === props.currentId
}

function stateOf(device: Device): string | undefined {
    const tokens = [isCurrent(device) ? 'current' : '', props.busy === device.id ? 'busy' : '']
    return tokens.filter(Boolean).join(' ') || undefined
}
</script>

<template>
    <div
        data-part="device-themes"
        :data-state="status"
        :aria-labelledby="titleId"
        :aria-busy="status === 'loading' || undefined"
        role="group"
    >
        <h3 :id="titleId" data-part="device-themes-title">
            {{ t('settings.deviceThemes.title') }}
        </h3>
        <BaseAlert
            v-if="status === 'error'"
            tone="error"
            :message="t('settings.deviceThemes.loadError')"
        />
        <template v-else>
            <p data-part="form-note">{{ t('settings.deviceThemes.hint') }}</p>
            <BaseAlert v-if="message" :tone="message.tone" :message="message.text" />
            <ul data-part="device-theme-list" :aria-labelledby="titleId">
                <li
                    v-for="device in devices"
                    :key="device.id ?? ''"
                    data-part="device-theme-item"
                    :data-state="stateOf(device)"
                >
                    <BaseIcon :name="deviceIconSlot(device.type)" />
                    <span data-part="device-theme-info">
                        <span data-part="label">{{ device.name }}</span>
                        <span data-part="device-meta">{{
                            isCurrent(device)
                                ? t('settings.deviceThemes.current', { theme: themeText(device) })
                                : themeText(device)
                        }}</span>
                    </span>
                    <BaseButton
                        data-item="reset-device-theme"
                        icon="reset-device-theme"
                        :label="t('settings.deviceThemes.reset')"
                        :aria-label="
                            t('settings.deviceThemes.resetDevice', { device: device.name ?? '' })
                        "
                        :disabled="busy !== null"
                        @click="emit('reset', device)"
                    />
                </li>
            </ul>
        </template>
    </div>
</template>
