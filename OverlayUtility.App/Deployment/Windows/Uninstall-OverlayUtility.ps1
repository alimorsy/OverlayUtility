[CmdletBinding(SupportsShouldProcess = $true)]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$shortcutName = "Overlay Utility.lnk"
$shortcutPaths = @(
    (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::DesktopDirectory)) $shortcutName),
    (Join-Path ([Environment]::GetFolderPath([Environment+SpecialFolder]::Startup)) $shortcutName)
)

foreach ($shortcutPath in $shortcutPaths) {
    if (-not (Test-Path -LiteralPath $shortcutPath)) {
        Write-Host "Shortcut not present: $shortcutPath"
        continue
    }

    if ($PSCmdlet.ShouldProcess($shortcutPath, "Remove shortcut")) {
        Remove-Item -LiteralPath $shortcutPath -Force
        Write-Host "Removed: $shortcutPath"
    }
}

Write-Host "Uninstall script completed."
