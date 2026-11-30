<script setup lang="ts">
import { ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseTextField from '@/components/base/BaseTextField.vue'
import { maxImageUrlLength } from '@/images/imageSource'

/**
 * The address of a picture to load (image-url): the field image-url and the button load-image,
 * also Enter in the field. Calls load with the address; it is cleared once the picture is there.
 */
const props = withDefaults(
    defineProps<{
        /** Loads the picture of the address; resolves to whether it was loaded. */
        load: (url: string) => Promise<boolean>
        disabled?: boolean
    }>(),
    { disabled: false },
)

const { t } = useI18n()
const url = ref('')

async function submit(): Promise<void> {
    const address = url.value.trim()
    if (!props.disabled && address && (await props.load(address))) {
        url.value = ''
    }
}

/** Clears the address, e.g. when the dialog opens again. */
function reset(): void {
    url.value = ''
}

defineExpose({ reset })
</script>

<template>
    <div data-part="image-url" @keydown.enter.prevent="submit">
        <BaseTextField
            v-model="url"
            data-item="image-url"
            type="url"
            autocomplete="off"
            :label="t('images.source.url')"
            :placeholder="t('images.source.urlPlaceholder')"
            :maxlength="maxImageUrlLength"
            :disabled="disabled"
        />
        <BaseButton
            data-item="load-image"
            icon="load-image"
            :label="t('images.source.load')"
            :disabled="disabled || !url.trim()"
            @click="submit"
        />
    </div>
</template>
