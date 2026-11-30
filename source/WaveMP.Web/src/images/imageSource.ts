// Where a new picture comes from: a chosen or dropped file, pasted picture data, or an address
// (dropped from another tab, pasted or typed). Files are used as they are; an address is loaded
// once by the server (see imageDownloadApi), the web app never shows a picture of another site.

/** The picture formats the server accepts for covers, artist pictures and avatars. */
export const acceptedImageTypes = ['image/jpeg', 'image/png', 'image/webp'] as const

export type AcceptedImageType = (typeof acceptedImageTypes)[number]

/** Longest address the server loads a picture from. */
export const maxImageUrlLength = 2048

/** A new picture: a file, or an address the server still has to load. */
export type ImageInput =
    { readonly kind: 'file'; readonly file: File } | { readonly kind: 'url'; readonly url: string }

/** What a drop or a paste carries, as far as WaveMP reads it. */
export interface ImageTransfer {
    readonly files?: ArrayLike<File> | null
    readonly types?: readonly string[] | null
    getData(format: string): string
}

/** The address in a text when it is an http or https URL (the first line of a URI list). */
export function imageUrlOf(text: string | null | undefined): string | null {
    const line = (text ?? '')
        .split(/\r?\n/)
        .map((entry) => entry.trim())
        .find((entry) => entry.length > 0 && !entry.startsWith('#'))
    if (!line || line.length > maxImageUrlLength) {
        return null
    }

    try {
        const url = new URL(line)
        return url.protocol === 'http:' || url.protocol === 'https:' ? url.href : null
    } catch {
        return null
    }
}

/** The address of the first picture in HTML, as browsers put it into a drag from a page. */
export function imageUrlOfHtml(html: string | null | undefined): string | null {
    const match = /<img\b[^>]*?\bsrc\s*=\s*(?:"([^"]*)"|'([^']*)')/i.exec(html ?? '')
    const source = match?.[1] ?? match?.[2]
    return source ? imageUrlOf(source.replaceAll('&amp;', '&')) : null
}

/**
 * The picture of a drop or paste: a file first, then the address of a dragged picture (URI list,
 * the picture in dragged HTML, plain text). Null when it carries neither.
 */
export function imageInputOf(transfer: ImageTransfer | null | undefined): ImageInput | null {
    if (!transfer) {
        return null
    }

    const file = Array.from(transfer.files ?? [])[0]
    if (file) {
        return { kind: 'file', file }
    }

    const url =
        imageUrlOf(transfer.getData('text/uri-list')) ??
        imageUrlOfHtml(transfer.getData('text/html')) ??
        imageUrlOf(transfer.getData('text/plain'))
    return url ? { kind: 'url', url } : null
}

/** The format of picture data by its first bytes, or null for anything else. */
export function imageTypeOf(bytes: Uint8Array): AcceptedImageType | null {
    const starts = (...values: number[]) => values.every((value, index) => bytes[index] === value)
    if (starts(0xff, 0xd8, 0xff)) {
        return 'image/jpeg'
    }

    if (starts(0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a)) {
        return 'image/png'
    }

    const text = (from: number, to: number) => String.fromCharCode(...bytes.subarray(from, to))
    return bytes.length >= 12 && text(0, 4) === 'RIFF' && text(8, 12) === 'WEBP'
        ? 'image/webp'
        : null
}

/** File name of a loaded picture: the last part of its address with the extension of its format. */
export function imageFileNameOf(url: string, type: AcceptedImageType): string {
    const extension = type === 'image/jpeg' ? 'jpg' : type.slice('image/'.length)
    let name = 'picture'
    try {
        const last = new URL(url).pathname
            .split('/')
            .filter((part) => part.length > 0)
            .at(-1)
        const stem = last ? decodeURIComponent(last).replace(/\.[^.]*$/, '') : ''
        name =
            stem
                .replace(/[^\p{L}\p{N} _-]/gu, '')
                .trim()
                .slice(0, 80) || name
    } catch {
        // A name is only a convenience; the picture keeps the default name.
    }

    return `${name}.${extension}`
}
