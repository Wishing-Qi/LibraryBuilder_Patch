param(
    [string]$TargetDir = 'C:\Cadence\LibraryBuilder_25.1'
)

$ErrorActionPreference = 'Stop'

$backupDir = Join-Path $PSScriptRoot 'backup'
$restoreFiles = @('PDF.dll', 'orcad_librarybuilder.dll', 'orcad_librarybuilder.deps.json')

$running = Get-Process -Name 'orcad_librarybuilder' -ErrorAction SilentlyContinue
if ($running) {
    throw "Please close orcad_librarybuilder.exe (PID: $($running.Id -join ', ')) before restoring."
}

if (-not (Test-Path $TargetDir -PathType Container)) {
    throw "Target directory not found: $TargetDir"
}

foreach ($name in $restoreFiles) {
    $bak = Join-Path $backupDir $name
    if (-not (Test-Path $bak -PathType Leaf)) {
        throw "Backup file not found: $bak"
    }
}

foreach ($name in $restoreFiles) {
    Copy-Item -Path (Join-Path $backupDir $name) -Destination (Join-Path $TargetDir $name) -Force
    Write-Output "Restored $name"
}

$pd0 = Join-Path $TargetDir 'PD0.dll'
if (Test-Path $pd0) {
    Remove-Item -Path $pd0 -Force
    Write-Output "Removed PD0.dll"
}

$po = Join-Path $TargetDir 'zh-CN.po'
if (Test-Path $po) {
    Remove-Item -Path $po -Force
    Write-Output "Removed zh-CN.po"
}

Write-Output "Restore completed successfully."
