import { ref } from 'vue'
import { downloadImage } from '@/images/imageDownloadApi'
import { imageInputOf, imageUrlOf, type ImageInput } from '@/images/imageSource'

export interface ImageSourceOptions {
    /** True while no picture may be taken, e.g. while the picture before is saved. */
    readonly disabled: () => boolean
    /** The playlist whose cover the picture becomes; loading an address needs it for non-admins. */
    readonly playlistId?: () => string | null | undefined
    /** Takes the new picture as a file; the caller checks and saves it like a chosen file. */
    readonly choose: (file: File) => void
}

/** True for elements that take text, where a pasted text belongs into the element. */
function takesText(target: EventTarget | null): boolean {
    return (
        target instanceof HTMLTextAreaElement ||
        (target instanceof HTMLInputElement && target.type !== 'file') ||
        (target instanceof HTMLElement && target.isContentEditable)
    )
}

/**
 * The ways to a new picture besides choosing a file: dropping a file or a picture dragged from
 * another tab (only its address arrives), pasting picture data or an address, and loading a typed
 * address. The server loads an address once; every failure looks the same (failed).
 */
export function useImageSource(options: ImageSourceOptions) {
    const dragging = ref(false)
    const loading = ref(false)
    const failed = ref(false)
    let generation = 0

    async function load(text: string): Promise<boolean> {
        const url = imageUrlOf(text)
        failed.value = false
        if (!url) {
            failed.value = true
            return false
        }

        const current = ++generation
        loading.value = true
        try {
            const file = await downloadImage(url, options.playlistId?.())
            if (current === generation) {
                options.choose(file)
            }

            return true
        } catch {
            if (current === generation) {
                failed.value = true
            }

            return false
        } finally {
            if (current === generation) {
                loading.value = false
            }
        }
    }

    function take(input: ImageInput): void {
        failed.value = false
        if (input.kind === 'file') {
            generation++
            loading.value = false
            options.choose(input.file)
        } else {
            void load(input.url)
        }
    }

    function onDragOver(event: DragEvent): void {
        if (options.disabled() || loading.value) {
            return
        }

        event.preventDefault()
        if (event.dataTransfer) {
            event.dataTransfer.dropEffect = 'copy'
        }

        dragging.value = true
    }

    function onDragLeave(event: DragEvent): void {
        const target = event.currentTarget as Node | null
        if (
            !target ||
            !(event.relatedTarget instanceof Node) ||
            !target.contains(event.relatedTarget)
        ) {
            dragging.value = false
        }
    }

    function onDrop(event: DragEvent): void {
        dragging.value = false
        if (options.disabled() || loading.value) {
            return
        }

        event.preventDefault()
        const input = imageInputOf(event.dataTransfer)
        if (input) {
            take(input)
        } else {
            failed.value = true
        }
    }

    function onPaste(event: ClipboardEvent): void {
        if (options.disabled() || loading.value) {
            return
        }

        const input = imageInputOf(event.clipboardData)
        if (input?.kind === 'file' || (input && !takesText(event.target))) {
            event.preventDefault()
            take(input)
        }
    }

    /** Forgets a failure and an address being loaded, e.g. when the dialog opens again. */
    function reset(): void {
        generation++
        dragging.value = false
        loading.value = false
        failed.value = false
    }

    return { dragging, loading, failed, load, onDragOver, onDragLeave, onDrop, onPaste, reset }
}
