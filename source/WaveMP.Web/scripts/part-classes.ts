// Part classes: every element with a data-part attribute also carries the class wmp-part-<name>, and
// the build rewrites the part selectors of the base styles and the shipped themes to these classes.
//
// Why: browsers sort the rules of a stylesheet into buckets by the id, the classes or the name of an
// attribute of their last compound, and only try the rules of the buckets an element has. Almost
// every rule of the theme API ends in [data-part='...'], so all of them share the one bucket
// "data-part", and Chromium tried about 1,400 selectors on every element of a page: about 65
// microseconds of style per element, 280 ms for the first page of a long song list. With a class
// per part, an element only tries the rules of its own part.
//
// The rewrite keeps the meaning of every selector: [data-part='x'] and .wmp-part-x have the same
// specificity, and an element carries the class exactly when its data-part is x (the template
// transform below adds it wherever a template sets data-part). Uploaded themes are not rewritten;
// their attribute selectors still match, only more slowly.

import { readdirSync, readFileSync, statSync, writeFileSync } from 'node:fs'
import path from 'node:path'
import postcss, { type AcceptedPlugin, type AtRule } from 'postcss'
import type { Plugin } from 'vite'
import type { CompilerOptions } from 'vue/compiler-sfc'

/** Prefix of the class of a part: data-part="list-row" goes with the class wmp-part-list-row. */
export const partClassPrefix = 'wmp-part-'

/** Part names that can be a class as they are (all names of the theme API are such). */
const partNamePattern = /^[A-Za-z][\w-]*$/

/**
 * [data-part='x'], [data-part="x"] and [data-part=x]: exact matches only, without a flag such as
 * " i" and not ~=, ^=, |=, *= or $=, whose meaning a class cannot take.
 */
const partSelectorPattern = new RegExp(
    String.raw`\[\s*data-part\s*=\s*(?:'([A-Za-z][\w-]*)'|"([A-Za-z][\w-]*)"|([A-Za-z][\w-]*))\s*\]`,
    'g',
)

/** The class of a part, or undefined for a value that is no single part name. */
export function partClass(part: unknown): string | undefined {
    return typeof part === 'string' && partNamePattern.test(part)
        ? `${partClassPrefix}${part}`
        : undefined
}

/** Replaces every exact part selector of a selector list with the class of the part. */
export function rewritePartSelectors(selector: string): string {
    return selector.replace(
        partSelectorPattern,
        (_match, single?: string, double?: string, bare?: string) =>
            `.${partClassPrefix}${single ?? double ?? bare}`,
    )
}

/** PostCSS plugin: rewrites the part selectors of all style rules (not keyframe selectors). */
export function partClassesPostcss(): AcceptedPlugin {
    return {
        postcssPlugin: 'wavemp-part-classes',
        Rule(rule) {
            const parent = rule.parent
            if (parent?.type === 'atrule' && /keyframes$/i.test((parent as AtRule).name)) {
                return
            }

            const rewritten = rewritePartSelectors(rule.selector)
            if (rewritten !== rule.selector) {
                rule.selector = rewritten
            }
        },
    }
}

/** A stylesheet with its part selectors rewritten. */
export function rewritePartSelectorsInCss(css: string, from?: string): string {
    return postcss([partClassesPostcss()]).process(css, { from }).css
}

// Node types of the template AST (@vue/compiler-core NodeTypes).
const elementNode = 1
const textNode = 2
const simpleExpressionNode = 4
const attributeNode = 6
const directiveNode = 7
const compoundExpressionNode = 8

interface TemplateLocation {
    readonly start: unknown
    readonly end: unknown
    readonly source: string
}

interface TemplateText {
    type: number
    content: string
    loc: TemplateLocation
}

interface TemplateAttribute {
    type: number
    name: string
    nameLoc?: TemplateLocation
    value?: TemplateText
    loc: TemplateLocation
}

interface TemplateExpression {
    type: number
    loc: TemplateLocation
    [key: string]: unknown
}

interface TemplateDirective {
    type: number
    name: string
    rawName?: string
    arg?: TemplateExpression & { content?: string; isStatic?: boolean }
    exp?: TemplateExpression
    modifiers: unknown[]
    loc: TemplateLocation
}

interface TemplateElement {
    type: number
    props: (TemplateAttribute | TemplateDirective)[]
}

type NodeTransform = NonNullable<CompilerOptions['nodeTransforms']>[number]

function isStaticClass(prop: TemplateAttribute | TemplateDirective): prop is TemplateAttribute {
    return prop.type === attributeNode && prop.name === 'class'
}

/**
 * Template transform of the Vue compiler: an element (or component) with data-part="x" gets the
 * static class wmp-part-x; one with :data-part="expression" a class binding with the class of the
 * value. Expressions are processed already when the transform runs (it comes after the built-in
 * transforms), so the binding reuses the processed expression of :data-part.
 */
export const partClassesTransform: NodeTransform = (node) => {
    if (node.type !== elementNode) {
        return
    }

    const element = node as unknown as TemplateElement
    for (const prop of element.props) {
        if (prop.type === attributeNode && (prop as TemplateAttribute).name === 'data-part') {
            const value = (prop as TemplateAttribute).value?.content
            const name = partClass(value)
            if (!name) {
                continue
            }

            const existing = element.props.find(isStaticClass)
            if (existing?.value) {
                existing.value.content = `${existing.value.content} ${name}`.trim()
            } else {
                element.props.push({
                    type: attributeNode,
                    name: 'class',
                    nameLoc: prop.loc,
                    value: { type: textNode, content: name, loc: prop.loc },
                    loc: prop.loc,
                })
            }
            continue
        }

        const directive = prop as TemplateDirective
        if (
            directive.type === directiveNode &&
            directive.name === 'bind' &&
            directive.arg?.isStatic === true &&
            directive.arg.content === 'data-part' &&
            directive.exp
        ) {
            const loc = directive.loc
            element.props.push({
                type: directiveNode,
                name: 'bind',
                rawName: ':class',
                arg: {
                    type: simpleExpressionNode,
                    content: 'class',
                    isStatic: true,
                    constType: 3,
                    loc,
                },
                exp: {
                    type: compoundExpressionNode,
                    children: [
                        `((part) => typeof part === 'string' && /^[A-Za-z][\\w-]*$/.test(part) ` +
                            `? '${partClassPrefix}' + part : undefined)(`,
                        directive.exp,
                        ')',
                    ],
                    loc,
                },
                modifiers: [],
                loc,
            })
        }
    }
}

function cssFiles(directory: string): string[] {
    return readdirSync(directory).flatMap((name) => {
        const file = path.join(directory, name)
        if (statSync(file).isDirectory()) {
            return cssFiles(file)
        }

        return name.endsWith('.css') ? [file] : []
    })
}

/**
 * Vite plugin for the stylesheets of the shipped themes, which come unchanged from the public
 * folder (/themes/<id>/theme.css): it serves them rewritten in development and rewrites the copies
 * in the build output before the service worker lists them. The base styles go through
 * partClassesPostcss in css.postcss.
 */
export function partClassesThemes(): Plugin {
    let outDir = ''
    let publicDir = ''
    return {
        name: 'wavemp-part-classes-themes',
        configResolved(config) {
            outDir = path.resolve(config.root, config.build.outDir)
            publicDir = config.publicDir
        },
        configureServer(server) {
            server.middlewares.use((request, response, next) => {
                const url = request.url?.split('?')[0] ?? ''
                const file = publicDir && path.join(publicDir, decodeURIComponent(url))
                if (
                    !/^\/themes\/[\w-]+\/[\w.-]+\.css$/.test(url) ||
                    !file.startsWith(publicDir) ||
                    !statSync(file, { throwIfNoEntry: false })?.isFile()
                ) {
                    next()
                    return
                }

                response.setHeader('Content-Type', 'text/css; charset=utf-8')
                response.setHeader('Cache-Control', 'no-cache')
                response.end(rewritePartSelectorsInCss(readFileSync(file, 'utf8'), file))
            })
        },
        writeBundle() {
            const themes = path.join(outDir, 'themes')
            if (!statSync(themes, { throwIfNoEntry: false })?.isDirectory()) {
                return
            }

            for (const file of cssFiles(themes)) {
                const css = readFileSync(file, 'utf8')
                const rewritten = rewritePartSelectorsInCss(css, file)
                if (rewritten !== css) {
                    writeFileSync(file, rewritten)
                }
            }
        },
    }
}
