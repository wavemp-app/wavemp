<script setup lang="ts">
import { computed, onMounted, ref, useId } from 'vue'
import { useI18n } from 'vue-i18n'
import { useRouter } from 'vue-router'
import { type User } from '@/api/generated/schema'
import { problemCodeOf } from '@/api/problems'
import AdminApiKeys from '@/components/admin/AdminApiKeys.vue'
import AdminNav from '@/components/admin/AdminNav.vue'
import UserDeleteDialog from '@/components/admin/UserDeleteDialog.vue'
import UserEditDialog from '@/components/admin/UserEditDialog.vue'
import UserList, { type UserListItem } from '@/components/admin/UserList.vue'
import UserPinResetDialog from '@/components/admin/UserPinResetDialog.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import AvatarDialog from '@/components/profiles/AvatarDialog.vue'
import type { AvatarTarget } from '@/profiles/avatarApi'
import { useSessionStore } from '@/stores/session'
import { useUsersStore } from '@/stores/users'

/**
 * Admin page: create, edit and delete profiles, change their avatars and remove their PINs, and
 * see and revoke the personal API keys of all profiles.
 */
const { t } = useI18n()
const router = useRouter()
const session = useSessionStore()
const usersStore = useUsersStore()

const editOpen = ref(false)
const editing = ref<UserListItem | null>(null)
const deleteOpen = ref(false)
const deleting = ref<UserListItem | null>(null)
const deleteBusy = ref(false)
const resetPinOpen = ref(false)
const resettingPin = ref<UserListItem | null>(null)
const resetPinBusy = ref(false)
const avatarOpen = ref(false)
const avatarUser = ref<UserListItem | null>(null)
const avatarTarget = computed<AvatarTarget>(() => ({
    kind: 'user',
    id: avatarUser.value?.id ?? '',
}))
const message = ref<string | null>(null)
const notice = ref<string | null>(null)
const apiKeysTitleId = useId()

function toItem(user: User): UserListItem | null {
    if (!user.id || !user.name || !user.initials || !user.color) {
        return null
    }

    return {
        id: user.id,
        name: user.name,
        initials: user.initials,
        color: user.color,
        isAdmin: user.role === 'Admin',
        isBuiltIn: !!user.isBuiltIn,
        canImportFiles: !!user.canImportFiles,
        hasPin: !!user.hasPin,
        createdAt: user.createdAt ?? null,
        avatarVersion: user.avatar?.version ?? null,
        avatarPresetId: (user.avatar?.version && user.avatar.presetId) || null,
    }
}

const items = computed(() => usersStore.users.map(toItem).filter((item) => item !== null))

function openCreate(): void {
    message.value = null
    notice.value = null
    editing.value = null
    editOpen.value = true
}

function openEdit(user: UserListItem): void {
    message.value = null
    notice.value = null
    editing.value = user
    editOpen.value = true
}

function openResetPin(user: UserListItem): void {
    message.value = null
    notice.value = null
    resettingPin.value = user
    resetPinOpen.value = true
}

function openAvatar(user: UserListItem): void {
    message.value = null
    notice.value = null
    avatarUser.value = user
    avatarOpen.value = true
}

async function onAvatarSaved(): Promise<void> {
    await usersStore.load()
    if (avatarUser.value?.id === session.profile?.id) {
        await session.refresh()
    }
}

function openDelete(user: UserListItem): void {
    message.value = null
    notice.value = null
    deleting.value = user
    deleteOpen.value = true
}

async function onSaved(user: User): Promise<void> {
    await usersStore.load()
    // Name, initials, color or role of the own profile changed.
    if (user.id === session.profile?.id) {
        await session.refresh()
        if (!session.isAdmin) {
            await router.replace({ name: 'library' })
        }
    }
}

async function confirmDelete(): Promise<void> {
    const user = deleting.value
    if (!user || deleteBusy.value) {
        return
    }

    deleteBusy.value = true
    try {
        await usersStore.remove(user.id)
        deleteOpen.value = false
        if (user.id === session.profile?.id) {
            // The own profile is gone together with its session.
            await router.replace({ name: 'profiles' })
            session.clear()
            return
        }
    } catch (failure) {
        deleteOpen.value = false
        switch (problemCodeOf(failure)) {
            case 'user.not_found':
                message.value = t('adminUsers.errors.notFound')
                break
            case 'user.built_in_admin':
                message.value = t('adminUsers.builtInNotDeletable')
                break
            default:
                message.value = t('adminUsers.errors.deleteFailed')
        }
    } finally {
        deleteBusy.value = false
    }

    await usersStore.load()
}

async function confirmResetPin(): Promise<void> {
    const user = resettingPin.value
    if (!user || resetPinBusy.value) {
        return
    }

    resetPinBusy.value = true
    try {
        await usersStore.resetPin(user.id)
        resetPinOpen.value = false
        notice.value = t('adminUsers.pinReset', { name: user.name })
        if (user.id === session.profile?.id) {
            await session.refresh()
        }
    } catch (failure) {
        resetPinOpen.value = false
        switch (problemCodeOf(failure)) {
            case 'user.not_found':
                message.value = t('adminUsers.errors.notFound')
                break
            case 'pin.managed_by_environment':
                message.value = t('adminUsers.errors.pinManaged')
                break
            default:
                message.value = t('adminUsers.errors.resetPinFailed')
        }
    } finally {
        resetPinBusy.value = false
    }

    await usersStore.load()
}

onMounted(() => {
    void usersStore.load()
})
</script>

<template>
    <div
        data-part="view"
        data-view="admin-users"
        :aria-busy="usersStore.status === 'loading' ? 'true' : undefined"
    >
        <AdminNav />
        <div data-part="view-actions">
            <BaseButton
                variant="primary"
                icon="add"
                :label="t('adminUsers.add')"
                @click="openCreate"
            />
        </div>
        <template v-if="usersStore.status === 'error'">
            <BaseAlert tone="error" :message="t('adminUsers.loadError')" />
            <div data-part="view-actions">
                <BaseButton
                    data-item="retry"
                    :label="t('library.retry')"
                    @click="usersStore.load()"
                />
            </div>
        </template>
        <BaseAlert v-if="message" tone="error" :message="message" />
        <BaseAlert v-if="notice" tone="success" :message="notice" />
        <UserList
            :users="items"
            @edit="openEdit"
            @delete="openDelete"
            @reset-pin="openResetPin"
            @avatar="openAvatar"
        />
        <section data-part="section" data-item="api-keys" :aria-labelledby="apiKeysTitleId">
            <h2 :id="apiKeysTitleId" data-part="section-title">{{ t('apiKeys.admin.title') }}</h2>
            <p data-part="form-note">{{ t('apiKeys.admin.hint') }}</p>
            <AdminApiKeys />
        </section>
        <UserEditDialog v-model:open="editOpen" :user="editing" @saved="onSaved" />
        <UserDeleteDialog
            v-model:open="deleteOpen"
            :user="deleting"
            :busy="deleteBusy"
            @confirm="confirmDelete"
        />
        <AvatarDialog
            v-model:open="avatarOpen"
            :target="avatarTarget"
            :profile="avatarUser"
            @saved="onAvatarSaved"
        />
        <UserPinResetDialog
            v-model:open="resetPinOpen"
            :user="resettingPin"
            :busy="resetPinBusy"
            @confirm="confirmResetPin"
        />
    </div>
</template>
