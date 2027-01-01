# Helpers of scripts/ios-simulators.ps1: drive the iOS simulators of the Mac mini over SSH to check the web
# app, also as installed Home Screen web app (standalone mode). See "iOS simulators" in the README.
#
# The functions in the first part are pure (no SSH, no files) and covered by scripts/ios-simulators.test.mjs;
# the second part talks to the Mac (xcrun simctl, AXe) and to the development build.

Set-StrictMode -Version 3.0

# ---------------------------------------------------------------------------------------------------------
# Configuration
# ---------------------------------------------------------------------------------------------------------

# The three fixed simulators of the Mac mini. They are never created, erased or deleted by this script.
# Displays: the screens a run photographs; the iPhone Duo is a foldable with an outer screen (closed) and
# an inner screen (open).
$script:Simulators = @(
    [pscustomobject]@{
        Name = 'WMP iPhone 18 Pro'
        Udid = '0A2FCF82-BCCB-4F92-B013-E6721A458146'
        Slug = 'iphone-18-pro'
        Displays = @([pscustomobject]@{ Slug = ''; Fold = $null })
    }
    [pscustomobject]@{
        Name = 'WMP iPhone Duo'
        Udid = '96630026-8FE4-43B0-A350-78173916D28D'
        Slug = 'iphone-duo'
        Displays = @(
            [pscustomobject]@{ Slug = 'outer'; Fold = 'closed' }
            [pscustomobject]@{ Slug = 'inner'; Fold = 'open' }
        )
    }
    [pscustomobject]@{
        Name = 'WMP iPad Pro 13'
        Udid = '49FA33F0-464A-441C-A101-A5F984D75249'
        Slug = 'ipad-pro-13'
        Displays = @([pscustomobject]@{ Slug = ''; Fold = $null })
    }
)

# Labels of system controls that have no stable identifier, in the languages the simulators may use.
$script:SystemLabels = @{
    AddToHomeScreen = @('Add to Home Screen', 'Zum Home-Bildschirm')
    ShowMore = @('Show More', 'Mehr anzeigen')
    OpenAsWebApp = @('Open as Web App', 'Als Web-App öffnen')
    ConfirmDelete = @('Delete', 'Löschen')
}

# Labels of the web app in English (the profile of a run uses the language of the simulator, English).
$script:AppLabels = @{
    ProfileMenu = 'Profile: {0}'
    Settings = 'Settings'
    Appearance = @{ light = 'Light'; dark = 'Dark' }
    OpenPlayer = 'Open player'
    ClosePlayer = 'Close player'
    SwitchProfile = 'Switch profile'
    Fullscreen = 'Full screen'
    ExitFullscreen = 'Exit full screen'
    Play = 'Play'
    NowPlaying = 'Now Playing'
    Pause = 'Pause'
}

# The visualization of the full-screen screenshots (Save-WmpFullscreenScreenshot), at the quality Low: the
# simulators draw Milkdrop slowly at the higher levels until Auto has stepped down, and meanwhile the
# accessibility snapshots of the page wait so long that the song can end before the run taps the full screen.
$script:FullscreenVisualization = @{
    module = 'Milkdrop'
    preset = 'Flexi + stahlregen - jelly showoff parade'
    autoChange = $false
    quality = 'Low'
}

# Identifiers of system controls (the same in every language).
$script:SystemIds = @{
    ShareButton = 'ShareButton'
    MoreMenuButton = 'MoreMenuButton'
    AddButton = 'AddToHomeScreenAddButton'
    DeleteApp = 'com.apple.springboardhome.application-shortcut-item.delete-app'
}

# ---------------------------------------------------------------------------------------------------------
# Pure helpers (unit tested)
# ---------------------------------------------------------------------------------------------------------

<#
.SYNOPSIS
The fixed simulators, or the one whose name, slug or UDID matches (case-insensitive).
#>
function Get-WmpSimulator {
    param([string] $Name)

    if (-not $Name) {
        return $script:Simulators
    }
    $found = @($script:Simulators | Where-Object {
            $_.Name -eq $Name -or $_.Slug -eq $Name -or $_.Udid -eq $Name
        })
    if ($found.Count -ne 1) {
        $known = ($script:Simulators | ForEach-Object { "'$($_.Name)'" }) -join ', '
        throw "Unknown simulator '$Name'. Known simulators: $known."
    }
    return $found[0]
}

<#
.SYNOPSIS
Flattens the accessibility tree of `axe describe-ui` (JSON) into a list of elements with their frames.
.DESCRIPTION
Frames of a remote view (share sheet, Add to Home Screen) are relative to that view; pass its origin as
offset to get screen coordinates. Every element keeps the number of its children, so hosts of remote views
(leaf groups) can be told apart.
#>
function ConvertTo-WmpAxElement {
    param(
        [Parameter(Mandatory)] [AllowEmptyString()] [string] $Json,
        [double] $OffsetX = 0,
        [double] $OffsetY = 0
    )

    if (-not $Json.Trim()) {
        return @()
    }
    $root = $Json | ConvertFrom-Json -Depth 200
    $elements = [System.Collections.Generic.List[object]]::new()
    $visit = {
        param($node, [int] $depth)
        if ($node -is [array]) {
            foreach ($item in $node) {
                & $visit $item $depth
            }
            return
        }
        if ($null -eq $node -or $node -isnot [pscustomobject]) {
            return
        }
        $frame = $node.PSObject.Properties['frame']?.Value
        $children = @($node.PSObject.Properties['children']?.Value | Where-Object { $null -ne $_ })
        $elements.Add([pscustomobject]@{
                Type = [string]$node.PSObject.Properties['type']?.Value
                Label = [string]$node.PSObject.Properties['AXLabel']?.Value
                Id = [string]$node.PSObject.Properties['AXUniqueId']?.Value
                Value = [string]$node.PSObject.Properties['AXValue']?.Value
                X = $frame ? [double]$frame.x + $OffsetX : 0.0
                Y = $frame ? [double]$frame.y + $OffsetY : 0.0
                Width = $frame ? [double]$frame.width : 0.0
                Height = $frame ? [double]$frame.height : 0.0
                ChildCount = $children.Count
                Depth = $depth
            })
        foreach ($child in $children) {
            & $visit $child ($depth + 1)
        }
    }
    & $visit $root 0
    return $elements.ToArray()
}

<#
.SYNOPSIS
The first element with one of the labels or identifiers (and the type, if given) that has a size.
.PARAMETER OnScreen
Only elements whose centre lies on the screen (for example icons of the visible Home Screen page).
#>
function Find-WmpAxElement {
    param(
        [object[]] $Elements,
        [string[]] $Label = @(),
        [string[]] $Id = @(),
        [string] $Type,
        [switch] $OnScreen,
        [double] $ScreenWidth = 0,
        [double] $ScreenHeight = 0
    )

    foreach ($element in $Elements) {
        # Safari adds a state to some identifiers, such as MoreMenuButton?availabilityIndicator=translation.
        $baseId = $element.Id -replace '\?.*$', ''
        $matchesName = ($Label -and $Label -ccontains $element.Label) -or ($Id -and $Id -ccontains $baseId)
        if (-not $matchesName) {
            continue
        }
        if ($Type -and $element.Type -ne $Type) {
            continue
        }
        if ($element.Width -le 0 -or $element.Height -le 0) {
            continue
        }
        if ($OnScreen -and -not (Test-WmpOnScreen -Element $element -Width $ScreenWidth -Height $ScreenHeight)) {
            continue
        }
        return $element
    }
    return $null
}

<# .SYNOPSIS The centre of an element in points, rounded for `axe tap`. #>
function Get-WmpAxCenter {
    param([Parameter(Mandatory)] $Element)

    return [pscustomobject]@{
        X = [math]::Round($Element.X + $Element.Width / 2)
        Y = [math]::Round($Element.Y + $Element.Height / 2)
    }
}

<#
.SYNOPSIS
    Points that must all hit an element found in a remote view before it is tapped: its centre and two points a
    quarter inside from opposite corners. The frames of a remote view are relative to its host, and nested hosts
    can be shifted by less than the height of a button: the centre alone may still hit with the wrong origin.
#>
function Get-WmpVerifyPoint {
    param([Parameter(Mandatory)] $Element)

    $points = foreach ($share in 0.5, 0.25, 0.75) {
        [pscustomobject]@{
            X = [math]::Round($Element.X + $Element.Width * $share)
            Y = [math]::Round($Element.Y + $Element.Height * $share)
        }
    }
    return @($points)
}

<# .SYNOPSIS Whether the centre of an element lies on a screen of the given size. #>
function Test-WmpOnScreen {
    param([Parameter(Mandatory)] $Element, [double] $Width, [double] $Height)

    $center = Get-WmpAxCenter -Element $Element
    return $center.X -ge 0 -and $center.X -lt $Width -and $center.Y -ge 0 -and $center.Y -lt $Height
}

<#
.SYNOPSIS
The hosts of remote views in a tree, clipped to the screen: groups whose identifier names a remote view
(the share sheet ShareSheet.RemoteContainerView, the sheet AddToHomeScreenView) first, then other groups
with an identifier and a size but no children, the topmost (last) first. Regions that only dismiss a
popover hold no remote view and are left out.
#>
function Get-WmpRemoteHost {
    param(
        [object[]] $Elements,
        [double] $ScreenWidth = [double]::MaxValue,
        [double] $ScreenHeight = [double]::MaxValue
    )

    $named = [System.Collections.Generic.List[object]]::new()
    $leaves = [System.Collections.Generic.List[object]]::new()
    foreach ($element in $Elements) {
        if ($element.Type -ne 'Group' -or -not $element.Id -or $element.Id -match 'Dismiss') {
            continue
        }
        $left = [math]::Max(0, $element.X)
        $top = [math]::Max(0, $element.Y)
        $width = [math]::Min($ScreenWidth, $element.X + $element.Width) - $left
        $height = [math]::Min($ScreenHeight, $element.Y + $element.Height) - $top
        if ($width -le 0 -or $height -le 0) {
            continue
        }
        $region = [pscustomobject]@{ Id = $element.Id; X = $left; Y = $top; Width = $width; Height = $height }
        if ($element.Id -match 'Remote|AddToHomeScreenView') {
            $named.Insert(0, $region)
        } elseif ($element.ChildCount -eq 0) {
            $leaves.Insert(0, $region)
        }
    }
    return @($named) + @($leaves)
}

<#
.SYNOPSIS
The grid of a probe inside a frame, in whole points: the centre, then the rows from the top, 'Step' apart.
#>
function Get-WmpProbeGrid {
    param(
        [Parameter(Mandatory)] [double] $X,
        [Parameter(Mandatory)] [double] $Y,
        [Parameter(Mandatory)] [double] $Width,
        [Parameter(Mandatory)] [double] $Height,
        [int] $Step = 40
    )

    $half = [int][math]::Floor($Step / 2)
    return [pscustomobject]@{
        CenterX = [int][math]::Round($X + $Width / 2)
        CenterY = [int][math]::Round($Y + $Height / 2)
        FirstX = [int][math]::Ceiling($X) + $half
        LastX = [int][math]::Floor($X + $Width) - 1
        FirstY = [int][math]::Ceiling($Y) + $half
        LastY = [int][math]::Floor($Y + $Height) - 1
        Step = $Step
    }
}

<#
.SYNOPSIS
A zsh command for the Mac that probes a grid (Get-WmpProbeGrid) until the description at a point holds
one of the labels or identifiers, prints the point ('#x,y') and that description and exits with 0 (3 if no
point holds it). The grid is expanded on the Mac, so the command stays short on any screen.
#>
function Get-WmpProbeCommand {
    param(
        [Parameter(Mandatory)] [string] $Udid,
        [Parameter(Mandatory)] $Grid,
        [string[]] $Label = @(),
        [string[]] $Id = @()
    )

    $needles = @($Label | ForEach-Object { '"AXLabel" : "{0}"' -f $_ }) +
    @($Id | ForEach-Object { '"AXUniqueId" : "{0}' -f $_ })
    if (-not $needles) {
        throw 'A probe needs at least one label or identifier.'
    }
    foreach ($text in @($Label) + @($Id) + @($Udid)) {
        if ($text -match "[`'\\]") {
            throw "Labels and identifiers must not contain quotes or backslashes: $text"
        }
    }
    $patterns = ($needles | ForEach-Object { "-e '$_'" }) -join ' '
    $g = $Grid
    $rows = "$($g.CenterX),$($g.CenterY) {$($g.FirstY)..$($g.LastY)..$($g.Step)}"
    $columns = "{$($g.FirstX)..$($g.LastX)..$($g.Step)}"
    return (
        "for r in $rows; do " +
        "if [[ `$r == *,* ]]; then ps=(`$r); else ps=($columns,`$r); fi; " +
        'for p in $ps; do ' +
        "o=`$(axe describe-ui --point `$p --udid $Udid --minimal-keys 2>/dev/null) || continue; " +
        "if print -r -- `"`$o`" | grep -qF $patterns; then " +
        "print -r -- `"#`$p`"; print -r -- `"`$o`"; exit 0; fi; " +
        'done; done; exit 3'
    )
}

<#
.SYNOPSIS
Reads the output of a probe (Get-WmpProbeCommand): the point that matched (first line, '#x,y') and the
description of the element there.
#>
function ConvertFrom-WmpProbeOutput {
    param([Parameter(Mandatory)] [AllowEmptyString()] [string] $Output)

    $lines = $Output -split "`r?`n", 2
    if ($lines.Count -lt 2 -or $lines[0] -notmatch '^#(?<x>-?\d+(\.\d+)?),(?<y>-?\d+(\.\d+)?)$') {
        return $null
    }
    return [pscustomobject]@{ X = [double]$Matches.x; Y = [double]$Matches.y; Json = $lines[1] }
}

<#
.SYNOPSIS
Possible origins of the remote view a probe at a point looked into: the origins of the elements of the
screen that contain the point, the innermost first, then the origin of the screen.
.DESCRIPTION
The frames in the description of a remote view are relative to its host. Which element hosts it is not
told, so every candidate is checked with a second probe (Test-WmpProbeHit).
#>
function Get-WmpCandidateOrigin {
    param([object[]] $Elements, [Parameter(Mandatory)] [double] $X, [Parameter(Mandatory)] [double] $Y)

    $origins = [System.Collections.Generic.List[object]]::new()
    $containing = @($Elements | Where-Object {
            $_.Width -gt 0 -and $_.Height -gt 0 -and $X -ge $_.X -and $X -lt $_.X + $_.Width -and
            $Y -ge $_.Y -and $Y -lt $_.Y + $_.Height
        } | Sort-Object -Property Depth -Descending -Stable)
    foreach ($element in @($containing) + @([pscustomobject]@{ X = 0.0; Y = 0.0 })) {
        if (-not ($origins | Where-Object { $_.X -eq $element.X -and $_.Y -eq $element.Y })) {
            $origins.Add([pscustomobject]@{ X = [double]$element.X; Y = [double]$element.Y })
        }
    }
    return $origins.ToArray()
}

<#
.SYNOPSIS
Whether the description at the centre of a found element (with the frames relative to the remote view)
shows that element: its first element is the element itself or lies inside it.
#>
function Test-WmpProbeHit {
    param([object[]] $Hit, [Parameter(Mandatory)] $Element)

    $root = $Hit | Select-Object -First 1
    if (-not $root) {
        return $false
    }
    $same = [math]::Abs($root.X - $Element.X) -lt 1 -and [math]::Abs($root.Y - $Element.Y) -lt 1 -and
    [math]::Abs($root.Width - $Element.Width) -lt 1 -and [math]::Abs($root.Height - $Element.Height) -lt 1
    $inside = $root.X -ge $Element.X - 1 -and $root.Y -ge $Element.Y - 1 -and
    $root.X + $root.Width -le $Element.X + $Element.Width + 1 -and
    $root.Y + $root.Height -le $Element.Y + $Element.Height + 1
    return $same -or $inside
}

<#
.SYNOPSIS
Reads the snapshot of `axe describe-ui --agent --web`: its id and the rows (ref, action, role, label,
value) that the agent commands act on.
#>
function ConvertFrom-WmpAgentSnapshot {
    param([Parameter(Mandatory)] [string] $Json)

    $result = $Json | ConvertFrom-Json -Depth 50
    $capture = $result.data.capture
    $rows = foreach ($row in @($capture.rows)) {
        $parts = ([string]$row).Split('|')
        [pscustomobject]@{
            Ref = $parts[0]
            Action = $parts.Count -gt 1 ? $parts[1] : ''
            Role = $parts.Count -gt 2 ? $parts[2] : ''
            Label = $parts.Count -gt 3 ? $parts[3] : ''
            Value = $parts.Count -gt 4 ? ($parts[4..($parts.Count - 1)] -join '|') : ''
        }
    }
    return [pscustomobject]@{ SnapshotId = [string]$capture.snapshotID; Rows = @($rows) }
}

<#
.SYNOPSIS
Arguments of the reverse tunnel: the Mac forwards its port on localhost (127.0.0.1 only, never a LAN
address) to the same port on 127.0.0.1 of this computer.
#>
function Get-WmpTunnelArgument {
    param([Parameter(Mandatory)] [string] $MacHost, [Parameter(Mandatory)] [int] $Port)

    if ($Port -lt 1 -or $Port -gt 65535) {
        throw "Invalid port: $Port"
    }
    return @(
        '-N'
        '-o', 'BatchMode=yes'
        '-o', 'ExitOnForwardFailure=yes'
        '-o', 'ServerAliveInterval=15'
        '-R', "127.0.0.1:${Port}:127.0.0.1:${Port}"
        $MacHost
    )
}

<#
.SYNOPSIS
Whether a listening socket of `netstat -an` on the Mac for the port is bound to localhost only.
.OUTPUTS
$true if every listening line for the port is on 127.0.0.1 or ::1, $false if one is on any other address,
$null if none listens.
#>
function Test-WmpLocalOnlyListener {
    param([AllowEmptyString()] [string] $Netstat, [Parameter(Mandatory)] [int] $Port)

    $addresses = foreach ($line in $Netstat -split "`r?`n") {
        $columns = $line.Trim() -split '\s+'
        if ($columns.Count -lt 6 -or $columns[-1] -ne 'LISTEN' -or $columns[0] -notlike 'tcp*') {
            continue
        }
        $local = $columns[3]
        $separator = $local.LastIndexOf('.')
        if ($separator -lt 0 -or $local.Substring($separator + 1) -ne [string]$Port) {
            continue
        }
        $local.Substring(0, $separator)
    }
    if (-not $addresses) {
        return $null
    }
    return -not ($addresses | Where-Object { $_ -notin @('127.0.0.1', '::1') })
}

<# .SYNOPSIS Reads a theme of a run, 'id:light' or 'id:dark' (the variant the screenshot shows). #>
function ConvertTo-WmpThemeSpec {
    param([Parameter(Mandatory)] [string] $Spec)

    if ($Spec -notmatch '^(?<id>[a-z0-9]+(-[a-z0-9]+)*):(?<variant>light|dark)$') {
        throw "Invalid theme '$Spec': expected <theme id>:light or <theme id>:dark, for example daylight:light."
    }
    return [pscustomobject]@{ Id = $Matches.id; Variant = $Matches.variant }
}

<#
.SYNOPSIS
The shipped themes and their variants, read from the registry of the web app (builtIn('<id>', '<name>',
['light', 'dark']) in src/themes/themes.ts): one entry per theme and variant, with the name of the theme and
whether it has both variants (then the settings page asks for the appearance).
#>
function Get-WmpShippedTheme {
    param([Parameter(Mandatory)] [string] $Registry)

    $pattern = "builtIn\('(?<id>[a-z0-9-]+)', '(?<name>[^']+)', \[(?<variants>[^\]]+)\]\)"
    $themes = foreach ($match in [regex]::Matches($Registry, $pattern)) {
        $variants = @([regex]::Matches($match.Groups['variants'].Value, "'(light|dark)'") |
                ForEach-Object { $_.Groups[1].Value })
        foreach ($variant in $variants) {
            [pscustomobject]@{
                Id = $match.Groups['id'].Value
                Name = $match.Groups['name'].Value
                Variant = $variant
                BothVariants = $variants.Count -gt 1
            }
        }
    }
    if (-not $themes) {
        throw 'No shipped themes found in the registry of the web app.'
    }
    return @($themes)
}

<#
.SYNOPSIS
File name of a screenshot:
<device>[-<display>][-switch][-profiles]-<theme>-<light|dark>[-player|-closed].png, of the full screen
<device>[-<display>]-fullscreen-<video|visualization>[-controls]-<theme>-<light|dark>.png.
#>
function Get-WmpScreenshotName {
    param(
        [Parameter(Mandatory)] $Simulator,
        $Display,
        [Parameter(Mandatory)] [string] $Theme,
        [Parameter(Mandatory)] [string] $Variant,
        # A screenshot right after the theme was changed in the running app (no new launch).
        [switch] $Switched,
        # The full-screen player open ('player') or closed again ('closed') after such a change.
        [ValidateSet('', 'player', 'closed')] [string] $Player = '',
        # The profile selection instead of the app.
        [switch] $ProfileSelection,
        # The video or the visualization in full screen, with its controls shown (-Controls) or hidden.
        [ValidateSet('', 'video', 'visualization')] [string] $Fullscreen = '',
        [switch] $Controls
    )

    $device = $Display -and $Display.Slug ? "$($Simulator.Slug)-$($Display.Slug)" : $Simulator.Slug
    if ($Fullscreen) {
        $shown = $Controls ? '-controls' : ''
        return "$device-fullscreen-$Fullscreen$shown-$Theme-$Variant.png"
    }
    $kind = $Switched ? '-switch' : ''
    $page = $ProfileSelection ? '-profiles' : ''
    $moment = $Player ? "-$Player" : ''
    return "$device$kind$page-$Theme-$Variant$moment.png"
}

<#
.SYNOPSIS
Id of the theme the app shows before a profile is selected (defaultThemeId in src/themes/themes.ts): the theme
of the profile selection, in the light or dark variant of the device.
#>
function Get-WmpDefaultThemeId {
    param([Parameter(Mandatory)] [string] $Registry)

    if ($Registry -notmatch "export const defaultThemeId: ThemeId = '(?<id>[a-z0-9-]+)'") {
        throw 'No default theme found in the registry of the web app.'
    }
    return $Matches.id
}

<#
.SYNOPSIS
The control of a web snapshot with the label, or the first one whose label starts with -Prefix, or $null.
#>
function Find-WmpWebRow {
    param([object[]] $Rows, [string] $Label, [string] $Prefix)

    foreach ($row in @($Rows)) {
        if (-not $row -or -not $row.PSObject.Properties['Ref'] -or $row.Ref -notlike 'w*') {
            continue
        }
        if (($Label -and $row.Label -ceq $Label) -or ($Prefix -and $row.Label.StartsWith($Prefix, 'Ordinal'))) {
            return $row
        }
    }
    return $null
}

<#
.SYNOPSIS
Where a control of a web snapshot likely lies: 1 near the top of the screen, -1 near the bottom. The snapshot
lists the controls on screen in the order of the page, so one in its first half lies nearer the top.
#>
function Get-WmpWebRowSide {
    param([Parameter(Mandatory)] [object[]] $Rows, [Parameter(Mandatory)] $Row)

    $index = 0
    while ($index -lt $Rows.Count -and $Rows[$index].Ref -ne $Row.Ref) {
        $index++
    }
    return $index -lt $Rows.Count / 2 ? 1 : -1
}

<#
.SYNOPSIS
How far to move the web page (in points, a positive distance moves it down) the -Missed-th time in a row that
the snapshot lists a control no point of the probe finds.
.DESCRIPTION
Such a control lies between two points of the probe, or under a bar of the app (header, mini player, tab bar),
which the snapshot lists as well. So the page goes half a step of the probe off the place where the control was
first missed, then a quarter of the screen towards -Side (1 if the control likely lies near the top, where the
page moving down brings it into view), then half a step and a quarter of the screen the other way, and again.
No move is longer than a third of the screen.
#>
function Get-WmpMissedSwipe {
    param(
        [Parameter(Mandatory)] [int] $Missed,
        [Parameter(Mandatory)] [ValidateSet(1, -1)] [int] $Side,
        [Parameter(Mandatory)] [double] $Step,
        [Parameter(Mandatory)] [double] $Height
    )

    # In parentheses: the comma binds more closely than * and /.
    $offsets = @(($Step / 2), ($Side * $Height / 4), (-$Step / 2), (-$Side * $Height / 4))
    $previous = $Missed -eq 0 ? 0 : $offsets[($Missed - 1) % 4]
    return $offsets[$Missed % 4] - $previous
}

<#
.SYNOPSIS
Which way to swipe the Home Screen so that an icon on another page comes into view: 'left' if it lies to
the right of the screen, 'right' if to the left, $null if it is on the screen.
#>
function Get-WmpPageSwipe {
    param([Parameter(Mandatory)] $Element, [Parameter(Mandatory)] [double] $ScreenWidth)

    $center = Get-WmpAxCenter -Element $Element
    if ($center.X -ge $ScreenWidth) {
        return 'left'
    }
    if ($center.X -lt 0) {
        return 'right'
    }
    return $null
}

<#
.SYNOPSIS
    The file AXe names when it blocks the input of a simulator (after a hinge move timed out, or a touch it could
    not confirm as released), or $null. Only a lock file in the folder of AXe is returned, so the script never
    deletes anything else.
#>
function Get-WmpQuarantineFile {
    param([AllowEmptyString()] [string] $Output)

    $pattern = '(?<path>/[\w./-]*/axe-hid-\d+/[0-9a-f]+-[0-9a-f]+-v\d+\.sock\.quarantine\.json)'
    $match = [regex]::Match($Output, $pattern)
    if (-not $match.Success -or $match.Groups['path'].Value -match '/\.\./') {
        return $null
    }
    return $match.Groups['path'].Value
}

<#
.SYNOPSIS
    The outcome of a touch of AXe from its result (`axe --output json`): Completed; Failed when AXe stopped it
    before its end (part of it may have been sent, AXe did not repeat it) or refused it; Quarantined with the
    lock file AXe names, when it could not confirm the touch was released and blocks all input of the simulator
    (codes quarantined and cleanupUncertain).
    Any other answer is Unknown, with its error code if it has one.
#>
function ConvertFrom-WmpTouchResult {
    param([AllowEmptyString()] [string] $Output)

    $line = @($Output -split "\r?\n" | Where-Object { $_.TrimStart().StartsWith('{') }) | Select-Object -First 1
    $result = $null
    if ($line) {
        try {
            $result = $line | ConvertFrom-Json -AsHashtable
        } catch {
            $result = $null
        }
    }
    # A member of the result, or $null where one on the way is missing.
    $member = {
        param($value, [string[]] $path)
        foreach ($key in $path) {
            $value = $value -is [System.Collections.IDictionary] ? $value[$key] : $null
        }
        return $value
    }
    $didError = & $member $result 'didError'
    if ($didError -isnot [bool]) {
        return [pscustomobject]@{ Outcome = 'Unknown'; Code = $null; Quarantine = $null }
    }
    if (-not $didError) {
        return [pscustomobject]@{ Outcome = 'Completed'; Code = $null; Quarantine = $null }
    }
    $code = & $member $result 'error', 'code'
    $code = $code ? [string]$code : $null
    $record = [string](& $member $result 'data', 'result', 'quarantine', 'recordPath')
    $quarantine = $record ? (Get-WmpQuarantineFile -Output $record) : $null
    $outcome = switch ($code) {
        { $_ -in 'quarantined', 'cleanupUncertain' } { $quarantine ? 'Quarantined' : 'Unknown' }
        { $_ -in 'inputFailed', 'rejectedBeforeInput', 'busy' } { 'Failed' }
        default { 'Unknown' }
    }
    return [pscustomobject]@{ Outcome = $outcome; Code = $code; Quarantine = $quarantine }
}

<#
.SYNOPSIS
    The name and size in points of the active screen from the output of `axe displays`, or $null.
#>
function ConvertFrom-WmpDisplayList {
    param([AllowEmptyString()] [string] $Output)

    $pattern = '(?m)^Active\s+(?<name>\S+)\s+(?<width>\d+(\.\d+)?)\s*[x×]\s*(?<height>\d+(\.\d+)?)\s*pt'
    $match = [regex]::Match($Output, $pattern)
    if (-not $match.Success) {
        return $null
    }
    $culture = [System.Globalization.CultureInfo]::InvariantCulture
    return [pscustomobject]@{
        Name = $match.Groups['name'].Value
        Width = [double]::Parse($match.Groups['width'].Value, $culture)
        Height = [double]::Parse($match.Groups['height'].Value, $culture)
    }
}
<# .SYNOPSIS Whether a screen of the given size (in points) is upright. #>
function Test-WmpPortrait {
    param([double] $Width, [double] $Height)

    return $Height -gt $Width
}

# ---------------------------------------------------------------------------------------------------------
# Mac, simulators and the development build
# ---------------------------------------------------------------------------------------------------------

$script:MacHost = 'claudius@192.168.0.65'
$script:SshOptions = @('-o', 'BatchMode=yes', '-o', 'ConnectTimeout=15')

<# .SYNOPSIS Sets the SSH destination of the Mac (user@host). #>
function Set-WmpMacHost {
    param([Parameter(Mandatory)] [string] $MacHost)

    $script:MacHost = $MacHost
}

<#
.SYNOPSIS
Runs a command on the Mac (zsh, with Homebrew on the PATH through ~/.zshenv) and returns its output.
#>
function Invoke-WmpMac {
    param([Parameter(Mandatory)] [string] $Command, [switch] $AllowFailure)

    # The Mac answers in UTF-8 (labels such as "Löschen"); the console of Windows would read it in its code page.
    [Console]::OutputEncoding = [System.Text.Encoding]::UTF8
    $output = & ssh @script:SshOptions $script:MacHost $Command 2>&1
    $code = $LASTEXITCODE
    $text = (@($output) | ForEach-Object { [string]$_ }) -join "`n"
    if ($code -ne 0 -and -not $AllowFailure) {
        throw "Command on the Mac failed with exit code ${code}: $Command`n$text"
    }
    return [pscustomobject]@{ ExitCode = $code; Output = $text }
}

<#
.SYNOPSIS
    Standard output of a command on the Mac, for JSON. Its error output is left out, and only shown in the error
    when the command fails.
#>
function Invoke-WmpMacJson {
    param([Parameter(Mandatory)] [string] $Command)

    $wrapped = 'e=$(mktemp); o=$(' + $Command + ' 2>"$e"); c=$?; [ $c -ne 0 ] && cat "$e" >&2; rm -f "$e"; ' +
        'printf ''%s\n'' "$o"; exit $c'
    return (Invoke-WmpMac -Command $wrapped).Output
}

<# .SYNOPSIS Retries a script block until it returns a value or the time runs out. #>
function Wait-WmpCondition {
    param(
        [Parameter(Mandatory)] [scriptblock] $Condition,
        [Parameter(Mandatory)] [string] $Description,
        [double] $TimeoutSeconds = 30,
        [double] $IntervalSeconds = 1
    )

    $deadline = [DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
    do {
        $value = & $Condition
        if ($value) {
            return $value
        }
        Start-Sleep -Milliseconds ([int]($IntervalSeconds * 1000))
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Timed out after $TimeoutSeconds s waiting for $Description."
}

<# .SYNOPSIS Checks that SSH to the Mac works and AXe is installed. #>
function Test-WmpMac {
    $result = Invoke-WmpMac -Command 'axe --version && xcrun simctl help >/dev/null' -AllowFailure
    if ($result.ExitCode -ne 0) {
        throw "The Mac $script:MacHost cannot be reached over SSH, or xcrun/AXe are missing:`n$($result.Output)"
    }
}

<# .SYNOPSIS Checks that the development build answers on 127.0.0.1 and listens on localhost only. #>
function Test-WmpDevBuild {
    param([Parameter(Mandatory)] [int] $Port)

    try {
        $health = Invoke-RestMethod -Uri "http://127.0.0.1:$Port/api/v1/health" -TimeoutSec 10
    } catch {
        throw "No development build answers on http://127.0.0.1:$Port (start it first, see the README)."
    }
    if (Get-Command Get-NetTCPConnection -ErrorAction SilentlyContinue) {
        $listeners = @(Get-NetTCPConnection -LocalPort $Port -State Listen -ErrorAction SilentlyContinue)
        $open = @($listeners | Where-Object { $_.LocalAddress -notin @('127.0.0.1', '::1') })
        if ($open) {
            $addresses = ($open | ForEach-Object LocalAddress | Sort-Object -Unique) -join ', '
            throw "Port $Port listens on $addresses, not only on 127.0.0.1. Publish the build on localhost only."
        }
    }
    return $health
}

function Get-WmpStateFolder {
    param([Parameter(Mandatory)] [string] $OutputRoot)

    $folder = Join-Path $OutputRoot '.state'
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    return $folder
}

<#
.SYNOPSIS
Starts the reverse tunnel in the background (or keeps a running one) and checks on the Mac that the port
answers and is bound to localhost only.
#>
function Start-WmpTunnel {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] [string] $OutputRoot)

    $state = Get-WmpStateFolder -OutputRoot $OutputRoot
    $pidFile = Join-Path $state "tunnel-$Port.pid"
    if (Test-Path $pidFile) {
        $process = Get-Process -Id ([int](Get-Content $pidFile -Raw)) -ErrorAction SilentlyContinue
        if ($process -and -not $process.HasExited) {
            return $process
        }
        Remove-Item $pidFile -Force
    }
    $log = Join-Path $state "tunnel-$Port.log"
    $arguments = Get-WmpTunnelArgument -MacHost $script:MacHost -Port $Port
    $process = Start-Process -FilePath 'ssh' -ArgumentList $arguments -PassThru -NoNewWindow `
        -RedirectStandardError $log -RedirectStandardOutput (Join-Path $state "tunnel-$Port.out")
    Set-Content -Path $pidFile -Value $process.Id
    try {
        $check = "curl -s -o /dev/null -w '%{http_code}' http://localhost:$Port/api/v1/health"
        Wait-WmpCondition -Description "the tunnel on port $Port" -TimeoutSeconds 20 -Condition {
            if ($process.HasExited) {
                throw "The tunnel ended: $(Get-Content $log -Raw -ErrorAction SilentlyContinue)"
            }
            (Invoke-WmpMac -Command $check -AllowFailure).Output -eq '200'
        } | Out-Null
        $netstat = (Invoke-WmpMac -Command 'netstat -an -p tcp; netstat -an -p tcp6 2>/dev/null' -AllowFailure).Output
        if (-not (Test-WmpLocalOnlyListener -Netstat $netstat -Port $Port)) {
            throw "Port $Port on the Mac is not bound to localhost only; the tunnel was stopped."
        }
    } catch {
        Stop-WmpTunnel -Port $Port -OutputRoot $OutputRoot
        throw
    }
    Write-Host "Tunnel: localhost:$Port on the Mac -> 127.0.0.1:$Port here (process $($process.Id))"
    return $process
}

<# .SYNOPSIS Stops the reverse tunnel of the port, if one runs. #>
function Stop-WmpTunnel {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] [string] $OutputRoot)

    $pidFile = Join-Path (Get-WmpStateFolder -OutputRoot $OutputRoot) "tunnel-$Port.pid"
    if (-not (Test-Path $pidFile)) {
        return
    }
    $process = Get-Process -Id ([int](Get-Content $pidFile -Raw)) -ErrorAction SilentlyContinue
    if ($process -and $process.ProcessName -like 'ssh*') {
        Stop-Process -Id $process.Id -Force -ErrorAction SilentlyContinue
    }
    Remove-Item $pidFile -Force
}

<# .SYNOPSIS Boots a simulator and waits until it has finished booting. #>
function Start-WmpSimulator {
    param([Parameter(Mandatory)] $Simulator)

    Write-Host "$($Simulator.Name): boot"
    $state = (Invoke-WmpMac -Command "xcrun simctl list devices | grep -F '$($Simulator.Udid)'").Output
    if ($state -notmatch '\(Booted\)') {
        Invoke-WmpMac -Command "xcrun simctl boot $($Simulator.Udid)" | Out-Null
    }
    Invoke-WmpMac -Command "xcrun simctl bootstatus $($Simulator.Udid) -b >/dev/null" | Out-Null
}

<# .SYNOPSIS Shuts a simulator down, if it runs. #>
function Stop-WmpSimulator {
    param([Parameter(Mandatory)] $Simulator)

    $state = (Invoke-WmpMac -Command "xcrun simctl list devices | grep -F '$($Simulator.Udid)'" -AllowFailure).Output
    if ($state -match '\(Booted\)') {
        Write-Host "$($Simulator.Name): shut down"
        Invoke-WmpMac -Command "axe shutdown --udid $($Simulator.Udid)" -AllowFailure | Out-Null
    }
}

<# .SYNOPSIS The elements of the accessibility tree of the screen. #>
function Get-WmpScreenElement {
    param([Parameter(Mandatory)] $Simulator)

    $json = Invoke-WmpMacJson -Command "axe describe-ui --udid $($Simulator.Udid) --minimal-keys"
    return ConvertTo-WmpAxElement -Json $json
}

<#
.SYNOPSIS
    The size of the active screen in points (the frame of the application in front). After the iPhone Duo
    unfolds, the application keeps the frame of the outer screen: Get-WmpDisplaySize reads the real one.
#>
function Get-WmpScreenSize {
    param([object[]] $Elements)

    $app = $Elements | Where-Object { $_.Type -eq 'Application' -and $_.Width -gt 0 } | Select-Object -First 1
    return [pscustomobject]@{ Width = $app.Width; Height = $app.Height }
}

<# .SYNOPSIS The size of the active screen in points, as `axe displays` reports it after a fold or rotation. #>
function Get-WmpDisplaySize {
    param([Parameter(Mandatory)] $Simulator)

    $output = (Invoke-WmpMac -Command "axe displays --udid $($Simulator.Udid)").Output
    $size = ConvertFrom-WmpDisplayList -Output $output
    if (-not $size) {
        throw "No active screen in the displays of $($Simulator.Name): $output"
    }
    return $size
}

<# .SYNOPSIS Taps a point in points. #>
function Invoke-WmpTapPoint {
    param([Parameter(Mandatory)] $Simulator, [double] $X, [double] $Y, [double] $Hold = 0)

    $holdArgument = $Hold -gt 0 ? " --hold $Hold" : ''
    $command = "axe tap -x $([math]::Round($X)) -y $([math]::Round($Y))$holdArgument --udid $($Simulator.Udid)"
    Invoke-WmpMac -Command $command | Out-Null
}

<#
.SYNOPSIS
Finds an element by label or identifier on the screen: in the accessibility tree, then inside the remote
views (share sheet, Add to Home Screen), whose frames are relative to their host.
#>
function Find-WmpElement {
    param(
        [Parameter(Mandatory)] $Simulator,
        [string[]] $Label = @(),
        [string[]] $Id = @(),
        [string] $Type,
        [switch] $SkipRemote
    )

    $elements = Get-WmpScreenElement -Simulator $Simulator
    $element = Find-WmpAxElement -Elements $elements -Label $Label -Id $Id -Type $Type
    if ($element -or $SkipRemote) {
        return $element
    }
    $screen = Get-WmpScreenSize -Elements $elements
    $regions = @(Get-WmpRemoteHost -Elements $elements -ScreenWidth $screen.Width `
            -ScreenHeight $screen.Height)
    if (-not $regions) {
        $regions = @([pscustomobject]@{ X = 0.0; Y = 0.0; Width = $screen.Width; Height = $screen.Height })
    }
    foreach ($region in $regions) {
        $grid = Get-WmpProbeGrid -X $region.X -Y $region.Y -Width $region.Width -Height $region.Height
        $command = Get-WmpProbeCommand -Udid $Simulator.Udid -Grid $grid -Label $Label -Id $Id
        $probe = Invoke-WmpMac -Command $command -AllowFailure
        $found = $probe.ExitCode -eq 0 ? (ConvertFrom-WmpProbeOutput -Output $probe.Output) : $null
        if (-not $found) {
            continue
        }
        $relative = Find-WmpAxElement -Elements (ConvertTo-WmpAxElement -Json $found.Json) -Label $Label `
            -Id $Id -Type $Type
        if (-not $relative) {
            continue
        }
        foreach ($origin in Get-WmpCandidateOrigin -Elements $elements -X $found.X -Y $found.Y) {
            $element = $relative.PSObject.Copy()
            $element.X += $origin.X
            $element.Y += $origin.Y
            if (-not (Test-WmpOnScreen -Element $element -Width $screen.Width -Height $screen.Height)) {
                continue
            }
            $hits = $true
            foreach ($point in Get-WmpVerifyPoint -Element $element) {
                $hitJson = Invoke-WmpMacJson -Command (
                    "axe describe-ui --point $($point.X),$($point.Y) --udid $($Simulator.Udid) --minimal-keys")
                if (-not (Test-WmpProbeHit -Hit (ConvertTo-WmpAxElement -Json $hitJson) -Element $relative)) {
                    $hits = $false
                    break
                }
            }
            if ($hits) {
                return $element
            }
        }
    }
    return $null
}

<# .SYNOPSIS Waits for an element (see Find-WmpElement) and taps its centre. #>
function Invoke-WmpTapElement {
    param(
        [Parameter(Mandatory)] $Simulator,
        [string[]] $Label = @(),
        [string[]] $Id = @(),
        [string] $Type,
        [double] $TimeoutSeconds = 15,
        [double] $Hold = 0
    )

    $names = (@($Label) + @($Id)) -join "' / '"
    $element = Wait-WmpCondition -Description "'$names' on $($Simulator.Name)" -TimeoutSeconds $TimeoutSeconds `
        -Condition { Find-WmpElement -Simulator $Simulator -Label $Label -Id $Id -Type $Type }
    $center = Get-WmpAxCenter -Element $element
    Invoke-WmpTapPoint -Simulator $Simulator -X $center.X -Y $center.Y -Hold $Hold
    return $element
}

<# .SYNOPSIS The controls of the web page on screen (`axe describe-ui --agent --web`). #>
function Get-WmpWebSnapshot {
    param([Parameter(Mandatory)] $Simulator)

    $json = Invoke-WmpMacJson -Command "axe describe-ui --agent --web --udid $($Simulator.Udid)"
    return ConvertFrom-WmpAgentSnapshot -Json $json
}

<#
.SYNOPSIS
Waits until the web page on screen shows its controls (at least -Count of them), for example after the
launch of a Home Screen app, which first shows an empty screen while the page loads.
#>
function Wait-WmpWebContent {
    param([Parameter(Mandatory)] $Simulator, [int] $Count = 3, [double] $TimeoutSeconds = 60)

    Wait-WmpCondition -Description "the web page on $($Simulator.Name)" -TimeoutSeconds $TimeoutSeconds `
        -Condition {
        try {
            $rows = @((Get-WmpWebSnapshot -Simulator $Simulator).Rows | Where-Object { $_.Ref -like 'w*' })
        } catch {
            # No web view on screen yet.
            $rows = @()
        }
        $rows.Count -ge $Count ? $rows.Count : $null
    } | Out-Null
}

<#
.SYNOPSIS
Taps the control of the web page with the label (the first one, with -Last the last one), through its ref of
the agent snapshot.
#>
function Invoke-WmpWebTap {
    param(
        [Parameter(Mandatory)] $Simulator,
        [Parameter(Mandatory)] [string] $Label,
        [double] $TimeoutSeconds = 20,
        [switch] $Last
    )

    $found = Wait-WmpCondition -Description "the web control '$Label' on $($Simulator.Name)" `
        -TimeoutSeconds $TimeoutSeconds -Condition {
        $snapshot = Get-WmpWebSnapshot -Simulator $Simulator
        $rows = @($snapshot.Rows | Where-Object { $_.Ref -like 'w*' -and $_.Label -ceq $Label })
        $row = $Last ? ($rows | Select-Object -Last 1) : ($rows | Select-Object -First 1)
        $row ? [pscustomobject]@{ Snapshot = $snapshot.SnapshotId; Ref = $row.Ref } : $null
    }
    $command = "axe tap --agent --snapshot-id $($found.Snapshot) --ref $($found.Ref) --udid $($Simulator.Udid)"
    Invoke-WmpMac -Command "$command >/dev/null" | Out-Null
}

<#
.SYNOPSIS
Taps the control of the web page with the label (or the first one whose label starts with -Prefix): scrolls
the page until the control is on screen (further down first, then back up) and taps it in the middle band of
the screen, away from the bars of the app.
.DESCRIPTION
The snapshot of the web page lists every control on screen, also one a bar of the app (header, mini player,
tab bar) covers, and tells no positions; describe-ui --point does not tell a covered control from a free one
either, but it tells the frame. So the screen is probed point by point for the control, and it is tapped
where its frame meets the middle band (25 to 65 % of the height), where no bar lies; otherwise the page is
moved to bring it there. A control the page cannot move any further is tapped in the centre. A control the
snapshot lists but no point of the probe finds, e.g. one under the header, is brought out by
Get-WmpMissedSwipe.
.PARAMETER Done
Tells whether the tap took effect; otherwise the control is tapped again (three times at most).
#>
function Invoke-WmpWebTapScrolled {
    param(
        [Parameter(Mandatory)] $Simulator,
        [string] $Label,
        [string] $Prefix,
        [int] $MaxSwipes = 8,
        [scriptblock] $Done
    )

    $screen = Get-WmpDisplaySize -Simulator $Simulator
    $swipe = {
        param([double] $Distance)
        # A positive distance moves the page down (the finger moves down), a negative one up.
        $limit = $screen.Height / 3
        $Distance = [math]::Max(-$limit, [math]::Min($limit, $Distance))
        Invoke-WmpPageSwipe -Simulator $Simulator -Screen $screen -Distance $Distance
    }
    $step = [math]::Max(30, [math]::Round($screen.Width / 14))
    $whole = Get-WmpProbeGrid -X 0 -Y 0 -Width $screen.Width -Height $screen.Height -Step $step
    $missed = 0
    $side = 1
    $bandTop = $screen.Height * 0.25
    $bandBottom = $screen.Height * 0.65
    $searched = 0
    $direction = 'down'
    $taps = 0
    $lastTop = $null
    for ($attempt = 0; $attempt -lt 4 * $MaxSwipes; $attempt++) {
        $rows = @((Get-WmpWebSnapshot -Simulator $Simulator).Rows |
                Where-Object { $_ -and $_.PSObject.Properties['Ref'] -and $_.Ref -like 'w*' })
        if ($rows.Count -eq 0) {
            # No web page on screen for a moment (while it renders a new theme).
            Start-Sleep -Seconds 1
            continue
        }
        $row = Find-WmpWebRow -Rows $rows -Label $Label -Prefix $Prefix
        if ($row) {
            $probe = Get-WmpProbeCommand -Udid $Simulator.Udid -Grid $whole -Label $row.Label
            $found = ConvertFrom-WmpProbeOutput -Output (Invoke-WmpMac -Command $probe -AllowFailure).Output
            if (-not $found) {
                # Between the points of the probe or under a bar of the app (a tile under the header and
                # the search field): half a step of the probe, then a quarter of the screen to each side.
                if ($missed -eq 0) {
                    $side = Get-WmpWebRowSide -Rows $rows -Row $row
                }
                & $swipe (Get-WmpMissedSwipe -Missed $missed -Side $side -Step $step -Height $screen.Height)
                $missed++
                continue
            }
            $missed = 0
            $frame = ($found.Json | ConvertFrom-Json).frame
            $top = [double]$frame.y
            $bottom = $top + [double]$frame.height
            $centerY = ($top + $bottom) / 2
            # The point of the frame closest to its centre inside the band; the centre if the page is stuck.
            $y = [math]::Min([math]::Max($centerY, $bandTop), $bandBottom)
            $stuck = $null -ne $lastTop -and [math]::Abs($lastTop - $top) -lt 1
            if (($y -lt $top + 4 -or $y -gt $bottom - 4) -and -not $stuck) {
                $lastTop = $top
                & $swipe ($screen.Height * 0.45 - $centerY)
                continue
            }
            if ($y -lt $top + 4 -or $y -gt $bottom - 4) {
                $y = $centerY
            }
            $lastTop = $null
            Invoke-WmpTapPoint -Simulator $Simulator -X ([double]$frame.x + [double]$frame.width / 2) -Y $y
            if (-not $Done) {
                return
            }
            Start-Sleep -Milliseconds 1500
            if (& $Done) {
                return
            }
            if (++$taps -ge 3) {
                break
            }
            continue
        }
        # Not on screen: down the page (the finger moves up) first, then up again past the start.
        if ($direction -eq 'down' -and $searched -ge $MaxSwipes) {
            $direction = 'up'
            $searched = 0
        } elseif ($direction -eq 'up' -and $searched -ge 2 * $MaxSwipes) {
            break
        }
        $searched++
        & $swipe (($direction -eq 'down' ? -1 : 1) * $screen.Height * 0.25)
    }
    throw "Could not tap the web control '$Label$Prefix' on $($Simulator.Name)."
}

<#
.SYNOPSIS
Moves the web page on screen up or down by a swipe through the middle of the screen: a positive distance (in
points) moves it down, as a finger moving down does.
#>
function Invoke-WmpPageSwipe {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] $Screen, [Parameter(Mandatory)] [double] $Distance)

    $x = [math]::Round($Screen.Width / 2)
    $from = [math]::Round($Screen.Height * 0.5 - $Distance / 2)
    $to = [math]::Round($Screen.Height * 0.5 + $Distance / 2)
    $command = "axe swipe --start-x $x --start-y $from --end-x $x --end-y $to --duration 0.5"
    Invoke-WmpMac -Command "$command --udid $($Simulator.Udid) >/dev/null" | Out-Null
    Start-Sleep -Milliseconds 1200
}

<# .SYNOPSIS The theme and the appearance a profile chose (GET /api/v1/me/settings). #>
function Get-WmpProfileTheme {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] $RunProfile)

    return (Invoke-WmpApi -Port $Port -Method Get -Path '/api/v1/me/settings' -Token $RunProfile.Token).theme
}

<#
.SYNOPSIS
Changes the theme in the running app as a profile does: the theme on the settings page, then the light or dark
appearance for a theme with both variants. The settings page must be open; the settings of the profile tell
whether each tap took effect. On the iPad the app starts once more by itself after each change, so its status bar
follows; a tap that meets the page while it loads again is repeated.
#>
function Set-WmpThemeInApp {
    param(
        [Parameter(Mandatory)] $Simulator,
        [Parameter(Mandatory)] $Theme,
        [Parameter(Mandatory)] [int] $Port,
        [Parameter(Mandatory)] $RunProfile
    )

    Write-Host "$($Simulator.Name): choose $($Theme.Name) $($Theme.Variant) in the app"
    # The tile is named after the theme and its variants, e.g. "Midnight Dark" or "Accent Light and dark".
    $chosen = {
        param([string] $Property, [string] $Value)
        (Get-WmpProfileTheme -Port $Port -RunProfile $RunProfile).$Property -eq $Value
    }
    Invoke-WmpWebTapScrolled -Simulator $Simulator -Prefix "$($Theme.Name) " `
        -Done { & $chosen 'id' $Theme.Id }.GetNewClosure()
    if ($Theme.BothVariants) {
        $appearance = $Theme.Variant -eq 'dark' ? 'Dark' : 'Light'
        Invoke-WmpWebTapScrolled -Simulator $Simulator -Label $script:AppLabels.Appearance[$Theme.Variant] `
            -Done { & $chosen 'appearance' $appearance }.GetNewClosure()
    }
}

<# .SYNOPSIS Opens the settings page of the running app through the profile menu. #>
function Open-WmpAppSettings {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] [string] $ProfileName)

    Invoke-WmpWebTap -Simulator $Simulator -Label ($script:AppLabels.ProfileMenu -f $ProfileName)
    Start-Sleep -Seconds 1
    Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.Settings
    Start-Sleep -Seconds 2
}

<#
.SYNOPSIS
Taps by coordinates, by identifier or by label: native elements first (also in remote views), then the
controls of the web page.
#>
function Invoke-WmpTap {
    param(
        [Parameter(Mandatory)] $Simulator,
        [Nullable[double]] $X,
        [Nullable[double]] $Y,
        [string] $Label,
        [string] $Id,
        [double] $Hold = 0
    )

    if ($null -ne $X -and $null -ne $Y) {
        Invoke-WmpTapPoint -Simulator $Simulator -X $X -Y $Y -Hold $Hold
        return
    }
    if (-not $Label -and -not $Id) {
        throw 'tap needs -X and -Y, -Label or -Id.'
    }
    $labels = $Label ? @($Label) : @()
    $ids = $Id ? @($Id) : @()
    $element = Find-WmpElement -Simulator $Simulator -Label $labels -Id $ids
    if ($element) {
        $center = Get-WmpAxCenter -Element $element
        Invoke-WmpTapPoint -Simulator $Simulator -X $center.X -Y $center.Y -Hold $Hold
        return
    }
    if (-not $Label) {
        throw "No element with the identifier '$Id' on $($Simulator.Name)."
    }
    Invoke-WmpWebTap -Simulator $Simulator -Label $Label -TimeoutSeconds 5
}

<# .SYNOPSIS Opens a URL in Safari of the simulator. #>
function Open-WmpUrl {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] [string] $Url)

    if ($Url -notmatch '^https?://[^\s''"\\]+$') {
        throw "Invalid URL: $Url"
    }
    Write-Host "$($Simulator.Name): open $Url"
    Invoke-WmpMac -Command "xcrun simctl openurl $($Simulator.Udid) '$Url'" | Out-Null
}

<# .SYNOPSIS Saves a screenshot of the active screen to a local PNG file (and a scaled copy, if asked). #>
function Save-WmpScreenshot {
    param(
        [Parameter(Mandatory)] $Simulator,
        [Parameter(Mandatory)] [string] $Path,
        [string] $ScaledPath,
        [int] $ScaledWidth = 0,
        # A point (X, Y in points) to tap right before the screenshot.
        $Tap,
        [double] $TapDelay = 1
    )

    $folder = Split-Path -Parent ([System.IO.Path]::GetFullPath($Path))
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    $remote = "/tmp/wavemp-ios-$([guid]::NewGuid().ToString('N')).png"
    # With -Tap the point is tapped first, in the same command on the Mac, and the screen is photographed
    # -TapDelay seconds later: what the tap shows for a moment (e.g. the controls of the full screen) is in
    # the picture without the delays of SSH and of the accessibility snapshots in between.
    $tapCommand = $Tap ? ('axe tap -x {0} -y {1} --udid {2} >/dev/null && sleep {3} && ' -f
        [math]::Round($Tap.X), [math]::Round($Tap.Y), $Simulator.Udid,
        $TapDelay.ToString([System.Globalization.CultureInfo]::InvariantCulture)) : ''
    try {
        Invoke-WmpMac -Command "${tapCommand}axe screenshot --udid $($Simulator.Udid) --output $remote >/dev/null" |
            Out-Null
        Copy-WmpFromMac -Remote $remote -Local $Path
        if ($ScaledPath -and $ScaledWidth -gt 0) {
            $scaled = $remote -replace '\.png$', '-scaled.png'
            Invoke-WmpMac -Command "sips --resampleWidth $ScaledWidth $remote --out $scaled >/dev/null" | Out-Null
            New-Item -ItemType Directory -Force -Path (Split-Path -Parent $ScaledPath) | Out-Null
            Copy-WmpFromMac -Remote $scaled -Local $ScaledPath
        }
    } finally {
        Invoke-WmpMac -Command "rm -f $remote $($remote -replace '\.png$', '-scaled.png')" -AllowFailure | Out-Null
    }
    Write-Host "$($Simulator.Name): screenshot $Path"
}

function Copy-WmpFromMac {
    param([Parameter(Mandatory)] [string] $Remote, [Parameter(Mandatory)] [string] $Local)

    & scp -q @script:SshOptions "$($script:MacHost):$Remote" ([System.IO.Path]::GetFullPath($Local))
    if ($LASTEXITCODE -ne 0) {
        throw "Could not copy $Remote from the Mac."
    }
}

<# .SYNOPSIS Goes to the Home Screen. #>
function Show-WmpHomeScreen {
    param([Parameter(Mandatory)] $Simulator)

    # A Safari view service left over from Add to Home Screen makes AXe describe it instead of the Home Screen.
    Invoke-WmpMac -Command "xcrun simctl terminate $($Simulator.Udid) com.apple.SafariViewService" `
        -AllowFailure | Out-Null
    Wait-WmpCondition -Description "the Home Screen of $($Simulator.Name)" -TimeoutSeconds 15 -Condition {
        (Invoke-WmpMac -Command "axe button home --udid $($Simulator.Udid)" -AllowFailure).ExitCode -eq 0
    } | Out-Null
    Start-Sleep -Seconds 1
}

<#
.SYNOPSIS
Finds the icon of a Home Screen app and swipes through the pages until it is on screen.
#>
function Find-WmpHomeScreenIcon {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] [string] $AppName, [int] $MaxPages = 6)

    # Swipes left page by page from the first page; right only towards an icon seen to the left (never into
    # the widgets left of the first page).
    $blindSwipes = 0
    $screen = Get-WmpDisplaySize -Simulator $Simulator
    for ($attempt = 0; $attempt -le 2 * $MaxPages; $attempt++) {
        $elements = Get-WmpScreenElement -Simulator $Simulator
        $icon = Find-WmpAxElement -Elements $elements -Label $AppName -Type 'Button'
        $direction = $icon ? (Get-WmpPageSwipe -Element $icon -ScreenWidth $screen.Width) : 'left'
        if ($icon -and -not $direction) {
            return $icon
        }
        if (-not $icon) {
            if ($blindSwipes -ge $MaxPages) {
                return $null
            }
            $blindSwipes++
        }
        $from = $direction -eq 'left' ? 0.8 : 0.2
        $to = $direction -eq 'left' ? 0.2 : 0.8
        $command = ('axe swipe --start-x {0} --start-y {2} --end-x {1} --end-y {2} --duration 0.3 --udid {3}' -f
            [math]::Round($screen.Width * $from), [math]::Round($screen.Width * $to),
            [math]::Round($screen.Height / 2), $Simulator.Udid)
        Invoke-WmpMac -Command "$command >/dev/null" | Out-Null
        Start-Sleep -Milliseconds 1200
    }
    return $null
}

<# .SYNOPSIS Removes every Home Screen app with the name (only web apps the script added). #>
function Remove-WmpHomeScreenApp {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] [string] $AppName)

    Show-WmpHomeScreen -Simulator $Simulator
    for ($removed = 0; $removed -lt 10; $removed++) {
        $icon = Find-WmpHomeScreenIcon -Simulator $Simulator -AppName $AppName
        if (-not $icon) {
            return
        }
        # Only an icon that is still under the point after the page has settled is pressed: a press on
        # the icon of another app would remove that one from the Home Screen.
        Start-Sleep -Milliseconds 800
        $center = Get-WmpAxCenter -Element $icon
        $hitJson = Invoke-WmpMacJson -Command (
            "axe describe-ui --point $($center.X),$($center.Y) --udid $($Simulator.Udid) --minimal-keys")
        $hit = ConvertTo-WmpAxElement -Json $hitJson | Select-Object -First 1
        if (-not $hit -or $hit.Label -ne $AppName) {
            continue
        }
        Write-Host "$($Simulator.Name): remove the Home Screen app '$AppName'"
        Invoke-WmpTapPoint -Simulator $Simulator -X $center.X -Y $center.Y -Hold 1.5
        Invoke-WmpTapElement -Simulator $Simulator -Id $script:SystemIds.DeleteApp | Out-Null
        Invoke-WmpTapElement -Simulator $Simulator -Label $script:SystemLabels.ConfirmDelete -Type 'Button' |
            Out-Null
        Start-Sleep -Seconds 1
        Show-WmpHomeScreen -Simulator $Simulator
    }
    throw "Could not remove the Home Screen app '$AppName' from $($Simulator.Name)."
}

<#
.SYNOPSIS
Adds the page open in Safari to the Home Screen as web app (share sheet, Add to Home Screen, Open as Web
App on, Add).
#>
function Add-WmpToHomeScreen {
    param([Parameter(Mandatory)] $Simulator)

    Write-Host "$($Simulator.Name): add the open page to the Home Screen"
    $share = Find-WmpElement -Simulator $Simulator -Id $script:SystemIds.ShareButton -SkipRemote
    if (-not $share) {
        Invoke-WmpTapElement -Simulator $Simulator -Id $script:SystemIds.MoreMenuButton | Out-Null
    }
    Invoke-WmpTapElement -Simulator $Simulator -Id $script:SystemIds.ShareButton | Out-Null
    Start-Sleep -Seconds 2
    $add = Find-WmpElement -Simulator $Simulator -Label $script:SystemLabels.AddToHomeScreen -Type 'Button'
    if (-not $add) {
        Invoke-WmpTapElement -Simulator $Simulator -Label $script:SystemLabels.ShowMore -Type 'Button' | Out-Null
        Start-Sleep -Seconds 2
    }
    Invoke-WmpTapElement -Simulator $Simulator -Label $script:SystemLabels.AddToHomeScreen -Type 'Button' |
        Out-Null
    Start-Sleep -Seconds 2
    $webApp = Find-WmpElement -Simulator $Simulator -Label $script:SystemLabels.OpenAsWebApp -Type 'CheckBox'
    if ($webApp -and $webApp.Value -eq '0') {
        $center = Get-WmpAxCenter -Element $webApp
        Invoke-WmpTapPoint -Simulator $Simulator -X $center.X -Y $center.Y
    }
    Invoke-WmpTapElement -Simulator $Simulator -Id $script:SystemIds.AddButton | Out-Null
    # A tap beside the button leaves the dialog open; fail here instead of at the missing Home Screen app.
    Wait-WmpCondition -Description "the dialog to close on $($Simulator.Name)" -TimeoutSeconds 15 -Condition {
        -not (Get-WmpScreenElement -Simulator $Simulator | Where-Object { $_.Id -eq 'AddToHomeScreenView' })
    } | Out-Null
    Start-Sleep -Seconds 3
}

<# .SYNOPSIS Starts a Home Screen web app afresh (ends a running web app first). #>
function Start-WmpHomeScreenApp {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] [string] $AppName)

    Write-Host "$($Simulator.Name): launch '$AppName' from the Home Screen"
    Invoke-WmpMac -Command "xcrun simctl terminate $($Simulator.Udid) com.apple.webapp" -AllowFailure | Out-Null
    Show-WmpHomeScreen -Simulator $Simulator
    $icon = Find-WmpHomeScreenIcon -Simulator $Simulator -AppName $AppName
    if (-not $icon) {
        throw "No Home Screen app '$AppName' on $($Simulator.Name)."
    }
    $center = Get-WmpAxCenter -Element $icon
    Invoke-WmpTapPoint -Simulator $Simulator -X $center.X -Y $center.Y
}

<# .SYNOPSIS Sets the light or dark appearance of the simulator. #>
function Set-WmpAppearance {
    param([Parameter(Mandatory)] $Simulator, [ValidateSet('light', 'dark')] [string] $Appearance)

    Invoke-WmpMac -Command "xcrun simctl ui $($Simulator.Udid) appearance $Appearance" | Out-Null
}

<#
.SYNOPSIS
Folds the iPhone Duo (closed: outer screen) or unfolds it (open: inner screen) and turns the active screen
upright.
#>
function Set-WmpFold {
    param([Parameter(Mandatory)] $Simulator, [ValidateSet('open', 'closed')] [string] $State)

    Write-Host "$($Simulator.Name): hinge $State"
    # Right after the boot the simulator may still report "an inconsistent screen layout" (AXe asks to try
    # again) or not answer for the hinge in time.
    Wait-WmpCondition -Description "the hinge of $($Simulator.Name)" -TimeoutSeconds 60 -IntervalSeconds 3 `
        -Condition {
        $result = Invoke-WmpMac -Command "axe hinge set $State --timeout 15 --udid $($Simulator.Udid)" `
            -AllowFailure
        if ($result.ExitCode -eq 0) {
            return $true
        }
        # A hinge that moves slower than the timeout makes AXe block the input of the simulator until the
        # file it names is deleted. That one file is deleted, as AXe asks, and the hinge read: a hinge short of
        # the state is set again.
        $quarantine = Get-WmpQuarantineFile -Output $result.Output
        if ($quarantine) {
            Invoke-WmpMac -Command "rm -f '$quarantine'" | Out-Null
            $read = Invoke-WmpMac -Command "axe hinge read --udid $($Simulator.Udid)" -AllowFailure
            return $read.ExitCode -eq 0 -and $read.Output -match "\b$State\b"
        }
        if ($result.Output -notmatch 'Try again|timed out|could not be read') {
            throw "axe hinge set $State failed on $($Simulator.Name): $($result.Output)"
        }
        return $false
    } | Out-Null
    $upright = $false
    for ($turn = 0; $turn -lt 4 -and -not $upright; $turn++) {
        # `axe displays` waits for the fold or rotation to finish; the accessibility tree keeps the old frame.
        $screen = Get-WmpDisplaySize -Simulator $Simulator
        $upright = Test-WmpPortrait -Width $screen.Width -Height $screen.Height
        if (-not $upright) {
            Invoke-WmpMac -Command "axe rotate left --udid $($Simulator.Udid)" | Out-Null
            Start-Sleep -Seconds 2
        }
    }
    if (-not $upright) {
        throw "Could not turn the $State screen of $($Simulator.Name) upright."
    }
    Initialize-WmpTouchInput -Simulator $Simulator
}

<#
.SYNOPSIS
    Makes the first touch on a screen of the iPhone Duo after the boot or a change of the hinge: a tap on the
    status bar, which at most scrolls a list to its top. Right after the boot the observation feed that AXe checks
    during a touch on the Duo may not be steady yet; AXe then stops the touch (part of it may have been sent, and
    it is not repeated) or, when it cannot confirm that the finger was lifted, blocks all input of the simulator
    until the file it names is deleted. That happens to the first touch only, so it is made here, where a partial
    tap does no harm, and not in the steps of the run.
    AXe advises never to repeat a touch that may have been sent in part (inputFailed). This tap is repeated on
    purpose, at most -Attempts times: it only warms up the input of the simulator, and a second tap on the status
    bar has no other effect than the first. A quarantine is lifted as AXe asks: the simulator is checked (its
    screen read without any input), then the lock file is deleted.
#>
function Initialize-WmpTouchInput {
    param([Parameter(Mandatory)] $Simulator, [int] $Attempts = 5)

    $screen = Get-WmpDisplaySize -Simulator $Simulator
    $command = "axe --output json tap -x $([math]::Round($screen.Width / 2)) -y 8 --udid $($Simulator.Udid)"
    for ($attempt = 1; $attempt -le $Attempts; $attempt++) {
        $touch = ConvertFrom-WmpTouchResult -Output (Invoke-WmpMac -Command $command -AllowFailure).Output
        switch ($touch.Outcome) {
            'Completed' {
                return
            }
            'Quarantined' {
                # AXe asks to check the simulator first: it still shows the screen (read without any input).
                Get-WmpDisplaySize -Simulator $Simulator | Out-Null
                Write-Host "$($Simulator.Name): AXe blocked the input after the first touch; allowed it again"
                Invoke-WmpMac -Command "rm -f '$($touch.Quarantine)'" | Out-Null
            }
            'Failed' {
                Write-Host "$($Simulator.Name): AXe stopped the first touch ($($touch.Code))"
            }
            default {
                throw "The first touch on $($Simulator.Name) failed ($($touch.Code))."
            }
        }
        Start-Sleep -Seconds 1
    }
    throw "The touch input of $($Simulator.Name) did not start after $Attempts taps."
}

# ---------------------------------------------------------------------------------------------------------
# Profile of a run (through the API of the development build on 127.0.0.1)
# ---------------------------------------------------------------------------------------------------------

function Invoke-WmpApi {
    param(
        [Parameter(Mandatory)] [int] $Port,
        [Parameter(Mandatory)] [string] $Method,
        [Parameter(Mandatory)] [string] $Path,
        $Body,
        [string] $Token
    )

    $parameters = @{
        Uri = "http://127.0.0.1:$Port$Path"
        Method = $Method
        TimeoutSec = 30
        ContentType = 'application/json'
    }
    if ($null -ne $Body) {
        $parameters.Body = $Body | ConvertTo-Json -Depth 10 -Compress
    }
    if ($Token) {
        $parameters.Headers = @{ Authorization = "Bearer $Token" }
    }
    return Invoke-RestMethod @parameters
}

function New-WmpSessionToken {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] [string] $ProfileId, [string] $Pin)

    $body = @{ profileId = $ProfileId }
    if ($Pin) {
        $body.pin = $Pin
    }
    return (Invoke-WmpApi -Port $Port -Method Post -Path '/api/v1/sessions' -Body $body).token
}

<#
.SYNOPSIS
Creates the profile of a run (role User), or takes the one with that name left over from an aborted run,
and returns its id and a session token.
#>
function New-WmpRunProfile {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] [string] $Name, [string] $AdminPin)

    $profiles = (Invoke-WmpApi -Port $Port -Method Get -Path '/api/v1/profiles?limit=100').items
    $admin = $profiles | Where-Object isBuiltIn | Select-Object -First 1
    $adminToken = New-WmpSessionToken -Port $Port -ProfileId $admin.id -Pin $AdminPin
    $existing = $profiles | Where-Object { $_.name -ceq $Name -and -not $_.isBuiltIn } | Select-Object -First 1
    $id = $existing ? $existing.id : (Invoke-WmpApi -Port $Port -Method Post -Path '/api/v1/users' `
            -Body @{ name = $Name; role = 'User' } -Token $adminToken).id
    $token = New-WmpSessionToken -Port $Port -ProfileId $id
    return [pscustomobject]@{ Id = $id; Name = $Name; Token = $token; AdminToken = $adminToken }
}

function Set-WmpProfileTheme {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] $RunProfile, [Parameter(Mandatory)] $Theme)

    $appearance = $Theme.Variant -eq 'dark' ? 'Dark' : 'Light'
    # English, so the run finds the controls of the app by their labels ($script:AppLabels).
    Invoke-WmpApi -Port $Port -Method Patch -Path '/api/v1/me/settings' -Token $RunProfile.Token `
        -Body @{ theme = @{ id = $Theme.Id; appearance = $appearance }; language = 'en' } | Out-Null
}

<#
.SYNOPSIS
Saves a song (one with a cover, if there is one; with -Video the longest one with a music video) as the queue
of the profile of the run, paused at its start: the app shows it in the mini player, which opens the
full-screen player.
#>
function Save-WmpRunQueue {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] $RunProfile, [switch] $Video)

    $tracks = @((Invoke-WmpApi -Port $Port -Method Get -Path '/api/v1/tracks?limit=100' `
                -Token $RunProfile.Token).items)
    # With -Video the longest song with a video, so it still plays while the run photographs it.
    $track = $Video ? ($tracks | Where-Object hasVideo | Sort-Object durationMilliseconds -Descending |
            Select-Object -First 1) :
        (@($tracks | Where-Object hasCover) + $tracks | Select-Object -First 1)
    if (-not $track) {
        throw "The library has no song$($Video ? ' with a video' : '') for the run; scan the media first."
    }
    $state = @{
        items = @(@{ trackId = $track.id })
        currentIndex = 0
        positionMilliseconds = 0
        shuffle = $false
        originalOrder = @()
        repeat = 'Off'
        device = @{ id = 'wavemp-ios-check'; name = $RunProfile.Name }
    }
    Invoke-WmpApi -Port $Port -Method Put -Path '/api/v1/me/playback-state' -Token $RunProfile.Token `
        -Body $state | Out-Null
}

<#
.SYNOPSIS
Opens the full-screen player of the running app and photographs it, then closes it and photographs the app
again; returns the paths. Only where the app shows a full-screen player (below 64rem); on a wider screen (the
iPad) the mini player opens Now Playing instead, and nothing is photographed.
#>
function Save-WmpFullPlayerScreenshot {
    param(
        [Parameter(Mandatory)] $Simulator,
        $Display,
        [Parameter(Mandatory)] $Theme,
        [Parameter(Mandatory)] [string] $OutputFolder,
        [string] $EvidenceFolder,
        [int] $EvidenceWidth,
        [double] $SettleSeconds = 5
    )

    # The mini player is named after its song and what it does, e.g. "First Song E2E Artist Open player".
    $rows = (Get-WmpWebSnapshot -Simulator $Simulator).Rows
    $mini = $rows | Where-Object { $_.Ref -like 'w*' -and $_.Label -clike "*$($script:AppLabels.OpenPlayer)" } |
        Select-Object -First 1
    if (-not $mini) {
        Write-Host "$($Simulator.Name): no full-screen player at this width"
        return @()
    }
    $files = [System.Collections.Generic.List[string]]::new()
    foreach ($moment in 'player', 'closed') {
        $label = $moment -eq 'player' ? $mini.Label : $script:AppLabels.ClosePlayer
        Invoke-WmpWebTap -Simulator $Simulator -Label $label
        Start-Sleep -Seconds $SettleSeconds
        $name = Get-WmpScreenshotName -Simulator $Simulator -Display $Display -Theme $Theme.Id `
            -Variant $Theme.Variant -Switched -Player $moment
        $path = Join-Path $OutputFolder $name
        $scaled = $EvidenceFolder ? (Join-Path $EvidenceFolder $name) : $null
        Save-WmpScreenshot -Simulator $Simulator -Path $path -ScaledPath $scaled -ScaledWidth $EvidenceWidth
        $files.Add($path)
    }
    return $files.ToArray()
}

<#
.SYNOPSIS
Photographs the video and the visualization in full screen in the running app; returns the paths.
.DESCRIPTION
For each view the profile of the run chooses it (playerViewMode) and the app starts again with it. The mini
player opens the full-screen player on a phone, the navigation Now Playing on the iPad; the music plays, and the full
screen button of the view opens the full screen (the own one of the app in the Home Screen app). Once its controls
have hidden by themselves it is photographed, then a tap shows the controls and the screen is photographed right
after it, in the same command on the Mac (Save-WmpScreenshot -Tap), before they hide again; the close button of
the controls leaves it and the music pauses (where the controls hid again before the button was tapped, the app
starts again instead).
The queue of the profile needs a song with a video (Save-WmpRunQueue -Video).
#>
function Save-WmpFullscreenScreenshot {
    param(
        [Parameter(Mandatory)] $Simulator,
        $Display,
        [Parameter(Mandatory)] $Theme,
        [Parameter(Mandatory)] [int] $Port,
        [Parameter(Mandatory)] $RunProfile,
        [Parameter(Mandatory)] [string] $OutputFolder,
        [Parameter(Mandatory)] [string] $AppName,
        [string] $EvidenceFolder,
        [int] $EvidenceWidth,
        [double] $SettleSeconds = 5
    )

    $files = [System.Collections.Generic.List[string]]::new()
    $hasControl = {
        param([string] $Label)
        $rows = @((Get-WmpWebSnapshot -Simulator $Simulator).Rows | Where-Object { $_.Ref -like 'w*' })
        [bool]($rows | Where-Object { $_.Label -ceq $Label })
    }
    $save = {
        param([string] $View, [bool] $Controls, $Tap)
        $name = Get-WmpScreenshotName -Simulator $Simulator -Display $Display -Theme $Theme.Id `
            -Variant $Theme.Variant -Fullscreen $View -Controls:$Controls
        $path = Join-Path $OutputFolder $name
        $scaled = $EvidenceFolder ? (Join-Path $EvidenceFolder $name) : $null
        Save-WmpScreenshot -Simulator $Simulator -Path $path -ScaledPath $scaled -ScaledWidth $EvidenceWidth -Tap $Tap
        $files.Add($path)
    }
    foreach ($view in 'Video', 'Visualization') {
        # The song from its start again, so it still plays while this view is photographed.
        Save-WmpRunQueue -Port $Port -RunProfile $RunProfile -Video
        # One preset that fills the screen with color from its start, with no change in between: a random one
        # can stay dark for seconds, so its screenshot would not tell a drawing visualization from a blank one.
        Invoke-WmpApi -Port $Port -Method Patch -Path '/api/v1/me/settings' -Token $RunProfile.Token `
            -Body @{ playerViewMode = $view; visualization = $script:FullscreenVisualization } | Out-Null
        Start-WmpHomeScreenAppPage -Simulator $Simulator -AppName $AppName
        Start-Sleep -Seconds $SettleSeconds
        if (-not (& $hasControl $script:AppLabels.Fullscreen)) {
            # The mini player is named after its song and what it does, e.g. "Loose Song ... Open player".
            $mini = (Get-WmpWebSnapshot -Simulator $Simulator).Rows |
                Where-Object { $_.Ref -like 'w*' -and $_.Label -clike "*$($script:AppLabels.OpenPlayer)" } |
                Select-Object -First 1
            if ($mini) {
                Invoke-WmpWebTap -Simulator $Simulator -Label $mini.Label
            } else {
                # The desktop layout (the iPad): Now Playing through the navigation.
                Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.NowPlaying
            }
        }
        # Once the view shows (its full screen button), the music plays: the last "Play" is the one of the
        # player, the page before it can have one of its own (Recently Played).
        Wait-WmpCondition -Description "the full screen button on $($Simulator.Name)" -TimeoutSeconds 30 `
            -Condition { & $hasControl $script:AppLabels.Fullscreen } | Out-Null
        Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.Play -Last
        try {
            Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.Fullscreen -TimeoutSeconds 30
        } catch {
            # The visualization drawing in the simulator can make its snapshots too slow; paused, it rests.
            Write-Host "$($Simulator.Name): no snapshot while the $($view.ToLowerInvariant()) plays; pause first"
            Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.Pause -Last -TimeoutSeconds 30
            Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.Fullscreen -TimeoutSeconds 30
        }
        # The controls show for three seconds after the full screen opened, then hide.
        Start-Sleep -Seconds ([math]::Max(4, $SettleSeconds))
        & $save $view.ToLowerInvariant() $false

        $screen = Get-WmpDisplaySize -Simulator $Simulator
        $center = [pscustomobject]@{ X = $screen.Width / 2; Y = $screen.Height / 2 }
        # The controls show for three seconds after a tap: the tap and the screenshot run as one command.
        & $save $view.ToLowerInvariant() $true $center
        $left = $false
        for ($attempt = 0; $attempt -lt 3 -and -not $left; $attempt++) {
            Invoke-WmpTapPoint -Simulator $Simulator -X $center.X -Y $center.Y
            try {
                Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.ExitFullscreen -TimeoutSeconds 2
                $left = $true
            } catch {
                Write-Host "$($Simulator.Name): the controls of the full screen hid again, tap once more"
            }
        }
        if (-not $left) {
            # A busy page (the visualization) can answer the snapshot later than the controls stay; the
            # next launch of the app ends the full screen as well.
            Write-Host "$($Simulator.Name): the controls hid before their close button was tapped; launch again"
            Start-WmpHomeScreenAppPage -Simulator $Simulator -AppName $AppName
            continue
        }
        Start-Sleep -Seconds 1
        if (& $hasControl $script:AppLabels.Pause) {
            Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.Pause
        }
        if (& $hasControl $script:AppLabels.ClosePlayer) {
            Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.ClosePlayer
        }
    }
    return $files.ToArray()
}

<#
.SYNOPSIS
Photographs the profile selection, which the app shows in its default theme, in each variant of -Themes (the
shipped variants of that theme; the appearance of the device chooses between them): right after "Switch
profile" in the running app (-switch-profiles-) and after a fresh launch of the app on it (-profiles-).
Selects the profile of the run again afterwards and returns the paths. On the iPad, iOS keeps the status bar
of the launch while the app runs, so there only the screenshots of a fresh launch show the status bar of the
profile selection.
#>
function Save-WmpProfileSelectionScreenshot {
    param(
        [Parameter(Mandatory)] $Simulator,
        $Display,
        [Parameter(Mandatory)] [object[]] $Themes,
        [Parameter(Mandatory)] $RunProfile,
        [Parameter(Mandatory)] [string] $AppName,
        [Parameter(Mandatory)] [string] $OutputFolder,
        [string] $EvidenceFolder,
        [int] $EvidenceWidth,
        [double] $SettleSeconds = 5
    )

    $files = [System.Collections.Generic.List[string]]::new()
    $profileTile = {
        $rows = (Get-WmpWebSnapshot -Simulator $Simulator).Rows
        $rows | Where-Object { $_.Ref -like 'w*' -and $_.Label -ceq $RunProfile.Name } | Select-Object -First 1
    }.GetNewClosure()
    foreach ($theme in $Themes) {
        Set-WmpAppearance -Simulator $Simulator -Appearance $theme.Variant
        Start-WmpHomeScreenAppPage -Simulator $Simulator -AppName $AppName
        Write-Host "$($Simulator.Name): switch profile ($($theme.Id) $($theme.Variant))"
        Invoke-WmpWebTap -Simulator $Simulator -Label ($script:AppLabels.ProfileMenu -f $RunProfile.Name)
        Start-Sleep -Seconds 1
        Invoke-WmpWebTap -Simulator $Simulator -Label $script:AppLabels.SwitchProfile
        foreach ($switched in $true, $false) {
            if (-not $switched) {
                # The session has ended, so the app launches on the profile selection.
                Start-WmpHomeScreenAppPage -Simulator $Simulator -AppName $AppName
            }
            Wait-WmpCondition -Description "the profile selection on $($Simulator.Name)" -TimeoutSeconds 30 `
                -Condition $profileTile | Out-Null
            Start-Sleep -Seconds $SettleSeconds
            $name = Get-WmpScreenshotName -Simulator $Simulator -Display $Display -Theme $theme.Id `
                -Variant $theme.Variant -Switched:$switched -ProfileSelection
            $path = Join-Path $OutputFolder $name
            $scaled = $EvidenceFolder ? (Join-Path $EvidenceFolder $name) : $null
            Save-WmpScreenshot -Simulator $Simulator -Path $path -ScaledPath $scaled -ScaledWidth $EvidenceWidth
            $files.Add($path)
        }
        Invoke-WmpWebTap -Simulator $Simulator -Label $RunProfile.Name -TimeoutSeconds 30
        Wait-WmpWebContent -Simulator $Simulator
    }
    return $files.ToArray()
}

function Remove-WmpRunProfile {
    param([Parameter(Mandatory)] [int] $Port, [Parameter(Mandatory)] $RunProfile)

    try {
        Invoke-WmpApi -Port $Port -Method Delete -Path "/api/v1/users/$($RunProfile.Id)" `
            -Token $RunProfile.AdminToken | Out-Null
    } catch {
        Write-Warning "Could not remove the profile '$($RunProfile.Name)': $($_.Exception.Message)"
    }
}

# ---------------------------------------------------------------------------------------------------------
# The whole run: Home Screen screenshots on every simulator
# ---------------------------------------------------------------------------------------------------------

<#
.SYNOPSIS
Photographs the development build as Home Screen web app on the simulators, in every theme, and shuts the
simulators down afterwards, also after an error.
.DESCRIPTION
Every theme of -Themes is photographed after a fresh launch of the app. Then, in one running app, every theme
of -SwitchThemes is chosen on the settings page one after the other and photographed right after the change
(the iPad starts the app once more by itself after it). With -Player the profile gets a song in its queue, and
after each change the full-screen player is opened and photographed, then closed and the app photographed again.
The profile selection is photographed in each theme of -ProfileSelectionThemes (the variants of the default
theme) before the changes, right after "Switch profile" and after a fresh launch on it. With -Fullscreen the
profile gets a song with a video in its queue, and the video and the visualization are photographed in full
screen on every screen, after the screenshots of -Themes (Save-WmpFullscreenScreenshot).
#>
function Invoke-WmpHomeScreenRun {
    param(
        [Parameter(Mandatory)] [int] $Port,
        [Parameter(Mandatory)] [object[]] $Simulators,
        [Parameter(Mandatory)] [object[]] $Themes,
        [object[]] $SwitchThemes = @(),
        [Parameter(Mandatory)] [string] $OutputFolder,
        [Parameter(Mandatory)] [string] $OutputRoot,
        [string] $EvidenceFolder,
        [int] $EvidenceWidth = 0,
        [string] $AppName = 'WaveMP',
        [string] $ProfileName = 'iOS check',
        [string] $AdminPin,
        [switch] $Player,
        [switch] $Fullscreen,
        [object[]] $ProfileSelectionThemes = @(),
        [double] $SettleSeconds = 5
    )

    Test-WmpDevBuild -Port $Port | Out-Null
    Test-WmpMac
    New-Item -ItemType Directory -Force -Path $OutputFolder | Out-Null
    $runProfile = $null
    $failures = [System.Collections.Generic.List[string]]::new()
    $written = [System.Collections.Generic.List[string]]::new()
    try {
        $runProfile = New-WmpRunProfile -Port $Port -Name $ProfileName -AdminPin $AdminPin
        if ($Player -or $Fullscreen) {
            Save-WmpRunQueue -Port $Port -RunProfile $runProfile -Video:$Fullscreen
        }
        Start-WmpTunnel -Port $Port -OutputRoot $OutputRoot | Out-Null
        foreach ($simulator in $Simulators) {
            try {
                $files = Invoke-WmpSimulatorRun -Simulator $simulator -Port $Port -Themes $Themes `
                    -SwitchThemes $SwitchThemes `
                    -RunProfile $runProfile -OutputFolder $OutputFolder -EvidenceFolder $EvidenceFolder `
                    -EvidenceWidth $EvidenceWidth -AppName $AppName -SettleSeconds $SettleSeconds -Player:$Player `
                    -Fullscreen:$Fullscreen -ProfileSelectionThemes $ProfileSelectionThemes
                $written.AddRange([string[]]$files)
            } catch {
                $failures.Add("$($simulator.Name): $($_.Exception.Message)")
                Write-Warning "$($simulator.Name) failed: $($_.Exception.Message)"
            } finally {
                try {
                    if ($simulator.Displays | Where-Object Fold) {
                        Invoke-WmpMac -Command "axe hinge set closed --udid $($simulator.Udid)" -AllowFailure |
                            Out-Null
                    }
                } finally {
                    Stop-WmpSimulator -Simulator $simulator
                }
            }
        }
    } finally {
        Stop-WmpTunnel -Port $Port -OutputRoot $OutputRoot
        if ($runProfile) {
            Remove-WmpRunProfile -Port $Port -RunProfile $runProfile
        }
    }
    if ($failures.Count -gt 0) {
        throw "The run failed on $($failures.Count) simulator(s):`n$($failures -join "`n")"
    }
    return $written.ToArray()
}

function Invoke-WmpSimulatorRun {
    param(
        [Parameter(Mandatory)] $Simulator,
        [Parameter(Mandatory)] [int] $Port,
        [Parameter(Mandatory)] [object[]] $Themes,
        [object[]] $SwitchThemes = @(),
        [Parameter(Mandatory)] $RunProfile,
        [Parameter(Mandatory)] [string] $OutputFolder,
        [string] $EvidenceFolder,
        [int] $EvidenceWidth,
        [string] $AppName,
        [double] $SettleSeconds,
        [switch] $Player,
        [switch] $Fullscreen,
        [object[]] $ProfileSelectionThemes = @()
    )

    $files = [System.Collections.Generic.List[string]]::new()
    Start-WmpSimulator -Simulator $Simulator
    $firstFold = $Simulator.Displays | Where-Object Fold | Select-Object -First 1
    if ($firstFold) {
        Set-WmpFold -Simulator $Simulator -State $firstFold.Fold
    }
    Set-WmpAppearance -Simulator $Simulator -Appearance $Themes[0].Variant
    Remove-WmpHomeScreenApp -Simulator $Simulator -AppName $AppName
    Invoke-WmpMac -Command "xcrun simctl terminate $($Simulator.Udid) com.apple.mobilesafari" -AllowFailure |
        Out-Null
    Open-WmpUrl -Simulator $Simulator -Url "http://localhost:$Port/profiles"
    Start-Sleep -Seconds 4
    Add-WmpToHomeScreen -Simulator $Simulator
    Invoke-WmpMac -Command "xcrun simctl terminate $($Simulator.Udid) com.apple.mobilesafari" -AllowFailure |
        Out-Null
    $selected = $false
    try {
        foreach ($display in $Simulator.Displays) {
            if ($display.Fold) {
                Set-WmpFold -Simulator $Simulator -State $display.Fold
            }
            foreach ($theme in $Themes) {
                Set-WmpProfileTheme -Port $Port -RunProfile $RunProfile -Theme $theme
                Set-WmpAppearance -Simulator $Simulator -Appearance $theme.Variant
                if (-not $selected) {
                    # The first launch shows the profile selection. Every screenshot shows a launch of the
                    # app with the profile selected: on the iPad, iOS 27 keeps the color of the status bar
                    # of the profile selection after the switch into the app until the next launch.
                    Start-WmpHomeScreenApp -Simulator $Simulator -AppName $AppName
                    Invoke-WmpWebTap -Simulator $Simulator -Label $RunProfile.Name -TimeoutSeconds 30
                    $selected = $true
                    Wait-WmpWebContent -Simulator $Simulator
                }
                Start-WmpHomeScreenAppPage -Simulator $Simulator -AppName $AppName
                Start-Sleep -Seconds $SettleSeconds
                $name = Get-WmpScreenshotName -Simulator $Simulator -Display $display -Theme $theme.Id `
                    -Variant $theme.Variant
                $path = Join-Path $OutputFolder $name
                $scaled = $EvidenceFolder ? (Join-Path $EvidenceFolder $name) : $null
                Save-WmpScreenshot -Simulator $Simulator -Path $path -ScaledPath $scaled -ScaledWidth $EvidenceWidth
                $files.Add($path)
            }
            if ($Fullscreen) {
                $fullscreenFiles = Save-WmpFullscreenScreenshot -Simulator $Simulator -Display $display `
                    -Theme $Themes[-1] -Port $Port -RunProfile $RunProfile -AppName $AppName `
                    -OutputFolder $OutputFolder -EvidenceFolder $EvidenceFolder -EvidenceWidth $EvidenceWidth `
                    -SettleSeconds $SettleSeconds
                $files.AddRange([string[]]@($fullscreenFiles))
            }
            if ($ProfileSelectionThemes.Count -gt 0) {
                $profileFiles = Save-WmpProfileSelectionScreenshot -Simulator $Simulator -Display $display `
                    -Themes $ProfileSelectionThemes -RunProfile $RunProfile -AppName $AppName `
                    -OutputFolder $OutputFolder -EvidenceFolder $EvidenceFolder -EvidenceWidth $EvidenceWidth `
                    -SettleSeconds $SettleSeconds
                $files.AddRange([string[]]@($profileFiles))
            }
            if ($SwitchThemes.Count -gt 0) {
                # One running app: the settings page, then every theme right after it was chosen there.
                Start-WmpHomeScreenAppPage -Simulator $Simulator -AppName $AppName
                Open-WmpAppSettings -Simulator $Simulator -ProfileName $RunProfile.Name
                foreach ($theme in $SwitchThemes) {
                    Set-WmpAppearance -Simulator $Simulator -Appearance $theme.Variant
                    Set-WmpThemeInApp -Simulator $Simulator -Theme $theme -Port $Port -RunProfile $RunProfile
                    Start-Sleep -Seconds $SettleSeconds
                    # The iPad starts the app again after the change; the screenshot shows the page once it is back.
                    Wait-WmpWebContent -Simulator $Simulator
                    $name = Get-WmpScreenshotName -Simulator $Simulator -Display $display -Theme $theme.Id `
                        -Variant $theme.Variant -Switched
                    $path = Join-Path $OutputFolder $name
                    $scaled = $EvidenceFolder ? (Join-Path $EvidenceFolder $name) : $null
                    Save-WmpScreenshot -Simulator $Simulator -Path $path -ScaledPath $scaled `
                        -ScaledWidth $EvidenceWidth
                    $files.Add($path)
                    if ($Player) {
                        $playerFiles = Save-WmpFullPlayerScreenshot -Simulator $Simulator -Display $display `
                            -Theme $theme -OutputFolder $OutputFolder -EvidenceFolder $EvidenceFolder `
                            -EvidenceWidth $EvidenceWidth -SettleSeconds $SettleSeconds
                        $files.AddRange([string[]]@($playerFiles))
                    }
                }
            }
        }
    } catch {
        # What the simulator showed when the run failed, beside the screenshots.
        try {
            Save-WmpScreenshot -Simulator $Simulator `
                -Path (Join-Path $OutputFolder "$($Simulator.Slug)-failure.png") | Out-Null
        } catch {
            Write-Warning "$($Simulator.Name): no screenshot of the failure: $($_.Exception.Message)"
        }
        throw
    } finally {
        Remove-WmpHomeScreenApp -Simulator $Simulator -AppName $AppName
    }
    return $files.ToArray()
}

<#
.SYNOPSIS
    Launches the Home Screen app and waits for its page. A launch right after the iPhone Duo unfolded can
    stay without a page; the app is then launched once more.
#>
function Start-WmpHomeScreenAppPage {
    param([Parameter(Mandatory)] $Simulator, [Parameter(Mandatory)] [string] $AppName)

    Start-WmpHomeScreenApp -Simulator $Simulator -AppName $AppName
    try {
        Wait-WmpWebContent -Simulator $Simulator -TimeoutSeconds 30
    } catch {
        Write-Host "$($Simulator.Name): no page after the launch, launch again"
        Start-WmpHomeScreenApp -Simulator $Simulator -AppName $AppName
        Wait-WmpWebContent -Simulator $Simulator
    }
}

Export-ModuleMember -Function *-Wmp*
