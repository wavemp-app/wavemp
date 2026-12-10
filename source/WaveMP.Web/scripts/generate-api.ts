// Generates the types of the API from the OpenAPI document of the service with openapi-typescript:
// source/WaveMP.Service/openapi.json -> src/api/generated/schema.ts. Building WaveMP.Service
// writes the document; the web app calls the API through openapi-fetch with these types
// (src/api/client.ts), so every request and answer is checked against the contract when the app
// is type-checked. The generated file is never edited by hand.
//
// Usage: npm run generate:api        writes the file
//        npm run generate:api:check  fails if the file differs from the document (CI)
//
// Next to the types of paths and operations, the file exports every schema under its own name
// (e.g. Track) and the values of every enum as an array (e.g. problemCodeValues). Binary content
// (pictures, videos, backups) is typed as Blob, the type the browser sends and receives.

import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import { fileURLToPath } from 'node:url'
import openapiTS, { COMMENT_HEADER, astToString } from 'openapi-typescript'
import ts from 'typescript'

const document = new URL('../../WaveMP.Service/openapi.json', import.meta.url)
const output = fileURLToPath(new URL('../src/api/generated/schema.ts', import.meta.url))
const check = process.argv.includes('--check')

/** The generated module: the header of openapi-typescript and the types of the document. */
export async function generateApiTypes(source: URL): Promise<string> {
    const nodes = await openapiTS(source, {
        rootTypes: true,
        rootTypesNoSchemaPrefix: true,
        enumValues: true,
        silent: true,
        transform(schema) {
            return schema.format === 'binary'
                ? ts.factory.createTypeReferenceNode(ts.factory.createIdentifier('Blob'))
                : undefined
        },
    })
    return COMMENT_HEADER + astToString(nodes)
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
    const generated = await generateApiTypes(document)
    const current = existsSync(output) ? readFileSync(output, 'utf8') : null

    if (check) {
        if (current !== generated) {
            console.error(
                'src/api/generated/schema.ts does not match openapi.json; run npm run generate:api.',
            )
            process.exit(1)
        }

        console.log('src/api/generated/schema.ts matches openapi.json.')
    } else {
        mkdirSync(path.dirname(output), { recursive: true })
        writeFileSync(output, generated)
        console.log(`Generated ${path.relative(process.cwd(), output)}`)
    }
}
