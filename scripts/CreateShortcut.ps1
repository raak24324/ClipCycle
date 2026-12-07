$ErrorActionPreference = 'Stop'

$projectRoot = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $projectRoot 'src\bin\Release\net10.0-windows\win-x64\publish\ClipCycle.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    throw "Published executable was not found: $exe"
}

$desktop = [Environment]::GetFolderPath('DesktopDirectory')
if ([string]::IsNullOrWhiteSpace($desktop)) {
    throw 'The Windows desktop folder could not be located.'
}

$shortcutPath = Join-Path $desktop 'ClipCycle.lnk'
$shell = New-Object -ComObject WScript.Shell
$shortcut = $shell.CreateShortcut($shortcutPath)
$shortcut.TargetPath = $exe
$shortcut.WorkingDirectory = Split-Path -Parent $exe
$shortcut.Description = 'ClipCycle clipboard history'
$shortcut.IconLocation = "$exe,0"
$shortcut.Save()

Write-Output "Desktop shortcut created: $shortcutPath"
