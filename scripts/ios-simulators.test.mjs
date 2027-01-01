// Tests of the pure helpers of scripts/IosSimulators.psm1 (no SSH, no simulator):
//   node --test scripts/ios-simulators.test.mjs
//
// Needs PowerShell 7 (pwsh). Each test runs a few lines of PowerShell against the module and reads
// their result as JSON, all in one pwsh process (see session).

import assert from 'node:assert/strict'
import { spawn } from 'node:child_process'
import path from 'node:path'
import { describe, test } from 'node:test'
import { fileURLToPath } from 'node:url'

const scriptsDirectory = path.dirname(fileURLToPath(import.meta.url))
const modulePath = path.join(scriptsDirectory, 'IosSimulators.psm1')

/**
 * The PowerShell of the tests: one pwsh process for the whole file, which runs one script after
 * another, each with the module imported anew (Import-Module -Force), so no script sees the state
 * another one left in the module.
 *
 * A process per script started the runtime of PowerShell about fifty times per run; on a machine
 * busy with the .NET tests, one of these starts ended in a crash of the runtime itself ("Internal
 * CLR error (0x80131506)", .NET Runtime event 1023 in coreclr.dll, before any line of the module
 * ran). The runtime starts once per run now, and a crash of it fails the run with its exit code.
 */
const session = (() => {
    // Every answer is one line with this marker and the answer as JSON; other lines of the output
    // (Write-Host of a module function) are no answers.
    const marker = '@@wmp-answer@@'
    const server = [
        "$PSStyle.OutputRendering = 'PlainText'",
        '[Console]::OutputEncoding = [System.Text.Encoding]::UTF8',
        'while ($null -ne ($line = [Console]::In.ReadLine())) {',
        '    $script = [System.Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($line))',
        '    try {',
        "        $ErrorActionPreference = 'Stop'",
        `        Import-Module '${modulePath.replaceAll("'", "''")}' -Force`,
        '        $result = & ([scriptblock]::Create($script))',
        '        $json = ConvertTo-Json -InputObject $result -Depth 20 -Compress',
        '        $answer = @{ ok = $true; json = [string]$json }',
        '    } catch {',
        '        $answer = @{ ok = $false; error = ($_ | Out-String) }',
        '    }',
        "    $ErrorActionPreference = 'Continue'",
        `    [Console]::Out.WriteLine('${marker}' + (ConvertTo-Json -InputObject $answer -Compress))`,
        '    [Console]::Out.Flush()',
        '}',
    ].join('\n')
    let child
    let failure
    let stderr = ''
    let buffered = ''
    const waiting = []

    function fail(error) {
        failure ??= error
        for (const { reject } of waiting.splice(0)) {
            reject(failure)
        }
    }

    function start() {
        child = spawn('pwsh', ['-NoProfile', '-NonInteractive', '-Command', server], {
            stdio: ['pipe', 'pipe', 'pipe'],
        })
        child.stdout.setEncoding('utf8')
        child.stderr.setEncoding('utf8')
        child.stdout.on('data', (chunk) => {
            buffered += chunk
            let newline
            while ((newline = buffered.indexOf('\n')) >= 0) {
                const line = buffered.slice(0, newline).trim()
                buffered = buffered.slice(newline + 1)
                if (line.startsWith(marker)) {
                    waiting.shift()?.resolve(JSON.parse(line.slice(marker.length)))
                }
            }
        })
        child.stderr.on('data', (chunk) => {
            stderr += chunk
        })
        child.on('error', fail)
        child.on('exit', (code, signal) => {
            child = undefined
            fail(new Error(`pwsh ended with ${signal ?? code} during the tests:\n${stderr}`))
        })
        // The tests end when the last of them is done; the process must not keep node alive.
        child.unref()
        child.stdin.unref?.()
        child.stdout.unref?.()
        child.stderr.unref?.()
    }

    /** Runs a script and returns the answer of the server: { ok, json } or { ok: false, error }. */
    return (script) => {
        if (failure) {
            return Promise.reject(failure)
        }
        if (!child) {
            start()
        }
        return new Promise((resolve, reject) => {
            waiting.push({ resolve, reject })
            child.stdin.write(`${Buffer.from(script, 'utf8').toString('base64')}\n`)
        })
    }
})()

/** Runs PowerShell with the module imported and returns the result of the script as parsed JSON. */
async function pwsh(script) {
    const answer = await session(script)
    if (!answer.ok) {
        throw new Error(answer.error)
    }
    return answer.json.trim() ? JSON.parse(answer.json) : null
}

/** Runs PowerShell with the module imported and returns the message of the error it throws. */
async function pwshError(script) {
    const answer = await session(script)
    if (answer.ok) {
        assert.fail(`no error from: ${script}`)
    }
    return answer.error
}

/** A string as single-quoted PowerShell literal. */
const literal = (text) => `'${text.replaceAll("'", "''")}'`

describe('Get-WmpSimulator', () => {
    test('knows the three fixed simulators', async () => {
        const simulators = await pwsh('Get-WmpSimulator')
        assert.deepEqual(
            simulators.map((simulator) => [simulator.Name, simulator.Slug, simulator.Udid]),
            [
                ['WMP iPhone 18 Pro', 'iphone-18-pro', '0A2FCF82-BCCB-4F92-B013-E6721A458146'],
                ['WMP iPhone Duo', 'iphone-duo', '96630026-8FE4-43B0-A350-78173916D28D'],
                ['WMP iPad Pro 13', 'ipad-pro-13', '49FA33F0-464A-441C-A101-A5F984D75249'],
            ],
        )
    })

    test('photographs the outer (folded) and the inner (unfolded) screen of the iPhone Duo', async () => {
        const duo = await pwsh("Get-WmpSimulator -Name 'iphone-duo'")
        assert.deepEqual(duo.Displays, [
            { Slug: 'outer', Fold: 'closed' },
            { Slug: 'inner', Fold: 'open' },
        ])
        const iPhone = await pwsh("Get-WmpSimulator -Name 'WMP iPhone 18 Pro'")
        assert.deepEqual(iPhone.Displays, [{ Slug: '', Fold: null }])
    })

    test('finds a simulator by name, slug or UDID and rejects others', async () => {
        for (const name of ['WMP iPad Pro 13', 'ipad-pro-13', '49FA33F0-464A-441C-A101-A5F984D75249']) {
            assert.equal(await pwsh(`(Get-WmpSimulator -Name ${literal(name)}).Slug`), 'ipad-pro-13', name)
        }
        assert.match(await pwshError("Get-WmpSimulator -Name 'iPhone 15'"), /Unknown simulator/)
    })
})

describe('Get-WmpTunnelArgument', () => {
    test('binds the reverse tunnel on the localhost of the Mac to 127.0.0.1 here', async () => {
        const args = await pwsh("Get-WmpTunnelArgument -MacHost 'user@mac' -Port 18080")
        assert.deepEqual(args, [
            '-N',
            '-o',
            'BatchMode=yes',
            '-o',
            'ExitOnForwardFailure=yes',
            '-o',
            'ServerAliveInterval=15',
            '-R',
            '127.0.0.1:18080:127.0.0.1:18080',
            'user@mac',
        ])
        assert.ok(!args.some((arg) => /GatewayPorts|^-g$|0\.0\.0\.0|\*/.test(arg)), args.join(' '))
    })

    test('rejects ports out of range', async () => {
        assert.match(await pwshError("Get-WmpTunnelArgument -MacHost 'mac' -Port 70000"), /Invalid port/)
    })
})

describe('Test-WmpLocalOnlyListener', () => {
    const header =
        'Active Internet connections (including servers)\n' +
        'Proto Recv-Q Send-Q  Local Address          Foreign Address        (state)\n'
    const check = (netstat) => pwsh(`Test-WmpLocalOnlyListener -Netstat ${literal(netstat)} -Port 18080`)

    test('accepts a listener on the loopback addresses of the Mac only', async () => {
        assert.equal(await check(header + 'tcp4       0      0  127.0.0.1.18080        *.*      LISTEN\n'), true)
        assert.equal(
            await check(
                header +
                    'tcp4       0      0  127.0.0.1.18080        *.*      LISTEN\n' +
                    'tcp6       0      0  ::1.18080              *.*      LISTEN\n',
            ),
            true,
        )
    })

    test('rejects a listener on all interfaces or on the address in the network', async () => {
        assert.equal(await check(header + 'tcp4       0      0  *.18080                *.*      LISTEN\n'), false)
        assert.equal(await check(header + 'tcp46      0      0  *.18080                *.*      LISTEN\n'), false)
        assert.equal(
            await check(
                header +
                    'tcp4       0      0  127.0.0.1.18080        *.*      LISTEN\n' +
                    'tcp4       0      0  192.168.0.65.18080     *.*      LISTEN\n',
            ),
            false,
        )
    })

    test('has no answer without a listener on the port', async () => {
        assert.equal(await check(header + 'tcp4       0      0  127.0.0.1.18081        *.*      LISTEN\n'), null)
        assert.equal(
            await check(header + 'tcp4       0      0  127.0.0.1.18080        127.0.0.1.50000  ESTABLISHED\n'),
            null,
        )
        assert.equal(await check(''), null)
    })
})

describe('ConvertTo-WmpThemeSpec and Get-WmpScreenshotName', () => {
    test('reads a theme with its variant', async () => {
        assert.deepEqual(await pwsh("ConvertTo-WmpThemeSpec -Spec 'clear-glass:dark'"), {
            Id: 'clear-glass',
            Variant: 'dark',
        })
        assert.match(await pwshError("ConvertTo-WmpThemeSpec -Spec 'midnight'"), /Invalid theme/)
        assert.match(await pwshError("ConvertTo-WmpThemeSpec -Spec 'midnight:dim'"), /Invalid theme/)
    })

    test('names a screenshot by device, screen, theme and variant', async () => {
        assert.equal(
            await pwsh(
                "$s = Get-WmpSimulator -Name 'iphone-duo'\n" +
                    "Get-WmpScreenshotName -Simulator $s -Display $s.Displays[1] -Theme 'midnight' -Variant 'dark'",
            ),
            'iphone-duo-inner-midnight-dark.png',
        )
        assert.equal(
            await pwsh(
                "$s = Get-WmpSimulator -Name 'ipad-pro-13'\n" +
                    "Get-WmpScreenshotName -Simulator $s -Display $s.Displays[0] -Theme 'daylight' -Variant 'light'",
            ),
            'ipad-pro-13-daylight-light.png',
        )
    })

    test('names a screenshot of the full-screen player open and closed again', async () => {
        for (const moment of ['player', 'closed']) {
            assert.equal(
                await pwsh(
                    "$s = Get-WmpSimulator -Name 'iphone-duo'\n" +
                        "Get-WmpScreenshotName -Simulator $s -Display $s.Displays[0] -Theme 'accent' " +
                        `-Variant 'dark' -Switched -Player '${moment}'`,
                ),
                `iphone-duo-outer-switch-accent-dark-${moment}.png`,
            )
        }
    })

    test('names a screenshot of the video and the visualization in full screen', async () => {
        const name = (view, controls) =>
            pwsh(
                "$s = Get-WmpSimulator -Name 'iphone-duo'\n" +
                    "Get-WmpScreenshotName -Simulator $s -Display $s.Displays[1] -Theme 'midnight' " +
                    `-Variant 'dark' -Fullscreen '${view}'${controls ? ' -Controls' : ''}`,
            )
        assert.equal(await name('video', false), 'iphone-duo-inner-fullscreen-video-midnight-dark.png')
        assert.equal(
            await name('visualization', true),
            'iphone-duo-inner-fullscreen-visualization-controls-midnight-dark.png',
        )
        assert.match(
            await pwshError(
                "$s = Get-WmpSimulator -Name 'iphone-duo'\n" +
                    "Get-WmpScreenshotName -Simulator $s -Theme 'midnight' -Variant 'dark' -Fullscreen 'cover'",
            ),
            /Fullscreen/,
        )
    })

    test('names a screenshot of the profile selection after a launch and after a switch of the profile', async () => {
        const name = (switched) =>
            pwsh(
                "$s = Get-WmpSimulator -Name 'iphone-duo'\n" +
                    "Get-WmpScreenshotName -Simulator $s -Display $s.Displays[1] -Theme 'midnight' " +
                    `-Variant 'light' -ProfileSelection${switched ? ' -Switched' : ''}`,
            )
        assert.equal(await name(false), 'iphone-duo-inner-profiles-midnight-light.png')
        assert.equal(await name(true), 'iphone-duo-inner-switch-profiles-midnight-light.png')
    })

    test('names a screenshot taken right after a change of the theme in the running app', async () => {
        assert.equal(
            await pwsh(
                "$s = Get-WmpSimulator -Name 'iphone-18-pro'\n" +
                    "Get-WmpScreenshotName -Simulator $s -Display $s.Displays[0] -Theme 'midnight' -Variant 'dark' " +
                    '-Switched',
            ),
            'iphone-18-pro-switch-midnight-dark.png',
        )
    })
})

describe('Get-WmpShippedTheme', () => {
    const registry = path.join(scriptsDirectory, '..', 'source', 'WaveMP.Web', 'src', 'themes', 'themes.ts')

    test('reads every shipped theme in each of its variants from the registry of the web app', async () => {
        const themes = await pwsh(`Get-WmpShippedTheme -Registry (Get-Content -Raw ${literal(registry)})`)
        assert.deepEqual(themes.slice(0, 2), [
            { Id: 'midnight', Name: 'Midnight', Variant: 'dark', BothVariants: false },
            { Id: 'meadow', Name: 'Meadow', Variant: 'light', BothVariants: false },
        ])
        const accent = themes.filter((theme) => theme.Id === 'accent')
        assert.deepEqual(
            accent.map((theme) => [theme.Name, theme.Variant, theme.BothVariants]),
            [
                ['Accent', 'light', true],
                ['Accent', 'dark', true],
            ],
        )
        assert.ok(themes.length >= 14)
        assert.equal(new Set(themes.map((theme) => `${theme.Id}:${theme.Variant}`)).size, themes.length)
    })

    test('fails without a theme in the registry', async () => {
        assert.match(await pwshError("Get-WmpShippedTheme -Registry 'export const themes = []'"), /No shipped themes/)
    })
})

describe('Get-WmpDefaultThemeId', () => {
    const registry = path.join(scriptsDirectory, '..', 'source', 'WaveMP.Web', 'src', 'themes', 'themes.ts')

    test('reads the theme of the profile selection from the registry of the web app', async () => {
        assert.equal(await pwsh(`Get-WmpDefaultThemeId -Registry (Get-Content -Raw ${literal(registry)})`), 'midnight')
    })

    test('fails without a default theme in the registry', async () => {
        assert.match(await pwshError("Get-WmpDefaultThemeId -Registry 'export const themes = []'"), /No default theme/)
    })
})

describe('Find-WmpWebRow', () => {
    const rows =
        "@([pscustomobject]@{ Ref = 'e2'; Label = 'Midnight Dark' }, " +
        "[pscustomobject]@{ Ref = 'w5'; Label = 'Midnight Dark' }, " +
        "[pscustomobject]@{ Ref = 'w8'; Label = 'Accent Light and dark' }, " +
        "[pscustomobject]@{ Ref = 'w20'; Label = 'Light' })"

    test('finds a control of the web page by its label or the start of it', async () => {
        assert.equal(await pwsh(`(Find-WmpWebRow -Rows ${rows} -Label 'Light').Ref`), 'w20')
        assert.equal(await pwsh(`(Find-WmpWebRow -Rows ${rows} -Prefix 'Accent ').Ref`), 'w8')
        // Only controls of the web page (w...), not elements of iOS.
        assert.equal(await pwsh(`(Find-WmpWebRow -Rows ${rows} -Prefix 'Midnight ').Ref`), 'w5')
        assert.equal(await pwsh(`Find-WmpWebRow -Rows ${rows} -Label 'Dark'`), null)
    })

    test('guesses from the order of the snapshot whether a control lies near the top or the bottom', async () => {
        const side = (prefix) =>
            pwsh(`Get-WmpWebRowSide -Rows ${rows} -Row (Find-WmpWebRow -Rows ${rows} -Prefix ${literal(prefix)})`)
        assert.equal(await side('Midnight '), 1)
        assert.equal(await side('Accent '), -1)
        assert.equal(await side('Light'), -1)
    })

    test('moves a control no probe finds half a step, then a quarter of the screen to each side', async () => {
        const moves = (side) =>
            pwsh(
                `@(0..7 | ForEach-Object { Get-WmpMissedSwipe -Missed $_ -Side ${side} -Step 30 -Height 800 })`,
            )
        // From the place of the first miss: +15, +200, -15, -200, then the same again.
        assert.deepEqual(await moves(1), [15, 185, -215, -185, 215, 185, -215, -185])
        assert.deepEqual(await moves(-1), [15, -215, 185, 215, -185, -215, 185, 215])
        // No move is longer than the swipe of the search allows (a third of the screen).
        for (const move of [...(await moves(1)), ...(await moves(-1))]) {
            assert.ok(Math.abs(move) <= 800 / 3, `move ${move}`)
        }
    })
})

// A description of AXe (describe-ui) in its JSON form: a window with a share sheet as remote view.
const tree = JSON.stringify([
    {
        type: 'Application',
        AXLabel: 'Safari',
        frame: { x: 0, y: 0, width: 402, height: 874 },
        children: [
            {
                type: 'Group',
                AXUniqueId: 'PopoverDismissRegion',
                frame: { x: -402, y: -874, width: 1206, height: 2622 },
                children: [],
            },
            {
                type: 'Button',
                AXLabel: 'Teilen',
                AXUniqueId: 'ShareButton',
                frame: { x: 350, y: 800, width: 44, height: 44 },
                children: [],
            },
            {
                type: 'Group',
                AXUniqueId: 'ShareSheet.RemoteContainerView',
                frame: { x: 9, y: 464, width: 384, height: 400 },
                children: [{ type: 'Group', frame: { x: 9, y: 464, width: 384, height: 400 }, children: [] }],
            },
            {
                type: 'Group',
                AXUniqueId: 'SomethingWithoutChildren',
                frame: { x: 0, y: 0, width: 100, height: 50 },
                children: [],
            },
        ],
    },
])

describe('ConvertTo-WmpAxElement and Find-WmpAxElement', () => {
    test('flattens the tree with depth, children and an offset for remote views', async () => {
        const elements = await pwsh(`ConvertTo-WmpAxElement -Json ${literal(tree)} -OffsetX 10 -OffsetY 20`)
        assert.equal(elements.length, 6)
        assert.deepEqual(elements[0], {
            Type: 'Application',
            Label: 'Safari',
            Id: '',
            Value: '',
            X: 10,
            Y: 20,
            Width: 402,
            Height: 874,
            ChildCount: 4,
            Depth: 0,
        })
        assert.equal(elements[2].Id, 'ShareButton')
        assert.equal(elements[2].X, 360)
        assert.equal(elements[2].Depth, 1)
        assert.equal(await pwsh("@(ConvertTo-WmpAxElement -Json '').Count"), 0)
    })

    test('finds an element by label or identifier and type', async () => {
        const find = (args) =>
            pwsh(`$e = ConvertTo-WmpAxElement -Json ${literal(tree)}\nFind-WmpAxElement -Elements $e ${args}`)
        assert.equal((await find("-Label 'Share','Teilen'")).Id, 'ShareButton')
        assert.equal((await find("-Id 'ShareButton' -Type 'Button'")).Label, 'Teilen')
        assert.equal(await find("-Id 'ShareButton' -Type 'Group'"), null)
        assert.equal(await find("-Label 'teilen'"), null)
        assert.equal(await find("-Id 'ShareButton' -OnScreen -ScreenWidth 300 -ScreenHeight 874"), null)
    })

    test('finds an identifier that Safari gave a state', async () => {
        const json = JSON.stringify({
            type: 'Button',
            AXUniqueId: 'MoreMenuButton?availabilityIndicator=translation',
            frame: { x: 10, y: 600, width: 44, height: 44 },
        })
        const find = (id) =>
            pwsh(
                `$e = ConvertTo-WmpAxElement -Json ${literal(json)}\n` +
                    `Find-WmpAxElement -Elements $e -Id ${literal(id)}`,
            )
        assert.equal((await find('MoreMenuButton')).Y, 600)
        assert.equal(await find('MoreMenu'), null)
    })
})

describe('remote views', () => {
    test('probes the hosts of remote views first and leaves out the regions that dismiss a popover', async () => {
        const hosts = await pwsh(
            `$e = ConvertTo-WmpAxElement -Json ${literal(tree)}\n` +
                'Get-WmpRemoteHost -Elements $e -ScreenWidth 402 -ScreenHeight 874',
        )
        assert.deepEqual(hosts, [
            { Id: 'ShareSheet.RemoteContainerView', X: 9, Y: 464, Width: 384, Height: 400 },
            { Id: 'SomethingWithoutChildren', X: 0, Y: 0, Width: 100, Height: 50 },
        ])
    })

    test('clips a host to the screen', async () => {
        const json = JSON.stringify({
            type: 'Group',
            AXUniqueId: 'AddToHomeScreenView',
            frame: { x: -100, y: 0, width: 1300, height: 2000 },
            children: [{ type: 'Group', children: [] }],
        })
        assert.deepEqual(
            await pwsh(
                `$e = ConvertTo-WmpAxElement -Json ${literal(json)}\n` +
                    'Get-WmpRemoteHost -Elements $e -ScreenWidth 1032 -ScreenHeight 1376',
            ),
            { Id: 'AddToHomeScreenView', X: 0, Y: 0, Width: 1032, Height: 1376 },
        )
    })

    test('builds a short probe for any screen that stops at the first match', async () => {
        const command = await pwsh(
            '$g = Get-WmpProbeGrid -X 0 -Y 63 -Width 402 -Height 811\n' +
                "Get-WmpProbeCommand -Udid 'U-1' -Grid $g -Label 'Zum Home-Bildschirm' -Id 'AddToHomeScreenAddButton'",
        )
        assert.equal(
            command,
            'for r in 201,468 {83..873..40}; do ' +
                'if [[ $r == *,* ]]; then ps=($r); else ps=({20..401..40},$r); fi; ' +
                'for p in $ps; do ' +
                'o=$(axe describe-ui --point $p --udid U-1 --minimal-keys 2>/dev/null) || continue; ' +
                `if print -r -- "$o" | grep -qF -e '"AXLabel" : "Zum Home-Bildschirm"' ` +
                // An identifier may go on with a state (MoreMenuButton?availabilityIndicator=...).
                `-e '"AXUniqueId" : "AddToHomeScreenAddButton'; then ` +
                'print -r -- "#$p"; print -r -- "$o"; exit 0; fi; ' +
                'done; done; exit 3',
        )
    })

    test('never puts quotes or backslashes of a label into the command of the Mac', async () => {
        for (const label of ["it's", 'a\\b']) {
            assert.match(
                await pwshError(
                    '$g = Get-WmpProbeGrid -X 0 -Y 0 -Width 10 -Height 10\n' +
                        `Get-WmpProbeCommand -Udid 'U' -Grid $g -Label ${literal(label)}`,
                ),
                /must not contain quotes or backslashes/,
                label,
            )
        }
        assert.match(
            await pwshError(
                "$g = Get-WmpProbeGrid -X 0 -Y 0 -Width 10 -Height 10\nGet-WmpProbeCommand -Udid 'U' -Grid $g",
            ),
            /at least one label or identifier/,
        )
    })

    test('reads the point and the description a probe found', async () => {
        const found = await pwsh(`ConvertFrom-WmpProbeOutput -Output ${literal('#201,468\n{"type":"Button"}')}`)
        assert.deepEqual(found, { X: 201, Y: 468, Json: '{"type":"Button"}' })
        assert.equal(await pwsh(`ConvertFrom-WmpProbeOutput -Output ${literal('{"type":"Button"}')}`), null)
        assert.equal(await pwsh("ConvertFrom-WmpProbeOutput -Output ''"), null)
    })

    test('tries the origins of the elements at the point, the innermost first, then the screen', async () => {
        const origins = await pwsh(
            `$e = ConvertTo-WmpAxElement -Json ${literal(tree)}\n` +
                'Get-WmpCandidateOrigin -Elements $e -X 200 -Y 600',
        )
        assert.deepEqual(origins, [
            { X: 9, Y: 464 },
            { X: -402, Y: -874 },
            { X: 0, Y: 0 },
        ])
    })

    test('accepts a second probe that shows the found element or an element inside it', async () => {
        const element = '([pscustomobject]@{ X = 10; Y = 20; Width = 100; Height = 40 })'
        const hit = (x, y, width, height) =>
            pwsh(
                `$hit = ConvertTo-WmpAxElement -Json ${literal(
                    JSON.stringify({ type: 'Button', frame: { x, y, width, height } }),
                )}\nTest-WmpProbeHit -Hit $hit -Element ${element}`,
            )
        assert.equal(await hit(10, 20, 100, 40), true)
        assert.equal(await hit(30, 25, 20, 20), true)
        assert.equal(await hit(0, 0, 402, 874), false)
        assert.equal(await pwsh(`Test-WmpProbeHit -Hit @() -Element ${element}`), false)
    })

    test('checks the centre and two points a quarter inside, so a shifted origin misses', async () => {
        // The add button of the dialog of the folded iPhone Duo: its own host starts at 8,8, the share
        // sheet beneath at 8,26. With the wrong origin the centre still hits, the lower point does not.
        const points = await pwsh(
            'Get-WmpVerifyPoint -Element ([pscustomobject]@{ X = 253.67; Y = 36; Width = 116.33; Height = 40 })',
        )
        assert.deepEqual(points, [
            { X: 312, Y: 56 },
            { X: 283, Y: 46 },
            { X: 341, Y: 66 },
        ])
        const shifted = await pwsh(
            'Get-WmpVerifyPoint -Element ([pscustomobject]@{ X = 253.67; Y = 54; Width = 116.33; Height = 40 })',
        )
        assert.ok(shifted.some((point) => point.Y >= 76))
    })
})

describe('ConvertFrom-WmpAgentSnapshot', () => {
    test('reads the snapshot and the controls of the web page', async () => {
        const json = JSON.stringify({
            data: {
                capture: {
                    snapshotID: 'S-1',
                    rows: ['w1|tap|button|Admin|', 'w2|type|textbox|Search|a|b'],
                },
            },
        })
        assert.deepEqual(await pwsh(`ConvertFrom-WmpAgentSnapshot -Json ${literal(json)}`), {
            SnapshotId: 'S-1',
            Rows: [
                { Ref: 'w1', Action: 'tap', Role: 'button', Label: 'Admin', Value: '' },
                { Ref: 'w2', Action: 'type', Role: 'textbox', Label: 'Search', Value: 'a|b' },
            ],
        })
    })
})

describe('screens', () => {
    test('swipes towards a Home Screen page of an icon beside the screen', async () => {
        const swipe = (x) =>
            pwsh(
                `Get-WmpPageSwipe -Element ([pscustomobject]@{ X = ${x}; Y = 100; Width = 60; Height = 60 }) ` +
                    '-ScreenWidth 402',
            )
        assert.equal(await swipe(500), 'left')
        assert.equal(await swipe(-300), 'right')
        assert.equal(await swipe(100), null)
    })

    test('tells portrait from landscape', async () => {
        assert.equal(await pwsh('Test-WmpPortrait -Width 669 -Height 951'), true)
        assert.equal(await pwsh('Test-WmpPortrait -Width 951 -Height 669'), false)
    })

    test('reads the active screen from the displays, the inner one of the unfolded iPhone Duo', async () => {
        const output = [
            'WMP iPhone Duo  96630026-8FE4-43B0-A350-78173916D28D',
            'Hinge   180°, open',
            '',
            'Active  inner  951×669 pt @3x  landscape',
            '        id 3   B5FE4131-3E23-4B5D-9626-7913A0B2A26C',
            'Off     outer  466×678 pt @3x',
            '        id 1   78E6A79D-5642-4CC5-9ABA-0F4F43283830',
        ].join('\n')
        assert.deepEqual(await pwsh(`ConvertFrom-WmpDisplayList -Output ${literal(output)}`), {
            Name: 'inner',
            Width: 951,
            Height: 669,
        })
        const main = await pwsh(`ConvertFrom-WmpDisplayList -Output ${literal('Active  main  402.5×874 pt @3x')}`)
        assert.deepEqual(main, {
            Name: 'main',
            Width: 402.5,
            Height: 874,
        })
        assert.equal(await pwsh(`ConvertFrom-WmpDisplayList -Output ${literal('Off  outer  466×678 pt')}`), null)
    })

    test('names only the lock file of AXe after a hinge move timed out', async () => {
        const file = '/var/folders/m6/abc/T/axe-hid-502/9b4ab56ca01812fe-c8f1808a8cb74f3d-v3.sock.quarantine.json'
        const output =
            'Error: The hinge did not reach 180° before the timeout. The request may\n' +
            `have reached the simulator; it was not repeated. Check the simulator, then delete\n${file}\n` +
            'to allow input again.'
        assert.equal(await pwsh(`Get-WmpQuarantineFile -Output ${literal(output)}`), file)
        assert.equal(await pwsh(`Get-WmpQuarantineFile -Output ${literal('Hinge 180°, open')}`), null)
        assert.equal(await pwsh("Get-WmpQuarantineFile -Output ''"), null)
        for (const other of [
            '/var/folders/m6/abc/T/axe-hid-502/../../important.json',
            '/Users/claudius/Library/settings.json',
            '/var/folders/m6/abc/T/axe-hid-502/9b4ab56ca01812fe-c8f1808a8cb74f3d-v3.sock.lock',
        ]) {
            const named = await pwsh(`Get-WmpQuarantineFile -Output ${literal(`then delete\n${other}\n`)}`)
            assert.equal(named, null, other)
        }
    })

    test('tells a completed touch from one AXe stopped or quarantined', async () => {
        const file = '/var/folders/m6/abc/T/axe-hid-502/9b4ab56ca01812fe-c8f1808a8cb74f3d-v3.sock.quarantine.json'
        const result = (error, quarantine) =>
            JSON.stringify({
                command: 'tap',
                data: { result: { outcome: 'failedNoReplay', ...(quarantine ? { quarantine } : {}) } },
                didError: true,
                error,
                schema: 'axe.output.command-result',
            })
        const touch = (output) => pwsh(`ConvertFrom-WmpTouchResult -Output ${literal(output)}`)

        assert.deepEqual(await touch(JSON.stringify({ command: 'tap', data: {}, didError: false })), {
            Outcome: 'Completed',
            Code: null,
            Quarantine: null,
        })
        assert.deepEqual(await touch(result({ code: 'inputFailed', message: 'Input stopped.' })), {
            Outcome: 'Failed',
            Code: 'inputFailed',
            Quarantine: null,
        })
        // AXe escapes the slashes of the path in its JSON.
        const quarantined = result(
            { code: 'quarantined', message: 'Device input is quarantined; nothing was sent.' },
            { persisted: true, recordPath: file },
        ).replaceAll('/', '\\/')
        assert.deepEqual(await touch(`Warning: slow\n${quarantined}`), {
            Outcome: 'Quarantined',
            Code: 'quarantined',
            Quarantine: file,
        })
        // A touch AXe could not confirm as released: the same lock, the same steps to lift it.
        assert.deepEqual(await touch(result({ code: 'cleanupUncertain' }, { persisted: true, recordPath: file })), {
            Outcome: 'Quarantined',
            Code: 'cleanupUncertain',
            Quarantine: file,
        })
        assert.equal((await touch(result({ code: 'cleanupUncertain' }))).Outcome, 'Unknown')
        const elsewhere = result({ code: 'quarantined' }, { recordPath: '/Users/claudius/settings.json' })
        assert.equal((await touch(elsewhere)).Outcome, 'Unknown')
        assert.deepEqual(await touch(result({ code: 'notBooted' })), {
            Outcome: 'Unknown',
            Code: 'notBooted',
            Quarantine: null,
        })
        assert.equal((await touch('Error: The input was refused. No input was sent.')).Outcome, 'Unknown')
        assert.equal((await touch('')).Outcome, 'Unknown')
    })
})
