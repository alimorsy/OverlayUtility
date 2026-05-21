[CmdletBinding(SupportsShouldProcess = $true)]
param(
    [string]$PublishRoot = "",
    [switch]$SkipDesktopShortcut,
    [switch]$SkipStartupShortcut
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

function Resolve-OverlayExecutable {
    param(
        [string]$Root
    )

    $candidate = Join-Path $Root "OverlayUtility.App.exe"
    if (Test-Path -LiteralPath $candidate) {
        return (Resolve-Path -LiteralPath $candidate).Path
    }

    $exe = Get-ChildItem -LiteralPath $Root -Filter "*.exe" -File |
        Sort-Object Name |
        Select-Object -First 1

    if ($null -eq $exe) {
        throw "No executable was found under '$Root'. Publish the app first, then run this script from the publish output."
    }

    return $exe.FullName
}

function Set-Shortcut {
    param(
        [string]$ShortcutPath,
        [string]$TargetPath,
        [string]$WorkingDirectory,
        [string]$Description
    )

    $shell = New-Object -ComObject WScript.Shell
    try {
        $shortcut = $shell.CreateShortcut($ShortcutPath)
        $shortcut.TargetPath = $TargetPath
        $shortcut.WorkingDirectory = $WorkingDirectory
        $shortcut.IconLocation = "$TargetPath,0"
        $shortcut.Description = $Description
        $shortcut.Save()
    }
    finally {
        [System.Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell) | Out-Null
    }
}

if ([string]::IsNullOrWhiteSpace($PublishRoot)) {
    $PublishRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
}

$publishRootPath = (Resolve-Path -LiteralPath $PublishRoot).Path
$exePath = Resolve-OverlayExecutable -Root $publishRootPath
$shortcutName = "Overlay Utility.lnk"
$desktopShortcutPath = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)) $shortcutName
$startupShortcutPath = Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)) $shortcutName

Write-Host "Using publish root: $publishRootPath"
Write-Host "Using executable:  $exePath"

if (-not $SkipDesktopShortcut) {
    if ($PSCmdlet.ShouldProcess($desktopShortcutPath, "Create or update desktop shortcut")) {
        Set-Shortcut -ShortcutPath $desktopShortcutPath `
            -TargetPath $exePath `
            -WorkingDirectory $publishRootPath `
            -Description "Launch Overlay Utility"
        Write-Host "Desktop shortcut ready: $desktopShortcutPath"
    }
}

if (-not $SkipStartupShortcut) {
    if ($PSCmdlet.ShouldProcess($startupShortcutPath, "Create or update startup shortcut")) {
        Set-Shortcut -ShortcutPath $startupShortcutPath `
            -TargetPath $exePath `
            -WorkingDirectory $publishRootPath `
            -Description "Launch Overlay Utility at sign-in"
        Write-Host "Startup shortcut ready: $startupShortcutPath"
    }
}

Write-Host "Install script completed."
