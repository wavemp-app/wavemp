// Tests of the check of the published ports: node --test .github/scripts/check-local-ports.test.mjs

import assert from 'node:assert/strict'
import { describe, test } from 'node:test'
import { findOpenPorts, formatOpenPort, isCheckedPath } from './check-local-ports.mjs'

/** A resolved compose file with one service and the ports given. */
function configWith(ports) {
    return { services: { wavemp: { image: 'wavemp:dev', ports } } }
}

function port(target, published, hostIp) {
    return {
        mode: 'ingress',
        ...(hostIp === undefined ? {} : { host_ip: hostIp }),
        target,
        ...(published === undefined ? {} : { published }),
        protocol: 'tcp',
    }
}

describe('isCheckedPath', () => {
    test('checks the compose files of development and tests', () => {
        for (const file of [
            'docker-compose.dev.yml',
            'docker-compose.e2e.yaml',
            'compose.yaml',
            'compose.dev.yml',
            'tests/WaveMP.E2E/docker-compose.yml',
        ]) {
            assert.equal(isCheckedPath(file), true, file)
        }
    })

    test('leaves out the compose files for users and files that are no compose files', () => {
        for (const file of [
            'docker-compose.yml',
            'deploy/casaos/WaveMP/docker-compose.yml',
            'deploy/truenas/wavemp/templates/docker-compose.yaml',
            '.github/workflows/test.yml',
            'source/WaveMP.Service/appsettings.yml',
            'tests/WaveMP.E2E/asyncapi.yaml',
        ]) {
            assert.equal(isCheckedPath(file), false, file)
        }
    })
})

describe('findOpenPorts', () => {
    test('accepts ports bound to a loopback address', () => {
        const config = configWith([
            port(8080, '8080', '127.0.0.1'),
            port(5432, '5432', '::1'),
            port(5433, '5433', '[::1]'),
            port(5434, '5434', 'localhost'),
        ])

        assert.deepEqual(findOpenPorts(config), [])
    })

    test('reports a port published on all interfaces', () => {
        assert.deepEqual(findOpenPorts(configWith([port(8080, '8080')])), [
            { service: 'wavemp', published: '8080', target: 8080, hostIp: null },
        ])
    })

    test('reports a port bound to an address in the network or to every address', () => {
        const config = configWith([
            port(8080, '8080', '0.0.0.0'),
            port(8081, '8081', '::'),
            port(8082, '8082', '192.168.1.10'),
        ])

        assert.deepEqual(
            findOpenPorts(config).map((open) => open.hostIp),
            ['0.0.0.0', '::', '192.168.1.10'],
        )
    })

    test('reports a port without a host port, which gets a random one on all interfaces', () => {
        assert.deepEqual(findOpenPorts(configWith([port(8080)])), [
            { service: 'wavemp', published: null, target: 8080, hostIp: null },
        ])
    })

    test('names the service of every port and skips services without ports', () => {
        const config = {
            services: {
                wavemp: { ports: [port(8080, '8080', '127.0.0.1')] },
                'wavemp-db': { ports: [port(5432, '5432')] },
                worker: {},
            },
        }

        assert.deepEqual(
            findOpenPorts(config).map((open) => open.service),
            ['wavemp-db'],
        )
    })

    test('finds nothing in a file without services', () => {
        assert.deepEqual(findOpenPorts({}), [])
    })
})

describe('formatOpenPort', () => {
    test('names the file, the service, the port and the binding to use', () => {
        const message = formatOpenPort('docker-compose.dev.yml', {
            service: 'wavemp',
            published: '8080',
            target: 8080,
            hostIp: null,
        })

        assert.equal(
            message,
            'docker-compose.dev.yml: service wavemp publishes port 8080 as 8080 on all interfaces; ' +
                'bind it to localhost, for example "127.0.0.1:8080:8080".',
        )
    })

    test('names the address of a port bound to one', () => {
        const message = formatOpenPort('compose.yaml', {
            service: 'wavemp',
            published: null,
            target: 8080,
            hostIp: '0.0.0.0',
        })

        assert.match(message, /as <random port> on 0\.0\.0\.0;/)
    })
})
