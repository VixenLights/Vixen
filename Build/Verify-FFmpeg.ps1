<#
.SYNOPSIS
    Verifies the bundled FFmpeg executable and its license files against the pinned provenance record.
.DESCRIPTION
    Reads src/Vixen.Common/ffmpeg/ffmpeg-provenance.json. For each entry in its files list, checks
    that the file exists under -Root and that its size and SHA-256 match the record. Also fails if
    -Root\licenses\ffmpeg contains a file the record does not list. Run with the default -Root to
    check the repository copy, or with -Root set to a build output folder (for example
    Release\Output) to check the copy the installer harvests. Makes no network calls.
    Exits 0 when every check passes and 1 otherwise. Compatible with Windows PowerShell 5.1 and
    PowerShell 7. (VIX-4074)
#>
[CmdletBinding()]
param(
    [string]$ProvenancePath,
    [string]$Root
)
# Defaults are computed here because Windows PowerShell 5.1 does not populate $PSScriptRoot inside parameter defaults.
if (-not $ProvenancePath) { $ProvenancePath = Join-Path $PSScriptRoot '..\src\Vixen.Common\ffmpeg\ffmpeg-provenance.json' }
$ErrorActionPreference = 'Stop'
$ProvenancePath = (Resolve-Path -LiteralPath $ProvenancePath).Path
if (-not $Root) { $Root = Split-Path -Parent $ProvenancePath }
$Root = (Resolve-Path -LiteralPath $Root).Path
$record = Get-Content -LiteralPath $ProvenancePath -Raw | ConvertFrom-Json
Write-Host "FFmpeg $($record.version) ($($record.releaseTag)) - checking $Root"

$failures = 0
$listed = @{}
foreach ($entry in $record.files) {
    $relative = $entry.path -replace '/', '\'
    $listed[$relative.ToLowerInvariant()] = $true
    $full = Join-Path $Root $relative
    if (-not (Test-Path -LiteralPath $full -PathType Leaf)) {
        Write-Host "FAIL missing  $relative"
        $failures++
        continue
    }
    $bytes = (Get-Item -LiteralPath $full).Length
    $hash = (Get-FileHash -LiteralPath $full -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($bytes -ne [long]$entry.bytes -or $hash -ne $entry.sha256.ToLowerInvariant()) {
        Write-Host "FAIL mismatch $relative (expected $($entry.bytes) bytes $($entry.sha256), found $bytes bytes $hash)"
        $failures++
    }
    else {
        Write-Host "OK            $relative"
    }
}

$licenseDir = Join-Path $Root 'licenses\ffmpeg'
if (Test-Path -LiteralPath $licenseDir) {
    foreach ($file in Get-ChildItem -LiteralPath $licenseDir -File) {
        $relative = 'licenses\ffmpeg\' + $file.Name
        if (-not $listed.ContainsKey($relative.ToLowerInvariant())) {
            Write-Host "FAIL unlisted $relative"
            $failures++
        }
    }
}

if ($failures -gt 0) {
    Write-Host "$failures check(s) failed."
    exit 1
}
Write-Host 'All FFmpeg checks passed.'
exit 0
