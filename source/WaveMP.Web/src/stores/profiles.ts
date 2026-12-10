import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import type { Profile } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'

export type ProfilesStatus = 'idle' | 'loading' | 'ready' | 'error'

/** Profiles for the profile selection; available without a session. */
export const useProfilesStore = defineStore('profiles', () => {
    const profiles = ref<Profile[]>([])
    const status = ref<ProfilesStatus>('idle')

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            profiles.value = await fetchAllPages(async (offset, limit) => {
                const { data } = await apiClient.GET('/api/v1/profiles', {
                    params: { query: { offset, limit } },
                })
                return data
            })
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    return { profiles, status, load }
})
