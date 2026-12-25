<script setup lang="ts">
import { computed, onMounted, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import type { ServiceKey } from '@/api/generated/schema'
import AdminNav from '@/components/admin/AdminNav.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import ServiceKeyItem from '@/components/services/ServiceKeyItem.vue'
import { lastFmCallbackRoute } from '@/scrobbling/presentation'
import { externalServices } from '@/serviceKeys/presentation'
import { getServiceKeys } from '@/serviceKeys/serviceKeyApi'
import { youTubeCallbackRoute } from '@/youtube/presentation'

/**
 * Admin page of the keys of the server for external services: one entry per service with what it
 * enables, its state, a guide and the fields to save, test and remove its keys. The values of the
 * keys never come back from the server.
 */
const { t } = useI18n()
const router = useRouter()

const status = ref<'loading' | 'ready' | 'error'>('loading')
const keys = ref<ServiceKey[]>([])
const titleId = useId()

/** The addresses Last.fm and Google send a profile back to after it allowed WaveMP. */
const values = computed(() => ({
    'last-fm-callback': new URL(
        router.resolve({ name: lastFmCallbackRoute }).href,
        window.location.origin,
    ).toString(),
    'youtube-redirect': new URL(
        router.resolve({ name: youTubeCallbackRoute }).href,
        window.location.origin,
    ).toString(),
}))

function keyOf(service: string): ServiceKey | undefined {
    return keys.value.find((key) => key.service === service)
}

function replace(key: ServiceKey): void {
    keys.value = keys.value.some((entry) => entry.service === key.service)
        ? keys.value.map((entry) => (entry.service === key.service ? key : entry))
        : [...keys.value, key]
}

async function load(): Promise<void> {
    status.value = keys.value.length > 0 ? 'ready' : 'loading'
    try {
        keys.value = (await getServiceKeys())?.services ?? []
        status.value = 'ready'
    } catch {
        status.value = 'error'
    }
}

onMounted(load)
</script>

<template>
    <div
        data-part="view"
        data-view="admin-services"
        :data-state="status"
        :aria-busy="status === 'loading' || undefined"
    >
        <AdminNav />
        <section data-part="section" data-item="services" :aria-labelledby="titleId">
            <h2 :id="titleId" data-part="section-title">{{ t('services.adminTitle') }}</h2>
            <p data-part="form-note">{{ t('services.adminHint') }}</p>
            <template v-if="status === 'error'">
                <BaseAlert tone="error" :message="t('services.loadError')" />
                <div data-part="view-actions">
                    <BaseButton data-item="retry" :label="t('library.retry')" @click="load" />
                </div>
            </template>
            <ul v-else data-part="service-list" :aria-label="t('services.list')">
                <ServiceKeyItem
                    v-for="service in externalServices"
                    :key="service"
                    :service="service"
                    :service-key="keyOf(service)"
                    :values="values"
                    :disabled="status !== 'ready'"
                    @changed="replace"
                    @removed="load"
                />
            </ul>
        </section>
    </div>
</template>
