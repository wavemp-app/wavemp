import { describe, expect, it } from 'vitest'
import {
    imageFileNameOf,
    imageInputOf,
    imageTypeOf,
    imageUrlOf,
    imageUrlOfHtml,
    type ImageTransfer,
} from '../imageSource'

function transfer(files: File[], data: Record<string, string>): ImageTransfer {
    return { files, getData: (format) => data[format] ?? '' }
}

describe('imageUrlOf', () => {
    it('takes http and https addresses, the first line of a URI list', () => {
        expect(imageUrlOf(' https://example.org/a.png ')).toBe('https://example.org/a.png')
        expect(imageUrlOf('# dragged\r\nhttp://192.168.1.20/cover.jpg\r\nhttp://b.test/')).toBe(
            'http://192.168.1.20/cover.jpg',
        )
    })

    it.each([
        '',
        'just text',
        'ftp://example.org/a.png',
        'file:///etc/passwd',
        'javascript:alert(1)',
        'data:image/png;base64,AAAA',
        `https://example.org/${'a'.repeat(2048)}`,
    ])('refuses %s', (text) => {
        expect(imageUrlOf(text)).toBeNull()
    })
})

describe('imageUrlOfHtml', () => {
    it('takes the address of the first picture of dragged HTML', () => {
        expect(
            imageUrlOfHtml(
                '<meta charset="utf-8"><img alt="x" src="https://a.test/p.webp?w=1&amp;h=2">',
            ),
        ).toBe('https://a.test/p.webp?w=1&h=2')
        expect(imageUrlOfHtml("<IMG SRC='http://a.test/q.jpg'>")).toBe('http://a.test/q.jpg')
        expect(imageUrlOfHtml('<p>no picture</p>')).toBeNull()
    })
})

describe('imageInputOf', () => {
    const file = new File(['x'], 'cover.png', { type: 'image/png' })

    it('prefers a file', () => {
        expect(imageInputOf(transfer([file], { 'text/uri-list': 'https://a.test/' }))).toEqual({
            kind: 'file',
            file,
        })
    })

    it('takes the address of a picture dragged from another tab', () => {
        expect(
            imageInputOf(
                transfer([], {
                    'text/uri-list': 'https://a.test/picture.jpg',
                    'text/html': '<img src="https://b.test/other.jpg">',
                }),
            ),
        ).toEqual({ kind: 'url', url: 'https://a.test/picture.jpg' })
        expect(
            imageInputOf(transfer([], { 'text/html': '<img src="https://b.test/other.jpg">' })),
        ).toEqual({ kind: 'url', url: 'https://b.test/other.jpg' })
        expect(imageInputOf(transfer([], { 'text/plain': 'https://c.test/x.png' }))).toEqual({
            kind: 'url',
            url: 'https://c.test/x.png',
        })
    })

    it('finds nothing in other content', () => {
        expect(imageInputOf(transfer([], { 'text/plain': 'hello' }))).toBeNull()
        expect(imageInputOf(null)).toBeNull()
    })
})

describe('imageTypeOf', () => {
    it('recognizes JPEG, PNG and WebP by their first bytes', () => {
        expect(imageTypeOf(new Uint8Array([0xff, 0xd8, 0xff, 0xe0]))).toBe('image/jpeg')
        expect(imageTypeOf(new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]))).toBe(
            'image/png',
        )
        const webp = new TextEncoder().encode('RIFF\0\0\0\0WEBPVP8 ')
        expect(imageTypeOf(webp)).toBe('image/webp')
    })

    it('refuses anything else', () => {
        expect(imageTypeOf(new TextEncoder().encode('<html>'))).toBeNull()
        expect(imageTypeOf(new TextEncoder().encode('GIF89a'))).toBeNull()
        expect(imageTypeOf(new Uint8Array())).toBeNull()
    })
})

describe('imageFileNameOf', () => {
    it('names the picture after its address with the extension of its format', () => {
        expect(imageFileNameOf('https://a.test/covers/Reise%20Reise.webp?x=1', 'image/jpeg')).toBe(
            'Reise Reise.jpg',
        )
        expect(imageFileNameOf('https://a.test/', 'image/png')).toBe('picture.png')
        expect(imageFileNameOf('https://a.test/%E0%A4%A.png', 'image/webp')).toBe('picture.webp')
    })
})
