param([switch]$NoPrerequisites, [switch]$NoNetwork)

$repoRoot = $PWD.Path.TrimEnd('\')
$templatePath = Join-Path $PSScriptRoot "vixen.template.wsb"

if (-not (Test-Path $templatePath)) {
    Write-Error "Template not found at: $templatePath"
    exit 1
}

# Optional: Ensure target folders exist so Windows Sandbox doesn't fail to start if Debug/Release hasn't been built yet
$requiredFolders = @(
    "$repoRoot\Release\Setup",
    "$repoRoot\Debug",
    "$repoRoot\Release",
    "$repoRoot\sandbox\scripts"
)

foreach ($folder in $requiredFolders) {
    if (-not (Test-Path $folder)) {
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
    }
}

$tempWsb = Join-Path $env:TEMP "vixen-sandbox.wsb"
$networking = if ($NoNetwork) { "Disable" } else { "Default" }
# A no-network sandbox cannot download prerequisites, so it starts clean as well.
$startup = if ($NoPrerequisites -or $NoNetwork) { "startup-clean.bat" } else { "startup.bat" }
$wsbContent = (Get-Content $templatePath -Raw).Replace("{{REPO_ROOT}}", $repoRoot).Replace("{{NETWORKING}}", $networking).Replace("{{STARTUP}}", $startup)

Set-Content -Path $tempWsb -Value $wsbContent -Encoding UTF8
Start-Process $tempWsb
