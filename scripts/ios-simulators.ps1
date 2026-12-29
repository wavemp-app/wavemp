#Requires -Version 7.2
<#
.SYNOPSIS
Checks the web app in the iOS simulators of the Mac mini, also as installed Home Screen web app.

.DESCRIPTION
Drives the three fixed simulators of the Mac mini (WMP iPhone 18 Pro, WMP iPhone Duo, WMP iPad Pro 13) over
SSH with xcrun simctl and AXe. The development build stays on 127.0.0.1 of this computer; a reverse SSH
tunnel makes it reachable as http://localhost:<port> on the Mac only (a secure context, so the service
worker and Add to Home Screen work). See "iOS simulators" in the README.

Commands:
  homescreen   One run: Home Screen screenshots of the development build on all three simulators (or
               -Device), in standalone mode; on the iPhone Duo of the outer (folded) and the inner
               (unfolded) screen. Each theme of -Theme after a fresh launch of the app; then, in the running
               app, each theme of -SwitchTheme (every shipped theme in each of its variants by default) right
               after it was chosen on the settings page (on the iPad the app then starts once more by itself,
               so its status bar follows). With -Player also the full-screen
               player after each of these changes, open and closed again. With -Fullscreen also the video and
               the visualization in full screen on every screen, with their controls hidden and shown. With
               -ProfileSelection also the
               profile selection in the default theme of the app, after "Switch profile" and after a fresh
               launch on it. Shuts the simulators down afterwards, also after an error, and removes the
               tunnel, the Home Screen app and the profile of the run.
  boot         Boots -Device.
  shutdown     Shuts -Device down (all three without -Device) and stops the tunnel of -Port.
  open         Starts the tunnel of -Port (if not running) and opens -Url (a path of the development build,
               default /) in Safari of -Device.
  screenshot   Saves a screenshot of -Device to -Path.
  tap          Taps -X/-Y (points), or the element with -Id or -Label (native or on the web page).
  add-to-home  Adds the page open in Safari of -Device to its Home Screen as web app.
  launch       Starts the Home Screen app -AppName (default WaveMP) on -Device.
  remove-app   Removes the Home Screen app -AppName from -Device.
  fold         Folds (-State closed) or unfolds (-State open) the iPhone Duo and turns the screen upright.

.EXAMPLE
pwsh scripts/ios-simulators.ps1 homescreen

.EXAMPLE
pwsh scripts/ios-simulators.ps1 open -Device 'WMP iPad Pro 13' -Url /settings
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory, Position = 0)]
    [ValidateSet('homescreen', 'boot', 'shutdown', 'open', 'screenshot', 'tap', 'add-to-home', 'launch',
        'remove-app', 'fold')]
    [string] $Command,

    # Name, slug or UDID of a simulator; all three for homescreen and shutdown if left out.
    [string[]] $Device,

    # Port of the development build on 127.0.0.1 (WAVEMP_PORT of the environment or .env, otherwise 8080).
    [int] $Port,

    # SSH destination of the Mac (WAVEMP_IOS_MAC of the environment or .env, otherwise claudius@192.168.0.65).
    [string] $MacHost,

    # homescreen: themes photographed after a fresh launch, as <theme id>:light or <theme id>:dark.
    [string[]] $Theme = @('daylight:light', 'midnight:dark'),

    # homescreen: themes chosen in the running app one after the other and photographed right after the
    # change (<theme id>:light or <theme id>:dark); every shipped theme and variant if left out, none with 'none'.
    [string[]] $SwitchTheme,

    # homescreen: after each change of -SwitchTheme also open the full-screen player (the run saves a song in
    # the queue of its profile), photograph it, close it and photograph the app again (phones only).
    [switch] $Player,

    # homescreen: also photograph the video and the visualization in full screen on every screen (the run saves
    # a song with a video in the queue of its profile), with the controls of the full screen hidden and shown.
    [switch] $Fullscreen,

    # homescreen: also photograph the profile selection, in each variant of the default theme of the app, right
    # after "Switch profile" and after a fresh launch on it, before the changes of -SwitchTheme.
    [switch] $ProfileSelection,

    # homescreen: folder of the screenshots (default screenshots/ios/<time>, ignored by Git).
    [string] $OutputFolder,

    # homescreen: also write copies scaled to -EvidenceWidth pixels into this folder (for the screenshots
    # branch).
    [string] $EvidenceFolder,
    [int] $EvidenceWidth = 600,

    # homescreen: name of the profile the run creates and removes again.
    [string] $ProfileName = 'iOS check',

    # homescreen: PIN of the built-in admin, if it has one (ADMIN_PIN).
    [string] $AdminPin = $env:ADMIN_PIN,

    [string] $Url = '/',
    [string] $Path,
    [Nullable[double]] $X,
    [Nullable[double]] $Y,
    [string] $Label,
    [string] $Id,
    [string] $AppName = 'WaveMP',
    [ValidateSet('open', 'closed')] [string] $State = 'open'
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
Import-Module (Join-Path $PSScriptRoot 'IosSimulators.psm1') -Force

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$outputRoot = Join-Path $repositoryRoot 'screenshots/ios'

# A setting from the environment, otherwise from the .env of the repository (as docker compose reads it).
function Get-Setting {
    param([string] $Name)

    $value = [Environment]::GetEnvironmentVariable($Name)
    if ($value) {
        return $value
    }
    $envFile = Join-Path $repositoryRoot '.env'
    if (-not (Test-Path $envFile)) {
        return $null
    }
    $pattern = '^\s*' + [regex]::Escape($Name) + '\s*=\s*(?<value>\S+)\s*$'
    $line = Get-Content $envFile | Where-Object { $_ -match $pattern } | Select-Object -Last 1
    if (-not $line -or $line -notmatch $pattern) {
        return $null
    }
    return $Matches.value.Trim('"', "'")
}

if (-not $Port) {
    $Port = [int]((Get-Setting -Name 'WAVEMP_PORT') ?? 8080)
}
$MacHost = $MacHost ? $MacHost : (Get-Setting -Name 'WAVEMP_IOS_MAC')
if ($MacHost) {
    Set-WmpMacHost -MacHost $MacHost
}

$simulators = $Device ? @($Device | ForEach-Object { Get-WmpSimulator -Name $_ }) : @(Get-WmpSimulator)

function Get-SingleSimulator {
    if ($simulators.Count -ne 1) {
        throw "The command '$Command' needs exactly one -Device."
    }
    return $simulators[0]
}

switch ($Command) {
    'homescreen' {
        $themes = @($Theme | ForEach-Object { ConvertTo-WmpThemeSpec -Spec $_ })
        $registry = Get-Content -Raw (Join-Path $repositoryRoot 'source/WaveMP.Web/src/themes/themes.ts')
        $shipped = Get-WmpShippedTheme -Registry $registry
        # @(): an if that yields no theme ('none') leaves $null, whose Count the strict module cannot read.
        $switchThemes = @(if ($SwitchTheme -and $SwitchTheme -contains 'none') {
            @()
        } elseif ($SwitchTheme) {
            @($SwitchTheme | ForEach-Object {
                    $spec = ConvertTo-WmpThemeSpec -Spec $_
                    $found = $shipped | Where-Object { $_.Id -eq $spec.Id -and $_.Variant -eq $spec.Variant }
                    if (-not $found) {
                        throw "'$_' is no shipped theme and variant."
                    }
                    $found
                })
        } else {
            $shipped
        })
        $defaultTheme = Get-WmpDefaultThemeId -Registry $registry
        $profileSelectionThemes = $ProfileSelection ? @($shipped | Where-Object Id -eq $defaultTheme) : @()
        if (-not $OutputFolder) {
            $OutputFolder = Join-Path $outputRoot (Get-Date -Format 'yyyyMMdd-HHmmss')
        }
        $files = Invoke-WmpHomeScreenRun -Port $Port -Simulators $simulators -Themes $themes `
            -SwitchThemes $switchThemes `
            -OutputFolder $OutputFolder -OutputRoot $outputRoot -EvidenceFolder $EvidenceFolder `
            -EvidenceWidth ($EvidenceFolder ? $EvidenceWidth : 0) -AppName $AppName -ProfileName $ProfileName `
            -AdminPin $AdminPin -Player:$Player -Fullscreen:$Fullscreen -ProfileSelectionThemes $profileSelectionThemes
        Write-Host "Screenshots ($($files.Count)) in $OutputFolder"
    }
    'boot' {
        Start-WmpSimulator -Simulator (Get-SingleSimulator)
    }
    'shutdown' {
        try {
            foreach ($simulator in $simulators) {
                Stop-WmpSimulator -Simulator $simulator
            }
        } finally {
            Stop-WmpTunnel -Port $Port -OutputRoot $outputRoot
        }
    }
    'open' {
        $simulator = Get-SingleSimulator
        Test-WmpDevBuild -Port $Port | Out-Null
        Start-WmpTunnel -Port $Port -OutputRoot $outputRoot | Out-Null
        $target = $Url -match '^https?://' ? $Url : "http://localhost:$Port/$($Url.TrimStart('/'))"
        Open-WmpUrl -Simulator $simulator -Url $target
    }
    'screenshot' {
        if (-not $Path) {
            throw 'screenshot needs -Path.'
        }
        Save-WmpScreenshot -Simulator (Get-SingleSimulator) -Path $Path
    }
    'tap' {
        Invoke-WmpTap -Simulator (Get-SingleSimulator) -X $X -Y $Y -Label $Label -Id $Id
    }
    'add-to-home' {
        Add-WmpToHomeScreen -Simulator (Get-SingleSimulator)
    }
    'launch' {
        Start-WmpHomeScreenApp -Simulator (Get-SingleSimulator) -AppName $AppName
    }
    'remove-app' {
        Remove-WmpHomeScreenApp -Simulator (Get-SingleSimulator) -AppName $AppName
    }
    'fold' {
        Set-WmpFold -Simulator (Get-SingleSimulator) -State $State
    }
}
