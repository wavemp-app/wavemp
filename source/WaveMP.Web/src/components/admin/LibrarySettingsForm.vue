<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type { LibrarySettings } from '@/api/generated/schema'
import { problemCodeOf, validationErrorsOf } from '@/api/problems'
import { customIntervalKey, formatList, intervalOptions, parseList } from '@/admin/presentation'
import { changedSettings } from '@/admin/settingsChanges'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseCheckbox from '@/components/base/BaseCheckbox.vue'
import BaseSelect, { type SelectOption } from '@/components/base/BaseSelect.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import { useFormat } from '@/composables/useFormat'
import { useSettingsLock } from '@/composables/useSettingsLock'
import { validationMessagesByField, type ValidationMessageOptions } from '@/i18n/validation'
import { useLibrarySettingsStore } from '@/stores/librarySettings'

type Field = 'interval' | 'audio' | 'video' | 'images' | 'placeholderGenres'

/**
 * Settings of the library: scan interval, file watcher, extension lists, the placeholder genres
 * (genres such as "Music" that count as no genre), the download of lyrics (off by default, because
 * it sends the titles of the library to an online service) and whether Subsonic apps may download
 * the original files. Pictures have fixed names and no settings.
 * Saving sends only the changed values, so settings changed elsewhere since the page was loaded
 * stay as they are.
 */
const { t } = useI18n()
const format = useFormat()
const store = useLibrarySettingsStore()

const interval = ref('')
const fileWatcher = ref(true)
const audio = ref('')
const video = ref('')
const images = ref('')
const placeholderGenres = ref('')
const downloadLyrics = ref(false)
const subsonicDownloads = ref(false)
const saving = ref(false)
const saved = ref(false)
const failed = ref(false)
const errors = ref<Partial<Record<Field, string>>>({})
/** Locked until the settings are loaded, so a loaded value never replaces what was typed. */
const locked = useSettingsLock(saving, () => !!store.settings)

const fields: Record<string, Field> = {
    scanIntervalMinutes: 'interval',
    audioExtensions: 'audio',
    videoExtensions: 'video',
    imageExtensions: 'images',
    placeholderGenres: 'placeholderGenres',
}

const extensionKeys = {
    invalid_format: 'adminLibrary.errors.extensionFormat',
    duplicate: 'adminLibrary.errors.extensionDuplicate',
    required: 'adminLibrary.errors.extensionsRequired',
} as const

/** Texts of the form for single codes; all other codes get the general validation messages. */
const messageKeys: Record<Field, ValidationMessageOptions['keys']> = {
    interval: { out_of_range: 'adminLibrary.errors.interval' },
    audio: extensionKeys,
    video: extensionKeys,
    images: extensionKeys,
    placeholderGenres: { max_length: 'adminLibrary.errors.placeholderGenreLength' },
}

function show(settings: LibrarySettings | null): void {
    if (!settings) {
        return
    }

    interval.value = String(settings.scanIntervalMinutes ?? 360)
    fileWatcher.value = settings.fileWatcherEnabled ?? true
    audio.value = formatList(settings.audioExtensions)
    video.value = formatList(settings.videoExtensions)
    images.value = formatList(settings.imageExtensions)
    placeholderGenres.value = formatList(settings.placeholderGenres)
    downloadLyrics.value = settings.downloadLyrics ?? false
    subsonicDownloads.value = settings.subsonicDownloads ?? false
}

const intervalSelectOptions = computed<SelectOption[]>(() => {
    const options = intervalOptions.map((option) => ({
        value: String(option.minutes),
        label: t(option.labelKey),
    }))
    if (interval.value && !options.some((option) => option.value === interval.value)) {
        options.push({
            value: interval.value,
            label: t(customIntervalKey, { minutes: interval.value }),
        })
    }

    return options
})

async function save(): Promise<void> {
    if (saving.value) {
        return
    }

    saving.value = true
    saved.value = false
    failed.value = false
    errors.value = {}
    try {
        // Only the changed values: an unchanged field must not put back a value that was changed
        // elsewhere since the form was loaded. The answer shows all settings of the server again.
        const result = await store.update(
            changedSettings(store.settings, {
                scanIntervalMinutes: Number(interval.value),
                fileWatcherEnabled: fileWatcher.value,
                audioExtensions: parseList(audio.value),
                videoExtensions: parseList(video.value),
                imageExtensions: parseList(images.value),
                placeholderGenres: parseList(placeholderGenres.value),
                downloadLyrics: downloadLyrics.value,
                subsonicDownloads: subsonicDownloads.value,
            }),
        )
        show(result)
        saved.value = true
    } catch (error) {
        const messages = validationMessagesByField(
            validationErrorsOf(error),
            fields,
            (key, parameters) => t(key, parameters),
            (field) => ({ keys: messageKeys[field], formatLimit: format.number }),
        )
        if (problemCodeOf(error) === 'request.invalid' && Object.keys(messages).length > 0) {
            errors.value = messages
        } else {
            failed.value = true
        }
    } finally {
        saving.value = false
    }
}

watch(() => store.settings, show)

onMounted(async () => {
    if (!store.settings) {
        await store.load()
    }

    show(store.settings)
})
</script>

<template>
    <template v-if="store.status === 'error' && !store.settings">
        <BaseAlert tone="error" :message="t('adminLibrary.settingsLoadError')" />
        <div data-part="view-actions">
            <BaseButton data-item="retry" :label="t('library.retry')" @click="store.load()" />
        </div>
    </template>
    <form
        v-else
        data-part="form"
        :aria-busy="store.status === 'loading' && !store.settings ? 'true' : undefined"
        @submit.prevent="save"
    >
        <BaseSelect
            v-model="interval"
            :label="t('adminLibrary.interval')"
            :options="intervalSelectOptions"
            :hint="t('adminLibrary.intervalHint')"
            :error="errors.interval"
            :disabled="locked"
        />
        <BaseCheckbox
            v-model="fileWatcher"
            :label="t('adminLibrary.fileWatcher')"
            :hint="t('adminLibrary.fileWatcherHint')"
            :disabled="locked"
        />
        <BaseTextField
            v-model="audio"
            :label="t('adminLibrary.audioExtensions')"
            :hint="t('adminLibrary.listHint')"
            :error="errors.audio"
            :disabled="locked"
        />
        <BaseTextField
            v-model="video"
            :label="t('adminLibrary.videoExtensions')"
            :hint="t('adminLibrary.listHint')"
            :error="errors.video"
            :disabled="locked"
        />
        <BaseTextField
            v-model="images"
            :label="t('adminLibrary.imageExtensions')"
            :hint="t('adminLibrary.listHint')"
            :error="errors.images"
            :disabled="locked"
        />
        <BaseTextField
            v-model="placeholderGenres"
            data-field="placeholder-genres"
            :label="t('adminLibrary.placeholderGenres')"
            :hint="t('adminLibrary.placeholderGenresHint')"
            :error="errors.placeholderGenres"
            :disabled="locked"
        />
        <BaseCheckbox
            v-model="downloadLyrics"
            data-field="download-lyrics"
            :label="t('adminLibrary.downloadLyrics')"
            :hint="t('adminLibrary.downloadLyricsHint')"
            :disabled="locked"
        />
        <BaseCheckbox
            v-model="subsonicDownloads"
            data-field="subsonic-downloads"
            :label="t('adminLibrary.subsonicDownloads')"
            :hint="t('adminLibrary.subsonicDownloadsHint')"
            :disabled="locked"
        />
        <BaseAlert v-if="saved" tone="success" :message="t('adminLibrary.saved')" />
        <BaseAlert v-if="failed" tone="error" :message="t('adminLibrary.saveError')" />
        <div data-part="view-actions">
            <BaseButton
                type="submit"
                variant="primary"
                :label="t('adminLibrary.save')"
                :disabled="locked"
            />
        </div>
    </form>
</template>
