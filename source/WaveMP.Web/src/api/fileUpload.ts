// Requests whose body is a file instead of JSON (pictures, videos, playlists, theme packages).
// The API client serializes every body as JSON unless the request names its own serializer; these
// helpers return the options of such a request, so no upload of the web app can forget them.

/** The text parts of a multipart/form-data body. */
export type FormFields = Readonly<Record<string, string | undefined>>

function asIs<T>(body: T): T {
    return body
}

/**
 * Options of a request whose body is the file itself with its content type, e.g.
 * apiClient.PUT(path, { params, ...fileBody(bytes, 'image/png') }).
 */
export function fileBody(
    file: ArrayBuffer | Blob,
    contentType: string,
): { body: Blob; bodySerializer: (body: Blob) => Blob; headers: Record<string, string> } {
    return {
        body: file instanceof Blob ? file : new Blob([file], { type: contentType }),
        bodySerializer: asIs,
        headers: { 'Content-Type': contentType },
    }
}

/** Options of a multipart/form-data request with the form; the body is only its type. */
function multipart(fill: (form: FormData) => void): {
    body: Record<string, never>
    bodySerializer: () => FormData
} {
    return {
        body: {},
        bodySerializer: () => {
            const form = new FormData()
            fill(form)
            return form
        },
    }
}

/**
 * Options of a multipart/form-data request with the file as part "file". The browser sets the
 * content type with the boundary; the file part keeps the type of the blob.
 */
export function multipartFile(file: Blob, fileName: string): ReturnType<typeof multipart> {
    return multipart((form) => form.append('file', file, fileName))
}

/** Options of a multipart/form-data request with text parts only, e.g. { presetId }. */
export function multipartFields(fields: FormFields): ReturnType<typeof multipart> {
    return multipart((form) => {
        for (const [name, value] of Object.entries(fields)) {
            if (value !== undefined) {
                form.append(name, value)
            }
        }
    })
}
