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
    "$repoRoot\sandbox\scripts",
    "$repoRoot\Installer\Redist"
)

foreach ($folder in $requiredFolders) {
    if (-not (Test-Path $folder)) {
        New-Item -ItemType Directory -Path $folder -Force | Out-Null
    }
}

$tempWsb = Join-Path $env:TEMP "vixen-sandbox.wsb"
$wsbContent = (Get-Content $templatePath -Raw).Replace("{{REPO_ROOT}}", $repoRoot)

Set-Content -Path $tempWsb -Value $wsbContent -Encoding UTF8
Start-Process $tempWsb
