import { defineStore } from 'pinia'
import { ref } from 'vue'
import { apiClient } from '@/api/client'
import { type CreateUser, type UpdateUser, type User } from '@/api/generated/schema'
import { fetchAllPages } from '@/api/paging'

export type UsersStatus = 'idle' | 'loading' | 'ready' | 'error'

/** Profiles for the admin page. Changes pass errors on to the page, which shows them. */
export const useUsersStore = defineStore('users', () => {
    const users = ref<User[]>([])
    const status = ref<UsersStatus>('idle')

    async function load(): Promise<void> {
        status.value = 'loading'
        try {
            users.value = await fetchAllPages(async (offset, limit) => {
                const { data } = await apiClient.GET('/api/v1/users', {
                    params: { query: { offset, limit, sort: 'Name' } },
                })
                return data
            })
            status.value = 'ready'
        } catch {
            status.value = 'error'
        }
    }

    async function create(input: CreateUser): Promise<User | undefined> {
        return (await apiClient.POST('/api/v1/users', { body: input })).data
    }

    async function update(id: string, input: UpdateUser): Promise<User | undefined> {
        return (
            await apiClient.PATCH('/api/v1/users/{id}', { params: { path: { id } }, body: input })
        ).data
    }

    async function remove(id: string): Promise<void> {
        await apiClient.DELETE('/api/v1/users/{id}', { params: { path: { id } } })
    }

    /** Removes the PIN of a profile and ends a lockout after wrong PINs. */
    async function resetPin(id: string): Promise<void> {
        await apiClient.DELETE('/api/v1/users/{id}/pin', { params: { path: { id } } })
    }

    return { users, status, load, create, update, remove, resetPin }
})
