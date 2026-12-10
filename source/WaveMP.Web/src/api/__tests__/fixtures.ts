/** A schema of the API with only the members a test names, at every depth. */
export type Fixture<T> = T extends readonly (infer Item)[]
    ? Fixture<Item>[]
    : T extends object
      ? { [Member in keyof T]?: Fixture<T[Member]> }
      : T

/**
 * An answer of the API for a test that names only the members it checks: the server always sends
 * the other required members, and the code under test does not read them.
 */
export function fixture<T>(value: NoInfer<Fixture<T>>): T {
    return value as T
}
