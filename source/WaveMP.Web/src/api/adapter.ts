import {
    ParseNodeFactoryRegistry,
    type AuthenticationProvider,
    type BackingStoreFactory,
    type ParseNodeFactory,
} from '@microsoft/kiota-abstractions'
import { DefaultRequestAdapter } from '@microsoft/kiota-bundle'
import type { HttpClient } from '@microsoft/kiota-http-fetchlibrary'
import { NullKeepingJsonParseNodeFactory } from './json'

type ParseNodeFactoryType = new (backingStoreFactory: BackingStoreFactory) => ParseNodeFactory

/**
 * Deserializers of the request adapter. Both the adapter and the generated client register the
 * JSON deserializer of Kiota when they are created; this registry puts the one that keeps null
 * objects null (see json.ts) in its place every time.
 */
export class NullKeepingParseNodeFactoryRegistry extends ParseNodeFactoryRegistry {
    override registerDefaultDeserializer(
        type: ParseNodeFactoryType,
        backingStoreFactory: BackingStoreFactory,
    ): void {
        const json = new NullKeepingJsonParseNodeFactory(backingStoreFactory)
        const registered = new type(backingStoreFactory)
        this.contentTypeAssociatedFactories.set(
            registered.getValidContentType(),
            registered.getValidContentType() === json.getValidContentType() ? json : registered,
        )
    }
}

/**
 * The request adapter of the generated client: the default one of Kiota with the JSON, text, form
 * and multipart serializers, whose JSON deserializer keeps null objects of the API null. Every
 * place that reads models of the API goes through it.
 */
export function createRequestAdapter(
    authenticationProvider: AuthenticationProvider,
    httpClient?: HttpClient,
): DefaultRequestAdapter {
    return new DefaultRequestAdapter(
        authenticationProvider,
        new NullKeepingParseNodeFactoryRegistry(),
        undefined,
        httpClient,
    )
}
