<script setup lang="ts">
import { onMounted, ref } from 'vue'
import type { LibraryCleanupCategory, LibraryCleanupFile } from '@/api/generated/schema'
import { listLibraryCleanupFiles } from '@/admin/libraryCleanupApi'
import LibraryCleanupFileList from '@/components/admin/LibraryCleanupFileList.vue'

/** Loads the files of a category of the clean-up page by page as the server lists them. */
const props = defineProps<{
    category: LibraryCleanupCategory
}>()

const pageSize = 50

const files = ref<LibraryCleanupFile[]>([])
const total = ref(0)
const status = ref<'loading' | 'ready' | 'error'>('loading')

async function load(): Promise<void> {
    status.value = 'loading'
    try {
        const page = await listLibraryCleanupFiles(props.category, files.value.length, pageSize)
        if (!page) {
            status.value = 'error'
            return
        }

        files.value = [...files.value, ...page.items]
        total.value = page.total
        status.value = 'ready'
    } catch {
        status.value = 'error'
    }
}

onMounted(load)
</script>

<template>
    <LibraryCleanupFileList
        :files="files"
        :total="total"
        :status="status"
        @more="load"
        @retry="load"
    />
</template>
