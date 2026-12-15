<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { Device } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'
import { problemCodeOf } from '@/api/problems'
import DeviceThemeList from '@/components/profiles/DeviceThemeList.vue'
import { listDevices, setDeviceTheme } from '@/devices/api'
import { useDeviceThemeStore } from '@/stores/deviceTheme'
import { useDevicesStore } from '@/stores/devices'

/**
 * Loads the devices of the profile with a theme of their own (ownTheme=true) for the settings page
 * and resets them to the theme of the profile. Shown only while there are such devices; it follows
 * devices that get or lose their own theme elsewhere while it is shown.
 */
const { t } = useI18n()
const devices = useDevicesStore()
const deviceTheme = useDeviceThemeStore()

const status = ref<'loading' | 'ready' | 'error'>('loading')
const items = ref<Device[]>([])
const busy = ref<string | null>(null)
const message = ref<{ tone: 'error' | 'success'; text: string } | null>(null)

const shown = computed(() => status.value === 'error' || items.value.length > 0)

async function load(quiet = false): Promise<void> {
    if (!quiet) {
        status.value = 'loading'
    }

    try {
        items.value = await fetchAllPages((offset, limit) => listDevices(offset, limit, true))
        status.value = 'ready'
    } catch {
        if (!quiet) {
            status.value = 'error'
        }
    }
}

async function reset(device: Device): Promise<void> {
    const id = device.id ?? ''
    if (busy.value !== null) {
        return
    }

    busy.value = id
    message.value = null
    try {
        if (id === devices.self.id) {
            await deviceTheme.setScope('profile')
        } else {
            await setDeviceTheme(id, { scope: 'Profile' })
        }

        items.value = items.value.filter((item) => item.id !== id)
        message.value = {
            tone: 'success',
            text: t('settings.deviceThemes.resetDone', { device: device.name ?? '' }),
        }
    } catch (error) {
        const notFound = problemCodeOf(error) === 'device.not_found'
        message.value = {
            tone: 'error',
            text: t(
                notFound
                    ? 'settings.deviceThemes.errors.notFound'
                    : 'settings.deviceThemes.errors.resetFailed',
            ),
        }
        void load(true)
    } finally {
        busy.value = null
    }
}

// Devices that get or lose their own theme here or elsewhere show up or disappear.
watch([() => devices.devices, () => deviceTheme.state], () => {
    if (status.value !== 'loading' && busy.value === null) {
        void load(true)
    }
})

onMounted(() => {
    void load()
})
</script>

<template>
    <DeviceThemeList
        v-if="shown"
        :devices="items"
        :current-id="devices.self.id"
        :status="status"
        :busy="busy"
        :message="message"
        @reset="reset"
    />
</template>
