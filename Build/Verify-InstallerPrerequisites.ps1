<#
.SYNOPSIS
    Verifies, and optionally installs, the external prerequisites declared in the Vixen bundle.
.DESCRIPTION
    Walks the bundle Chain in src/Vixen.DeployBundle/VixenBundles.wxs. For every ExePackage
    in each referenced PackageGroup whose ExePackagePayload has a DownloadUrl, downloads the
    file and checks that its size and SHA-512 match the authored Size and Hash, and that it
    carries a valid Authenticode signature whose organization is Microsoft Corporation.
    With -Install, each verified file is then run with its ExePackage InstallArguments, in
    Chain order; the Windows Sandbox uses this so it installs exactly what the bundle installs.
    A file that fails verification is never run. Exits 1 if any check or install fails.
    Compatible with Windows PowerShell 5.1 and PowerShell 7. (VIX-4061)
#>
[CmdletBinding()]
param(
    [string]$BundleSourceDir,
    [string]$DownloadDir,
    [switch]$Install
)
# Defaults are computed here because Windows PowerShell 5.1 does not populate $PSScriptRoot inside parameter defaults.
if (-not $BundleSourceDir) { $BundleSourceDir = Join-Path $PSScriptRoot '..\src\Vixen.DeployBundle' }
if (-not $DownloadDir) { $DownloadDir = Join-Path ([System.IO.Path]::GetTempPath()) 'vixen-prerequisites' }
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
New-Item -ItemType Directory -Force -Path $DownloadDir | Out-Null
$ns = @{ w = 'http://wixtoolset.org/schemas/v4/wxs' }

$groups = @{}
foreach ($file in Get-ChildItem -Path $BundleSourceDir -Filter *.wxs) {
    foreach ($match in @(Select-Xml -Path $file.FullName -XPath '//w:PackageGroup' -Namespace $ns)) {
        $groups[$match.Node.GetAttribute('Id')] = $match.Node
    }
}
$chain = @(Select-Xml -Path (Join-Path $BundleSourceDir 'VixenBundles.wxs') -XPath '//w:Chain/w:PackageGroupRef' -Namespace $ns |
    ForEach-Object { $_.Node.GetAttribute('Id') })

$results = New-Object System.Collections.Generic.List[object]
foreach ($groupId in $chain) {
    if (-not $groups.ContainsKey($groupId)) { throw "PackageGroup '$groupId' referenced by the Chain was not found." }
    foreach ($package in @($groups[$groupId].ChildNodes | Where-Object { $_.LocalName -eq 'ExePackage' })) {
        foreach ($payload in @($package.ChildNodes | Where-Object { $_.LocalName -eq 'ExePackagePayload' -and $_.GetAttribute('DownloadUrl') })) {
            $target = Join-Path $DownloadDir $payload.GetAttribute('Name')
            Invoke-WebRequest -Uri $payload.GetAttribute('DownloadUrl') -OutFile $target -UseBasicParsing
            $item = Get-Item $target
            $hash = (Get-FileHash -Path $target -Algorithm SHA512).Hash
            $signature = Get-AuthenticodeSignature -FilePath $target
            $sizeOk = $item.Length -eq [int64]$payload.GetAttribute('Size')
            $hashOk = $hash -ieq $payload.GetAttribute('Hash')
            $signatureOk = ($signature.Status -eq 'Valid') -and ($signature.SignerCertificate.Subject -match '(^|,\s*)O=Microsoft Corporation(,|$)')
            $result = 'FAIL'
            if ($sizeOk -and $hashOk -and $signatureOk) { $result = 'PASS' }
            $exitCode = $null
            if ($Install -and $result -eq 'PASS') {
                $process = Start-Process -FilePath $target -ArgumentList $package.GetAttribute('InstallArguments') -Wait -PassThru
                $exitCode = $process.ExitCode
                if (@(0, 1638, 3010) -notcontains $exitCode) { $result = 'INSTALL-FAILED' }
            }
            $results.Add([pscustomobject]@{
                Group     = $groupId
                Name      = $payload.GetAttribute('Name')
                Version   = $item.VersionInfo.ProductVersion
                Size      = $item.Length
                SizeOk    = $sizeOk
                HashOk    = $hashOk
                Signature = $signature.Status
                Signer    = $signature.SignerCertificate.Subject
                ExitCode  = $exitCode
                Result    = $result
            })
        }
    }
}
$results | Format-Table -AutoSize | Out-String -Width 4096 | Write-Output
if ($results.Count -eq 0) { Write-Error 'No ExePackagePayload with a DownloadUrl was found in the bundle Chain.'; exit 1 }
$failed = @($results | Where-Object { $_.Result -ne 'PASS' })
if ($failed.Count -gt 0) { Write-Error "$($failed.Count) prerequisite(s) failed."; exit 1 }
exit 0
