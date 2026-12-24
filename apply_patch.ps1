param(
    [string]$TargetDir = 'C:\Cadence\LibraryBuilder_25.1'
)

$ErrorActionPreference = 'Stop'

$patchedDir = Join-Path $PSScriptRoot 'patched'
$backupDir = Join-Path $PSScriptRoot 'backup'
$files = @('PD0.dll', 'PDF.dll', 'orcad_librarybuilder.dll', 'orcad_librarybuilder.deps.json')
$backupFiles = @('PDF.dll', 'orcad_librarybuilder.dll', 'orcad_librarybuilder.deps.json')

$running = Get-Process -Name 'orcad_librarybuilder' -ErrorAction SilentlyContinue
if ($running) {
    throw "Please close orcad_librarybuilder.exe (PID: $($running.Id -join ', ')) before applying the patch."
}

if (-not (Test-Path $TargetDir -PathType Container)) {
    throw "Target directory not found: $TargetDir"
}

foreach ($f in $files) {
    $src = Join-Path $patchedDir $f
    if (-not (Test-Path $src -PathType Leaf)) {
        throw "Patched file not found: $src"
    }
}

if (-not (Test-Path $backupDir -PathType Container)) {
    New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
}

foreach ($f in $backupFiles) {
    $bak = Join-Path $backupDir $f
    $orig = Join-Path $TargetDir $f
    if (-not (Test-Path $bak -PathType Leaf)) {
        if (-not (Test-Path $orig -PathType Leaf)) {
            throw "Original file missing for backup: $orig"
        }
        Copy-Item -Path $orig -Destination $bak -Force
        Write-Output "Backed up $f -> $bak"
    }
}

foreach ($f in $files) {
    $src = Join-Path $patchedDir $f
    $dst = Join-Path $TargetDir $f
    Copy-Item -Path $src -Destination $dst -Force
}

foreach ($f in $files) {
    $srcHash = (Get-FileHash -Algorithm SHA256 -Path (Join-Path $patchedDir $f)).Hash
    $dstHash = (Get-FileHash -Algorithm SHA256 -Path (Join-Path $TargetDir $f)).Hash
    if ($srcHash -ne $dstHash) {
        throw "SHA-256 mismatch for $f! src=$srcHash dst=$dstHash"
    }
    Write-Output "OK $f ($dstHash)"
}

Write-Output "Patch applied successfully to $TargetDir"
