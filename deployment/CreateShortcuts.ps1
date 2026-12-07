param(
    [Parameter(Mandatory = $true)]
    [string]$ExePath
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $ExePath -PathType Leaf)) {
    throw "ClipCycle executable not found: $ExePath"
}

$desktop = [Environment]::GetFolderPath('DesktopDirectory')
$programs = [Environment]::GetFolderPath('Programs')
if ([string]::IsNullOrWhiteSpace($desktop) -or [string]::IsNullOrWhiteSpace($programs)) {
    throw 'A Windows shortcut folder could not be located.'
}

$startMenuFolder = Join-Path $programs 'ClipCycle'
New-Item -ItemType Directory -Force -Path $startMenuFolder | Out-Null

$shell = New-Object -ComObject WScript.Shell

function New-ClipCycleShortcut {
    param(
        [Parameter(Mandatory = $true)][string]$Path,
        [Parameter(Mandatory = $true)][string]$Target
    )

    $shortcut = $shell.CreateShortcut($Path)
    $shortcut.TargetPath = $Target
    $shortcut.WorkingDirectory = Split-Path -Parent $Target
    $shortcut.Description = 'ClipCycle clipboard history'
    $shortcut.IconLocation = "$Target,0"
    $shortcut.Save()
}

New-ClipCycleShortcut -Path (Join-Path $desktop 'ClipCycle.lnk') -Target $ExePath
New-ClipCycleShortcut -Path (Join-Path $startMenuFolder 'ClipCycle.lnk') -Target $ExePath

Write-Output 'Desktop and Start menu shortcuts created.'
