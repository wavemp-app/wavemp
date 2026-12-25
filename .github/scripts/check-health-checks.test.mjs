// Tests of the check of the health checks: node --test .github/scripts/check-health-checks.test.mjs

import assert from 'node:assert/strict'
import { describe, test } from 'node:test'
import {
    findServiceOptionsWithoutInit,
    findShellHealthChecks,
    findShellHealthChecksInDocumentation,
    formatOptionsWithoutInit,
    formatShellHealthCheck,
    isComposeFile,
    isDocumentationFile,
    isWorkflowFile,
} from './check-health-checks.mjs'

/** A resolved compose file with the database and the health check given. */
function configWith(healthcheck) {
    return {
        services: {
            wavemp: { image: 'wavemp:dev' },
            'wavemp-db': { image: 'postgres:18', ...(healthcheck ? { healthcheck } : {}) },
        },
    }
}

describe('files', () => {
    test('checks every compose file except the template of TrueNAS', () => {
        for (const file of [
            'docker-compose.yml',
            'docker-compose.dev.yml',
            'deploy/casaos/WaveMP/docker-compose.yml',
            'compose.yaml',
        ]) {
            assert.equal(isComposeFile(file), true, file)
        }
        for (const file of ['deploy/truenas/wavemp/templates/docker-compose.yaml', 'Dockerfile']) {
            assert.equal(isComposeFile(file), false, file)
        }
    })

    test('checks the workflows and the documentation', () => {
        assert.equal(isWorkflowFile('.github/workflows/test.yml'), true)
        assert.equal(isWorkflowFile('.github/scripts/check-health-checks.mjs'), false)
        assert.equal(isDocumentationFile('README.md'), true)
        assert.equal(isDocumentationFile('docs/guide/installation.md'), true)
        assert.equal(isDocumentationFile('CLAUDE.md'), false)
    })
})

describe('findShellHealthChecks', () => {
    test('finds a health check in the shell form', () => {
        const test = ['CMD-SHELL', 'pg_isready -U wavemp -d wavemp']
        assert.deepEqual(findShellHealthChecks(configWith({ test, interval: '10s' })), [
            { service: 'wavemp-db', test },
        ])
    })

    test('finds a health check given as a plain string', () => {
        const test = 'pg_isready -U wavemp -d wavemp'
        assert.deepEqual(findShellHealthChecks(configWith({ test })), [{ service: 'wavemp-db', test }])
    })

    test('accepts the exec form, services without and with a disabled health check', () => {
        assert.deepEqual(
            findShellHealthChecks(
                configWith({ test: ['CMD', 'pg_isready', '-U', 'wavemp', '-d', 'wavemp'] }),
            ),
            [],
        )
        assert.deepEqual(findShellHealthChecks(configWith(undefined)), [])
        assert.deepEqual(findShellHealthChecks(configWith({ test: ['NONE'] })), [])
        assert.deepEqual(
            findShellHealthChecks(configWith({ test: ['CMD-SHELL', 'true'], disable: true })),
            [],
        )
    })

    test('names the service and the exec form in its message', () => {
        const message = formatShellHealthCheck('docker-compose.yml', {
            service: 'wavemp-db',
            test: ['CMD-SHELL', 'pg_isready'],
        })
        assert.match(message, /^docker-compose\.yml: the health check of service wavemp-db runs in a shell/)
        assert.match(message, /\["CMD", "pg_isready"/)
    })
})

describe('findServiceOptionsWithoutInit', () => {
    const workflow = (options) =>
        [
            'jobs:',
            '  test:',
            '    services:',
            '      postgres:',
            '        image: postgres:18',
            '        options: >-',
            ...options.map((option) => `          ${option}`),
            '    env:',
            "      DB_PORT: '5432'",
        ].join('\n')

    test('finds the options of a service with --health-cmd but without --init', () => {
        const found = findServiceOptionsWithoutInit(
            workflow(['--health-cmd "pg_isready -U wavemp -d wavemp"', '--health-timeout 5s']),
        )
        assert.equal(found.length, 1)
        assert.equal(found[0].line, 6)
        assert.match(formatOptionsWithoutInit('.github/workflows/test.yml', found[0]), /:6: .*add --init/)
    })

    test('accepts --init, options on one line and options without a health check', () => {
        assert.deepEqual(
            findServiceOptionsWithoutInit(workflow(['--init', '--health-cmd "pg_isready"'])),
            [],
        )
        assert.deepEqual(
            findServiceOptionsWithoutInit('        options: --health-cmd "pg_isready" --init\n'),
            [],
        )
        assert.deepEqual(findServiceOptionsWithoutInit(workflow(['--cpus 2'])), [])
    })

    test('does not take --initial or the next key for --init', () => {
        assert.equal(
            findServiceOptionsWithoutInit(workflow(['--health-cmd "x --initial"'])).length,
            1,
        )
    })
})

describe('findShellHealthChecksInDocumentation', () => {
    test('finds the lines that show the shell form', () => {
        const text = [
            '```yaml',
            '    healthcheck:',
            '      test: ["CMD-SHELL", "pg_isready -U wavemp -d wavemp"]',
            '```',
            "      test: ['CMD', 'pg_isready']",
        ].join('\n')
        assert.deepEqual(findShellHealthChecksInDocumentation(text), [3])
    })
})
