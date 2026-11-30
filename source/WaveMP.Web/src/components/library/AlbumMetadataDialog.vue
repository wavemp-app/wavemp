<script setup lang="ts">
import { computed, ref } from 'vue'
import { useI18n } from 'vue-i18n'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import BackButton from './BackButton.vue'
import CoverRuleFields from './CoverRuleFields.vue'
import CoverSourceFields from './CoverSourceFields.vue'

/**
 * Editor of an album for admins in a dialog: a new cover (see CoverSourceFields) and the exceptions
 * of the album from the cover rules of the library settings (see CoverRuleFields), that is what the
 * album shows without a cover of its own and the rule of its songs. Saving writes what changed and
 * closes the dialog, also if nothing changed, but stays open when a new cover had to be kept in the
 * data folder, which it then shows.
 */
const props = defineProps<{
    albumId: string
}>()

const emit = defineEmits<{
    saved: []
}>()

const open = defineModel<boolean>('open', { default: false })

const { t } = useI18n()
const coverSource = ref<InstanceType<typeof CoverSourceFields> | null>(null)
const coverRule = ref<InstanceType<typeof CoverRuleFields> | null>(null)
const finishing = ref(false)

const canSave = computed(
    () =>
        !finishing.value &&
        !coverRule.value?.saving &&
        !coverSource.value?.busy &&
        (coverRule.value?.state === 'ready' || !!coverSource.value?.pending),
)

async function submit(): Promise<void> {
    if (finishing.value || !coverRule.value) {
        return
    }

    finishing.value = true
    try {
        // The cover last: a new cover reloads the previews of the cover rule, which then cannot be saved.
        const changed = coverRule.value.dirty
        if (!(await coverRule.value.save())) {
            return
        }

        if (changed) {
            emit('saved')
        }

        const coverSet = (await coverSource.value?.save()) ?? 'none'
        if (coverSet === 'none' || coverSet === 'media-folder') {
            open.value = false
        }
    } finally {
        finishing.value = false
    }
}
</script>

<template>
    <BaseDialog v-model:open="open" :title="t('albumMetadata.title')">
        <template #header-start>
            <BackButton variant="icon" :history="false" @close="open = false" />
        </template>
        <CoverSourceFields
            ref="coverSource"
            owner="album"
            :id="props.albumId"
            :active="open"
            @saved="emit('saved')"
        />
        <CoverRuleFields ref="coverRule" owner="album" :id="props.albumId" :active="open" />
        <template #footer>
            <BaseButton :label="t('actions.cancel')" @click="open = false" />
            <BaseButton
                variant="primary"
                :label="t('albumMetadata.save')"
                :disabled="!canSave"
                @click="submit"
            />
        </template>
    </BaseDialog>
</template>
