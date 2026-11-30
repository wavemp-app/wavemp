<script setup lang="ts">
import { onMounted, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import type { ArtistPictureSettings } from '@/api/generated/models'
import { changedSettings } from '@/admin/settingsChanges'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseLink from '@/components/base/BaseLink.vue'
import { useSettingsLock } from '@/composables/useSettingsLock'
import { getArtistPictureSettings, updateArtistPictureSettings } from '@/library/artistPictureApi'

/**
 * Settings of the online lookup of artist pictures: the switch (off by default, then WaveMP sends
 * no request for artist pictures to any service). The optional key of fanart.tv is kept on the
 * page of the services, which a note links to. A note says what the lookup sends where. Saving
 * sends only the changed values.
 */
const { t } = useI18n()

const status = ref<'loading' | 'error' | 'ready'>('loading')
/** The settings the form shows as the server sent them; the base of the changes to save. */
const loaded = ref<ArtistPictureSettings | null>(null)
const enabled = ref(false)
const saving = ref(false)
const saved = ref(false)
const failed = ref(false)
/** Locked until the settings are loaded, so a loaded value never replaces what was typed. */
const locked = useSettingsLock(saving, () => status.value === 'ready')

function show(settings: ArtistPictureSettings | undefined): void {
    loaded.value = settings ?? null
    enabled.value = settings?.onlineLookupEnabled ?? false
}

async function load(): Promise<void> {
    status.value = 'loading'
    try {
        show(await getArtistPictureSettings())
        status.value = 'ready'
    } catch {
        status.value = 'error'
    }
}

async function save(): Promise<void> {
    if (saving.value) {
        return
    }

    saved.value = false
    failed.value = false
    saving.value = true
    try {
        show(
            await updateArtistPictureSettings(
                changedSettings(loaded.value, { onlineLookupEnabled: enabled.value }),
            ),
        )
        saved.value = true
    } catch {
        failed.value = true
    } finally {
        saving.value = false
    }
}

onMounted(load)
</script>

<template>
    <template v-if="status === 'error'">
        <BaseAlert tone="error" :message="t('artistPictureSettings.loadError')" />
        <div data-part="view-actions">
            <BaseButton data-item="retry" :label="t('library.retry')" @click="load" />
        </div>
    </template>
    <form
        v-else
        data-part="form"
        data-item="artist-picture-settings"
        :aria-busy="status === 'loading' ? 'true' : undefined"
        novalidate
        @submit.prevent="save"
    >
        <BaseCheckbox
            v-model="enabled"
            data-field="artist-pictures-online"
            :label="t('artistPictureSettings.enabled')"
            :hint="t('artistPictureSettings.enabledHint')"
            :disabled="locked"
        />
        <p data-part="form-note" data-item="fanart-tv-key-state">
            {{ t('artistPictureSettings.keyMoved') }}
            <BaseLink :to="{ name: 'admin-services' }" data-item="open-services">{{
                t('artistPictureSettings.openServices')
            }}</BaseLink>
        </p>
        <p data-part="form-note" data-item="artist-pictures-privacy">
            {{ t('artistPictureSettings.privacy') }}
        </p>
        <BaseAlert v-if="saved" tone="success" :message="t('artistPictureSettings.saved')" />
        <BaseAlert v-if="failed" tone="error" :message="t('artistPictureSettings.saveError')" />
        <div data-part="view-actions">
            <BaseButton
                type="submit"
                variant="primary"
                :label="t('artistPictureSettings.save')"
                :disabled="locked"
            />
        </div>
    </form>
</template>
