// Presentation of the clean-up of the library: the message keys and the data-item tokens of its
// categories and of the ways their files go. Which categories exist, what they hold and which are
// selected at first all come from the server.

import type { LibraryCleanupCategory, LibraryCleanupRemoval } from '@/api/generated/schema'

interface CleanupCategoryPresentation {
    /** data-item of the category. */
    readonly token: string
    /** Name of the category. */
    readonly labelKey: string
    /** What the category holds. */
    readonly hintKey: string
}

const categoryKeys: Record<LibraryCleanupCategory, string> = {
    UnusedPictures: 'unusedPictures',
    UnusedLyrics: 'unusedLyrics',
    ReplacedPictureCopies: 'replacedPictureCopies',
    ReplacedLyricsCopies: 'replacedLyricsCopies',
    OnlineCoversWithoutOwner: 'onlineCoversWithoutOwner',
    EmptyFolders: 'emptyFolders',
    Leftovers: 'leftovers',
    Cache: 'cache',
    UnknownFiles: 'unknownFiles',
}

/** Label, help text and token of a category; a category of a newer server gets a general text. */
export function cleanupCategoryPresentation(
    category: LibraryCleanupCategory | string,
): CleanupCategoryPresentation {
    const key = (categoryKeys as Record<string, string | undefined>)[category] ?? 'other'
    return {
        token: key.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`),
        labelKey: `libraryCleanup.categories.${key}.label`,
        hintKey: `libraryCleanup.categories.${key}.hint`,
    }
}

interface CleanupRemovalPresentation {
    /** data-state token of the badge. */
    readonly token: string
    readonly labelKey: string
}

const removals: Record<LibraryCleanupRemoval, CleanupRemovalPresentation> = {
    Trash: { token: 'trash', labelKey: 'libraryCleanup.removals.trash' },
    Delete: { token: 'delete', labelKey: 'libraryCleanup.removals.delete' },
    Clear: { token: 'clear', labelKey: 'libraryCleanup.removals.clear' },
}

/** Label and token of how a file goes: into the trash, deleted, or with the cache. */
export function cleanupRemovalPresentation(
    removal: LibraryCleanupRemoval | string,
): CleanupRemovalPresentation {
    return (
        (removals as Record<string, CleanupRemovalPresentation | undefined>)[removal] ?? {
            token: 'other',
            labelKey: 'libraryCleanup.removals.other',
        }
    )
}
