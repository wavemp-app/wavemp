// JSON deserializer of the generated client that keeps null objects null.
//
// The API sends a nullable object without a value as null (e.g. `lastRun` of a job without runs,
// `album` of a song without album). The JSON parse node of Kiota turns such a value into an empty
// object, which a check like `v-if="track.album"` takes for an existing one. This parse node wraps
// the one of Kiota, answers null for a JSON null and hands the same wrapper to every member and
// item, so the rule holds at every depth. Everything else, including primitive values, enums and
// dates, stays with the parse node of Kiota. The generated code is not touched.

import {
    isUntypedNode,
    type BackingStoreFactory,
    type DateOnly,
    type Duration,
    type Guid,
    type Parsable,
    type ParsableFactory,
    type ParseNode,
    type ParseNodeFactory,
    type PrimitiveTypesForDeserializationForCollection,
    type TimeOnly,
} from '@microsoft/kiota-abstractions'
import { JsonParseNode } from '@microsoft/kiota-serialization-json'

const jsonContentType = 'application/json'

function isRecord(value: unknown): value is Record<string, unknown> {
    return typeof value === 'object' && value !== null && !Array.isArray(value)
}

/** A JSON parse node that returns null for an object of the value null instead of `{}`. */
export class NullKeepingJsonParseNode implements ParseNode {
    private readonly inner: JsonParseNode

    constructor(
        private readonly json: unknown,
        private readonly backingStoreFactory?: BackingStoreFactory,
    ) {
        this.inner = new JsonParseNode(json, backingStoreFactory)
    }

    get onBeforeAssignFieldValues(): ((value: Parsable) => void) | undefined {
        return this.inner.onBeforeAssignFieldValues
    }

    set onBeforeAssignFieldValues(value: ((value: Parsable) => void) | undefined) {
        this.inner.onBeforeAssignFieldValues = value
    }

    get onAfterAssignFieldValues(): ((value: Parsable) => void) | undefined {
        return this.inner.onAfterAssignFieldValues
    }

    set onAfterAssignFieldValues(value: ((value: Parsable) => void) | undefined) {
        this.inner.onAfterAssignFieldValues = value
    }

    getObjectValue<T extends Parsable>(parsableFactory: ParsableFactory<T>): T {
        // An untyped node keeps its own representation of null.
        if (this.json === null && !isUntypedNode(parsableFactory(this)({}))) {
            // The interface of Kiota knows no missing object; the generated models type every
            // nullable member as `T | null`.
            return null as unknown as T
        }

        return this.inner.getObjectValue(this.keepingNulls(parsableFactory))
    }

    getCollectionOfObjectValues<T extends Parsable>(
        parsableFactory: ParsableFactory<T>,
    ): T[] | undefined {
        return Array.isArray(this.json)
            ? this.json.map((item) => this.child(item).getObjectValue(parsableFactory))
            : undefined
    }

    getChildNode(identifier: string): ParseNode | undefined {
        if (!isRecord(this.json) || this.json[identifier] === undefined) {
            return undefined
        }

        return this.child(this.json[identifier])
    }

    getStringValue(): string | undefined {
        return this.inner.getStringValue()
    }

    getBooleanValue(): boolean | undefined {
        return this.inner.getBooleanValue()
    }

    getNumberValue(): number | undefined {
        return this.inner.getNumberValue()
    }

    getGuidValue(): Guid | undefined {
        return this.inner.getGuidValue()
    }

    getDateValue(): Date | undefined {
        return this.inner.getDateValue()
    }

    getDurationValue(): Duration | undefined {
        return this.inner.getDurationValue()
    }

    getDateOnlyValue(): DateOnly | undefined {
        return this.inner.getDateOnlyValue()
    }

    getTimeOnlyValue(): TimeOnly | undefined {
        return this.inner.getTimeOnlyValue()
    }

    getCollectionOfPrimitiveValues<T>(
        primitiveType: PrimitiveTypesForDeserializationForCollection,
    ): T[] | undefined {
        return this.inner.getCollectionOfPrimitiveValues<T>(primitiveType)
    }

    getCollectionOfEnumValues<T>(type: unknown): T[] {
        return this.inner.getCollectionOfEnumValues<T>(type)
    }

    getEnumValue<T>(type: unknown): T | undefined {
        return this.inner.getEnumValue<T>(type)
    }

    getByteArrayValue(): ArrayBuffer | undefined {
        return this.inner.getByteArrayValue()
    }

    private child(json: unknown): NullKeepingJsonParseNode {
        return new NullKeepingJsonParseNode(json, this.backingStoreFactory)
    }

    /**
     * The factory of a model whose members read their values through this parse node instead of
     * the plain parse nodes Kiota creates for them.
     */
    private keepingNulls<T extends Parsable>(
        parsableFactory: ParsableFactory<T>,
    ): ParsableFactory<T> {
        const json = isRecord(this.json) ? this.json : {}
        return () => (model) =>
            Object.fromEntries(
                Object.entries(parsableFactory(this)(model)).map(([key, deserialize]) => [
                    key,
                    () => deserialize(this.child(json[key])),
                ]),
            )
    }
}

/** The JSON deserializer of Kiota with parse nodes that keep null objects null. */
export class NullKeepingJsonParseNodeFactory implements ParseNodeFactory {
    constructor(private readonly backingStoreFactory?: BackingStoreFactory) {}

    getValidContentType(): string {
        return jsonContentType
    }

    getRootParseNode(contentType: string, content: ArrayBuffer): ParseNode {
        // The same checks as the factory of Kiota.
        if (!content) {
            throw new Error('content cannot be undefined or empty')
        }

        if (contentType.split(';')[0]?.trim().toLowerCase() !== jsonContentType) {
            throw new Error(`expected a ${jsonContentType} content type`)
        }

        return new NullKeepingJsonParseNode(
            JSON.parse(new TextDecoder().decode(content)),
            this.backingStoreFactory,
        )
    }
}
