<script setup lang="ts">
import { computed, ref, watch } from 'vue'
import { useI18n } from 'vue-i18n'
import type {
    LibraryCleanup,
    LibraryCleanupCategory,
    LibraryCleanupResult,
} from '@/api/generated/schema'
import { getLibraryCleanup, removeLibraryCleanupFiles } from '@/admin/libraryCleanupApi'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseDialog from '@/components/base/BaseDialog.vue'
import LibraryCleanupCategories from '@/components/admin/LibraryCleanupCategories.vue'
import LibraryCleanupResults from '@/components/admin/LibraryCleanupResults.vue'
import LibraryCleanupSummary from '@/components/admin/LibraryCleanupSummary.vue'

/**
 * The clean-up of the library in three steps: every category of files without a link to the
 * library with the number and size of its files, each selectable and expandable to its files;
 * then the selected categories once more before anything is removed; then what was removed. The
 * server finds the files, counts them and decides which categories are selected at first.
 */
const emit = defineEmits<{
    /** Files were removed. */
    removed: [result: LibraryCleanupResult]
}>()

const open = defineModel<boolean>('open', { default: false })

type Step = 'loading' | 'select' | 'confirm' | 'removing' | 'result' | 'error'

const { t } = useI18n()

const step = ref<Step>('loading')
const overview = ref<LibraryCleanup | null>(null)
const selected = ref<LibraryCleanupCategory[]>([])
const expanded = ref<LibraryCleanupCategory[]>([])
const result = ref<LibraryCleanupResult | null>(null)
const error = ref<string | null>(null)
let generation = 0

async function load(): Promise<void> {
    const current = ++generation
    step.value = 'loading'
    error.value = null
    overview.value = null
    result.value = null
    expanded.value = []
    try {
        const answer = await getLibraryCleanup()
        if (current !== generation) {
            return
        }

        if (!answer) {
            step.value = 'error'
            return
        }

        overview.value = answer
        selected.value = answer.categories
            .filter((category) => category.isPreselected && category.fileCount > 0)
            .map((category) => category.category)
        step.value = 'select'
    } catch {
        if (current === generation) {
            step.value = 'error'
        }
    }
}

watch(
    open,
    (isOpen) => {
        if (isOpen) {
            void load()
        } else {
            generation++
        }
    },
    { immediate: true },
)

/** The selected categories in the order of the server. */
const chosen = computed(() =>
    (overview.value?.categories ?? []).filter((category) =>
        selected.value.includes(category.category),
    ),
)

function select(category: LibraryCleanupCategory, value: boolean): void {
    const others = selected.value.filter((entry) => entry !== category)
    selected.value = value ? [...others, category] : others
}

function toggle(category: LibraryCleanupCategory): void {
    expanded.value = expanded.value.includes(category)
        ? expanded.value.filter((entry) => entry !== category)
        : [...expanded.value, category]
}

async function remove(): Promise<void> {
    if (step.value !== 'confirm' || chosen.value.length === 0) {
        return
    }

    step.value = 'removing'
    error.value = null
    const outcome = await removeLibraryCleanupFiles(
        chosen.value.map((category) => category.category),
    )
    if (outcome.status === 'done') {
        result.value = outcome.result
        step.value = 'result'
        emit('removed', outcome.result)
        return
    }

    error.value = t(
        outcome.status === 'busy' ? 'libraryCleanup.busy' : 'libraryCleanup.removeError',
    )
    step.value = 'confirm'
}

const dialogTitle = computed(() =>
    t(step.value === 'result' ? 'libraryCleanup.resultTitle' : 'libraryCleanup.title'),
)
</script>

<template>
    <BaseDialog
        v-model:open="open"
        data-item="library-cleanup"
        :data-state="step"
        :title="dialogTitle"
    >
        <p v-if="step === 'loading'" data-part="cleanup-status" aria-live="polite">
            {{ t('libraryCleanup.loading') }}
        </p>
        <BaseAlert
            v-else-if="step === 'error'"
            tone="error"
            :message="t('libraryCleanup.loadError')"
        />
        <LibraryCleanupCategories
            v-else-if="step === 'select' && overview"
            :overview="overview"
            :selected="selected"
            :expanded="expanded"
            @select="select"
            @toggle="toggle"
        />
        <template v-else-if="step === 'confirm' || step === 'removing'">
            <BaseAlert v-if="error" tone="error" :message="error" />
            <LibraryCleanupSummary :categories="chosen" />
        </template>
        <LibraryCleanupResults v-else-if="step === 'result' && result" :result="result" />
        <template #footer>
            <template v-if="step === 'select'">
                <BaseButton :label="t('actions.cancel')" @click="open = false" />
                <BaseButton
                    variant="primary"
                    data-item="continue-cleanup"
                    :label="t('libraryCleanup.continue')"
                    :disabled="chosen.length === 0"
                    @click="step = 'confirm'"
                />
            </template>
            <template v-else-if="step === 'confirm' || step === 'removing'">
                <BaseButton
                    data-item="back-cleanup"
                    :label="t('libraryCleanup.back')"
                    :disabled="step === 'removing'"
                    @click="step = 'select'"
                />
                <BaseButton
                    variant="primary"
                    data-item="confirm-cleanup"
                    icon="delete"
                    :label="t('libraryCleanup.remove')"
                    :disabled="step === 'removing' || chosen.length === 0"
                    @click="remove"
                />
            </template>
            <template v-else-if="step === 'error'">
                <BaseButton :label="t('actions.cancel')" @click="open = false" />
                <BaseButton data-item="retry-cleanup" :label="t('library.retry')" @click="load" />
            </template>
            <BaseButton
                v-else-if="step === 'result'"
                variant="primary"
                data-item="close-cleanup"
                :label="t('dialog.close')"
                @click="open = false"
            />
        </template>
    </BaseDialog>
</template>
