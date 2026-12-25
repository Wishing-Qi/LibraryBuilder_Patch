param(
    [switch]$SkipTest,
    [string]$ConfigPath = (Join-Path $PSScriptRoot 'patch.config.json'),
    [string]$BackupDir = (Join-Path $PSScriptRoot 'backup'),
    [string]$OutDir = (Join-Path $PSScriptRoot 'patched')
)

$ErrorActionPreference = 'Stop'

# Strictly validate patch.config.json and map each switch to its C# preprocessor symbol
$featureSymbols = [ordered]@{
    'PdfMultiMonitor'            = 'PATCH_PDF_MULTI_MONITOR'
    'PdfRenderAndZoom'           = 'PATCH_PDF_RENDER_AND_ZOOM'
    'PdfAutoTable'               = 'PATCH_PDF_AUTO_TABLE'
    'PdfUnicodeExtract'          = 'PATCH_PDF_UNICODE_EXTRACT'
    'GridDoubleBuffer'           = 'PATCH_GRID_DOUBLE_BUFFER'
    'ScratchPadDeleteCol'        = 'PATCH_SCRATCHPAD_DELETE_COL'
    'ScratchPadHideEmptyPinGroup'= 'PATCH_SCRATCHPAD_HIDE_PINGROUP'
    'TableAutoColumnWidth'       = 'PATCH_TABLE_AUTO_WIDTH'
    'FootprintLayout'            = 'PATCH_FOOTPRINT_LAYOUT'
    'CanvasDoubleBuffer'         = 'PATCH_CANVAS_DOUBLE_BUFFER'
    'Localization'               = 'PATCH_LOCALIZATION'
}

if (-not (Test-Path $ConfigPath -PathType Leaf)) {
    throw "Missing patch config file: $ConfigPath"
}
$rawCfg = Get-Content -Path $ConfigPath -Raw -Encoding UTF8 | ConvertFrom-Json
if ($null -eq $rawCfg -or $rawCfg -isnot [PSCustomObject]) {
    throw "Invalid patch config format in $ConfigPath (expected JSON object)"
}
foreach ($prop in $rawCfg.PSObject.Properties) {
    if (-not $featureSymbols.Contains($prop.Name)) {
        throw "Unknown feature switch in ${ConfigPath}: $($prop.Name)"
    }
    if ($prop.Value -isnot [bool]) {
        throw "Non-boolean value for feature switch '$($prop.Name)' in $ConfigPath (expected true/false)"
    }
}
$cfg = [ordered]@{}
$enabledList = New-Object System.Collections.Generic.List[string]
$disabledList = New-Object System.Collections.Generic.List[string]
$symbolList = New-Object System.Collections.Generic.List[string]
foreach ($key in $featureSymbols.Keys) {
    $prop = $rawCfg.PSObject.Properties[$key]
    if ($null -eq $prop) {
        throw "Missing required feature switch '$key' in $ConfigPath"
    }
    $val = [bool]$prop.Value
    $cfg[$key] = $val
    if ($val) {
        $enabledList.Add($key)
        $symbolList.Add($featureSymbols[$key])
    } else {
        $disabledList.Add($key)
    }
}
[string[]]$symbols = if ($symbolList.Count -gt 0) { $symbolList.ToArray() } else { [string[]]@() }
Write-Host ("Config: {0}" -f $ConfigPath)
Write-Host ("Enabled ({0}): {1}" -f $enabledList.Count, $(if ($enabledList.Count -gt 0) { $enabledList -join ', ' } else { '(none)' }))
Write-Host ("Disabled ({0}): {1}" -f $disabledList.Count, $(if ($disabledList.Count -gt 0) { $disabledList -join ', ' } else { '(none)' }))

function ConvertFrom-HexString([string]$hex) {
    $tokens = $hex.Trim() -split '\s+'
    $out = New-Object byte[] $tokens.Length
    for ($i = 0; $i -lt $tokens.Length; $i++) {
        $out[$i] = [Convert]::ToByte($tokens[$i], 16)
    }
    return $out
}

function Assert-AndPatchBytes([byte[]]$buffer, [int]$offset, [byte[]]$expected, [byte[]]$replacement, [string]$label) {
    if ($expected.Length -ne $replacement.Length) {
        throw "Patch length mismatch for ${label}: expected=$($expected.Length) replacement=$($replacement.Length)"
    }
    if ($offset + $expected.Length -gt $buffer.Length) {
        throw "Patch offset out of range for $label (0x$($offset.ToString('X')))"
    }
    for ($i = 0; $i -lt $expected.Length; $i++) {
        if ($buffer[$offset + $i] -ne $expected[$i]) {
            throw ("Byte mismatch in {0} at 0x{1:X}: got 0x{2:X2}, expected 0x{3:X2}" -f $label, ($offset + $i), $buffer[$offset + $i], $expected[$i])
        }
    }
    [Array]::Copy($replacement, 0, $buffer, $offset, $replacement.Length)
}

function Assert-Bytes([byte[]]$buffer, [int]$offset, [byte[]]$expected, [string]$label) {
    if ($offset + $expected.Length -gt $buffer.Length) {
        throw "Guard offset out of range for $label (0x$($offset.ToString('X')))"
    }
    for ($i = 0; $i -lt $expected.Length; $i++) {
        if ($buffer[$offset + $i] -ne $expected[$i]) {
            throw ("Guard mismatch in {0} at 0x{1:X}: got 0x{2:X2}, expected 0x{3:X2}" -f $label, ($offset + $i), $buffer[$offset + $i], $expected[$i])
        }
    }
}

function Get-LatestFrameworkDir([string]$root) {
    $dirs = Get-ChildItem -Path $root -Directory -Filter '8.0.*' |
        Sort-Object { [version]$_.Name } -Descending
    if (-not $dirs -or $dirs.Count -eq 0) {
        throw "No x86 .NET 8.0.* shared framework found under: $root"
    }
    return $dirs[0].FullName
}

$requiredBackups = @(
    'PDF.dll',
    'Base.dll',
    'orcad_librarybuilder.dll',
    'orcad_librarybuilder.deps.json',
    'orcad_librarybuilder.runtimeconfig.json'
)
foreach ($f in $requiredBackups) {
    $p = Join-Path $BackupDir $f
    if (-not (Test-Path $p -PathType Leaf)) {
        throw "Missing backup file: $p"
    }
}

if (-not (Test-Path $OutDir -PathType Container)) {
    New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
}

$srcDir = Join-Path $PSScriptRoot 'src'
$shimSrc = Join-Path $srcDir 'PdfControlPaintShim.cs'
$verifySrc = Join-Path $srcDir 'VerifyPatch.cs'
if (-not (Test-Path $shimSrc -PathType Leaf)) { throw "Missing source: $shimSrc" }
if (-not $SkipTest -and -not (Test-Path $verifySrc -PathType Leaf)) { throw "Missing source: $verifySrc" }

# 1. Copy Base.dll verbatim
Copy-Item -Path (Join-Path $BackupDir 'Base.dll') -Destination (Join-Path $OutDir 'Base.dll') -Force
Write-Host "Copied Base.dll"

# 2. Patch backup\PDF.dll -> patched\PD0.dll
$pd0Bytes = [IO.File]::ReadAllBytes((Join-Path $BackupDir 'PDF.dll'))
if ($pd0Bytes.Length -ne 90176) {
    throw "Unexpected backup PDF.dll size: $($pd0Bytes.Length) (expected 90176)"
}
if ($cfg['PdfUnicodeExtract']) {
    # Guard PDFExtractor::mapChar fat header + entry (RVA 0x7214, FileOffset 0x5414)
    Assert-Bytes $pd0Bytes 0x005414 (ConvertFrom-HexString '13 30 02 00 CE 00 00 00 38 00 00 11 00 03 D2 0A') 'PD0.mapChar_header'
    # Update CodeSize from 0xCE (206B) to 0x84 (132B)
    $pd0Bytes[0x005418] = 0x84
    $pd0Bytes[0x005419] = 0x00
    $pd0Bytes[0x00541A] = 0x00
    $pd0Bytes[0x00541B] = 0x00
    # New UTF-16-safe mapChar IL body (132 bytes) + 74 zero slack bytes
    $mapCharBody = ConvertFrom-HexString (
        '03 20 FF 00 00 00 36 22 ' +
        '03 20 10 20 00 00 2E 68 ' +
        '03 20 12 20 00 00 2E 60 ' +
        '03 20 13 20 00 00 2E 58 ' +
        '03 20 12 22 00 00 2E 50 ' +
        '03 2A ' +
        '03 17 2E 47 ' +
        '03 18 2E 43 ' +
        '03 1F 7F 2E 3E ' +
        '03 1F 10 2E 3C ' +
        '03 1F 12 2E 37 ' +
        '03 1F 13 2E 32 ' +
        '03 20 96 00 00 00 2E 2A ' +
        '03 20 BE 00 00 00 2E 22 ' +
        '03 1F 14 2E 20 ' +
        '03 20 97 00 00 00 2E 18 ' +
        '03 20 A0 00 00 00 2E 13 ' +
        '03 20 92 00 00 00 2E 0E ' +
        '03 2A ' +
        '1F 2A 2A 1F 2D 2A 1F 7E 2A 1F 20 2A 1F 5C 2A'
    )
    if ($mapCharBody.Length -ne 0x84) { throw "Unexpected mapCharBody length: $($mapCharBody.Length)" }
    [Array]::Copy($mapCharBody, 0, $pd0Bytes, 0x005420, $mapCharBody.Length)
    for ($i = 0x0054A4; $i -le 0x0054ED; $i++) { $pd0Bytes[$i] = 0x00 }
} else {
    Write-Host "Skipped PD0.mapChar patch (PdfUnicodeExtract=false)"
}
# Rename internal assembly/module string PDF -> PD0
Assert-AndPatchBytes $pd0Bytes 0x00D63F ([byte[]]@(0x46)) ([byte[]]@(0x30)) 'PD0.asm_name'
Assert-AndPatchBytes $pd0Bytes 0x00F00B ([byte[]]@(0x46)) ([byte[]]@(0x30)) 'PD0.mod_name'

$pd0Out = Join-Path $OutDir 'PD0.dll'
[IO.File]::WriteAllBytes($pd0Out, $pd0Bytes)
Write-Host ("Patched PD0.dll: {0} bytes" -f $pd0Bytes.Length)

# 3. Patch backup\orcad_librarybuilder.dll -> patched\orcad_librarybuilder.dll
$olbBytes = [IO.File]::ReadAllBytes((Join-Path $BackupDir 'orcad_librarybuilder.dll'))
if ($olbBytes.Length -ne 3983976) {
    throw "Unexpected backup orcad_librarybuilder.dll size: $($olbBytes.Length) (expected 3983976)"
}
if ($cfg['PdfRenderAndZoom']) {
    Assert-AndPatchBytes $olbBytes 0x1E797D `
        (ConvertFrom-HexString '02 7B 93 10 00 04 6F 8D 13 00 06 28 7D 1C 00 06') `
        (ConvertFrom-HexString '17 28 48 1C 00 06 00 00 00 00 00 00 00 00 00 00') `
        'OLB.M1C3C'
    Assert-AndPatchBytes $olbBytes 0x1E7B8D ([byte[]]@(0x04)) ([byte[]]@(0x2A)) 'OLB.M1C40'
    Assert-AndPatchBytes $olbBytes 0x1E7FF0 `
        (ConvertFrom-HexString '03 2C 11 02 02 7B 93 10 00 04 6F 8D 13 00 06 28 7D 1C 00 06') `
        (New-Object byte[] 20) `
        'OLB.M1C48'

    $m1c64Orig = ConvertFrom-HexString (
        '02 7B A7 10 00 04 02 7B BB 10 00 04 6F AE 04 00 0A 02 7B A7 10 00 04 6F AE 04 00 0A 32 23 ' +
        '02 7B BB 10 00 04 6F 94 0B 00 0A 0A 12 00 28 CF 04 00 0A 02 7B A7 10 00 04 6F AE 04 00 0A ' +
        '59 18 5B 2B 13 02 7B BB 10 00 04 6F 82 06 00 0A 0B 12 01 28 DF 03 00 0A 6F 8E 0B 00 0A ' +
        '02 7B A7 10 00 04 02 7B BB 10 00 04 6F AE 04 00 0A 02 7B A7 10 00 04 6F AE 04 00 0A 32 23 ' +
        '02 7B BB 10 00 04 6F 94 0B 00 0A 0A 12 00 28 D0 04 00 0A 02 7B A7 10 00 04 6F AF 04 00 0A ' +
        '59 18 5B 2B 13 02 7B BB 10 00 04 6F 82 06 00 0A 0B 12 01 28 E0 03 00 0A 6F 8C 0B 00 0A'
    )
    $m1c64New = New-Object byte[] 178
    $m1c64New[0] = 0x38
    $m1c64New[1] = 0xAD
    Assert-AndPatchBytes $olbBytes 0x1E8823 $m1c64Orig $m1c64New 'OLB.M1C64_skip'
    Assert-AndPatchBytes $olbBytes 0x1E8913 ([byte[]]@(0x16)) ([byte[]]@(0x17)) 'OLB.M1C64_flag'
} else {
    Write-Host "Skipped OLB render/zoom patches (PdfRenderAndZoom=false)"
}

if ($cfg['PdfMultiMonitor']) {
    Assert-AndPatchBytes $olbBytes 0x1E8251 `
        (ConvertFrom-HexString '0F 01') `
        (ConvertFrom-HexString '03 2A') `
        'OLB.M1C52'
    Assert-AndPatchBytes $olbBytes 0x36D19E ([byte[]]@(0x16)) ([byte[]]@(0x36)) 'OLB.TypeRef_ControlPaint'
} else {
    Write-Host "Skipped OLB multi-monitor patches (PdfMultiMonitor=false)"
}

$olbOut = Join-Path $OutDir 'orcad_librarybuilder.dll'
[IO.File]::WriteAllBytes($olbOut, $olbBytes)
Write-Host ("Patched orcad_librarybuilder.dll: {0} bytes" -f $olbBytes.Length)

# 4. Patch backup\orcad_librarybuilder.deps.json -> patched\orcad_librarybuilder.deps.json
$utf8NoBom = [Text.UTF8Encoding]::new($false)
$depsRaw = [IO.File]::ReadAllText((Join-Path $BackupDir 'orcad_librarybuilder.deps.json'), $utf8NoBom)
$nl = if ($depsRaw.Contains("`r`n")) { "`r`n" } else { "`n" }
$depsFind = @(
    '          "PDF.dll": {',
    '            "assemblyVersion": "1.0.0",',
    '            "fileVersion": "1.0.0.0"',
    '          }'
) -join $nl
$depsReplace = @(
    '          "PDF.dll": {',
    '            "assemblyVersion": "1.0.0",',
    '            "fileVersion": "1.0.0.0"',
    '          },',
    '          "PD0.dll": {',
    '            "assemblyVersion": "1.0.0.0",',
    '            "fileVersion": "1.0.0.0"',
    '          }'
) -join $nl

$firstIdx = $depsRaw.IndexOf($depsFind, [StringComparison]::Ordinal)
if ($firstIdx -lt 0) {
    throw "Could not find PDF.dll runtime block in backup deps.json"
}
$secondIdx = $depsRaw.IndexOf($depsFind, $firstIdx + $depsFind.Length, [StringComparison]::Ordinal)
if ($secondIdx -ge 0) {
    throw "Found multiple PDF.dll runtime blocks in backup deps.json"
}
$depsPatched = $depsRaw.Substring(0, $firstIdx) + $depsReplace + $depsRaw.Substring($firstIdx + $depsFind.Length)
$depsOut = Join-Path $OutDir 'orcad_librarybuilder.deps.json'
[IO.File]::WriteAllText($depsOut, $depsPatched, $utf8NoBom)
Write-Host "Patched orcad_librarybuilder.deps.json"

$poSrc = Join-Path $PSScriptRoot 'zh-CN.po'
if ($cfg['Localization']) {
    if (-not (Test-Path $poSrc -PathType Leaf)) {
        throw "Localization=true but dictionary not found: $poSrc"
    }
    Copy-Item -Path $poSrc -Destination (Join-Path $OutDir 'zh-CN.po') -Force
    Write-Host "Copied zh-CN.po"
} else {
    Write-Host "Skipped zh-CN.po (Localization=false)"
}

# 5. Compile PDF.dll (and VerifyPatch.dll) against x86 .NET 8.0.* shared framework
Add-Type -AssemblyName System.Reflection.Metadata
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME\Microsoft.CodeAnalysis.CSharp.dll"

$netCoreDir = Get-LatestFrameworkDir 'C:\Program Files (x86)\dotnet\shared\Microsoft.NETCore.App'
$winDeskDir = Get-LatestFrameworkDir 'C:\Program Files (x86)\dotnet\shared\Microsoft.WindowsDesktop.App'
Write-Host "Targeting x86 frameworks: $netCoreDir ; $winDeskDir"

$fwRefs = New-Object System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]
$seen = @{}
foreach ($dir in @($netCoreDir, $winDeskDir)) {
    foreach ($dll in (Get-ChildItem -Path $dir -Filter '*.dll')) {
        if ($seen.ContainsKey($dll.Name)) { continue }
        try {
            $fs = [IO.File]::OpenRead($dll.FullName)
            $pe = [System.Reflection.PortableExecutable.PEReader]::new($fs)
            $hasMeta = $pe.HasMetadata
            $pe.Dispose(); $fs.Dispose()
            if ($hasMeta) {
                $fwRefs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($dll.FullName))
                $seen[$dll.Name] = $true
            }
        } catch {}
    }
}

$parseOpts = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithLanguageVersion([Microsoft.CodeAnalysis.CSharp.LanguageVersion]::Latest).WithPreprocessorSymbols($symbols)

$pdfRefs = New-Object System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]
$pdfRefs.AddRange($fwRefs)
$pdfRefs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile((Join-Path $OutDir 'Base.dll')))
$pd0Props = [Microsoft.CodeAnalysis.MetadataReferenceProperties]::new(
    [Microsoft.CodeAnalysis.MetadataImageKind]::Assembly,
    [System.Collections.Immutable.ImmutableArray]::Create('pd0')
)
$pdfRefs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($pd0Out, $pd0Props))

$pdfTree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($shimSrc), $parseOpts)
$pdfCompOpts = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
$pdfComp = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('PDF', [Microsoft.CodeAnalysis.SyntaxTree[]]@($pdfTree), $pdfRefs, $pdfCompOpts)

$pdfOut = Join-Path $OutDir 'PDF.dll'
$fsPdf = [IO.File]::Create($pdfOut)
try { $resPdf = $pdfComp.Emit($fsPdf) } finally { $fsPdf.Dispose() }
if (-not $resPdf.Success) {
    $errs = $resPdf.Diagnostics | Where-Object { $_.Severity -eq 'Error' }
    foreach ($e in $errs) { Write-Host $e.ToString() }
    throw "PDF.dll compilation failed with $($errs.Count) error(s)"
}

$pePdf = [System.Reflection.PortableExecutable.PEReader]::new([IO.MemoryStream]::new([IO.File]::ReadAllBytes($pdfOut)))
$mrPdf = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pePdf)
$badRefs = @()
foreach ($h in $mrPdf.AssemblyReferences) {
    $ar = $mrPdf.GetAssemblyReference($h)
    if ($ar.Version.Major -gt 8) {
        $badRefs += "$($mrPdf.GetString($ar.Name)) v$($ar.Version)"
    }
}
$exportedCount = $mrPdf.ExportedTypes.Count
$refCount = $mrPdf.AssemblyReferences.Count
$pePdf.Dispose()
$expectedExported = if ($cfg['PdfRenderAndZoom'] -or $cfg['PdfAutoTable']) { 29 } else { 30 }
if ($badRefs.Count -gt 0) { throw "PDF.dll references >8.0 assemblies: $($badRefs -join ', ')" }
if ($exportedCount -ne $expectedExported) { throw "PDF.dll ExportedTypes=$exportedCount (expected $expectedExported)" }
Write-Host ("Compiled PDF.dll: {0} bytes (AssemblyRefs={1} <=8.0, ExportedTypes={2})" -f (Get-Item $pdfOut).Length, $refCount, $exportedCount)

# Write deploy manifest so apply_patch.ps1 deploys exactly what was built
$deployFiles = New-Object System.Collections.Generic.List[string]
$deployFiles.Add('PD0.dll')
$deployFiles.Add('PDF.dll')
$deployFiles.Add('orcad_librarybuilder.dll')
$deployFiles.Add('orcad_librarybuilder.deps.json')
$removeIfAbsent = New-Object System.Collections.Generic.List[string]
if ($cfg['Localization']) {
    $deployFiles.Add('zh-CN.po')
} else {
    $removeIfAbsent.Add('zh-CN.po')
}
$manifestObj = [ordered]@{
    features       = $cfg
    files          = $deployFiles.ToArray()
    removeIfAbsent = $removeIfAbsent.ToArray()
}
$manifestOut = Join-Path $OutDir 'patch.manifest.json'
[IO.File]::WriteAllText($manifestOut, ($manifestObj | ConvertTo-Json -Depth 4), $utf8NoBom)
Write-Host "Wrote patch.manifest.json"

if (-not $SkipTest) {
    $vpRefs = New-Object System.Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]
    $vpRefs.AddRange($fwRefs)
    foreach ($extra in @($pdfOut, $pd0Out, (Join-Path $OutDir 'Base.dll'))) {
        $vpRefs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($extra))
    }
    $vpTree = [Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($verifySrc), $parseOpts)
    $vpCompOpts = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication)
    $vpComp = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('VerifyPatch', [Microsoft.CodeAnalysis.SyntaxTree[]]@($vpTree), $vpRefs, $vpCompOpts)

    $vpOut = Join-Path $OutDir 'VerifyPatch.dll'
    $fsVp = [IO.File]::Create($vpOut)
    try { $resVp = $vpComp.Emit($fsVp) } finally { $fsVp.Dispose() }
    if (-not $resVp.Success) {
        $errs = $resVp.Diagnostics | Where-Object { $_.Severity -eq 'Error' }
        foreach ($e in $errs) { Write-Host $e.ToString() }
        throw "VerifyPatch.dll compilation failed with $($errs.Count) error(s)"
    }
    Write-Host ("Compiled VerifyPatch.dll: {0} bytes" -f (Get-Item $vpOut).Length)

    $dotnetX86 = 'C:\Program Files (x86)\dotnet\dotnet.exe'
    & $dotnetX86 exec `
        --runtimeconfig (Join-Path $BackupDir 'orcad_librarybuilder.runtimeconfig.json') `
        --depsfile $depsOut `
        $vpOut
    if ($LASTEXITCODE -ne 0) {
        throw "VerifyPatch.dll failed with exit code $LASTEXITCODE"
    }
}

Write-Host 'Build completed successfully.'
