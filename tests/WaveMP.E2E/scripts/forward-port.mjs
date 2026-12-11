// Forwards a local TCP port to another port, e.g. localhost:18080 in the network of the app
// container to the port the app listens on there (127.0.0.1:8080), so the pages keep the origin
// of E2E_BASE_URL that the app and the tests expect (scripts/playwright-image.ts):
//   node scripts/forward-port.mjs <local port> <target host> <target port>

import net from 'node:net'

const [localPort, targetHost, targetPort] = process.argv.slice(2)
if (!localPort || !targetHost || !targetPort) {
    console.error('Usage: node scripts/forward-port.mjs <local port> <target host> <target port>')
    process.exit(1)
}

net.createServer((client) => {
    const target = net.connect(Number(targetPort), targetHost)
    client.pipe(target).pipe(client)
    client.on('error', () => target.destroy())
    target.on('error', () => client.destroy())
}).listen(Number(localPort), '127.0.0.1')
