param([string]$OutputDir = 'Release/AmeeTFT', [switch]$SelfContained)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
if (!(Test-Path -LiteralPath 'node_modules/playwright-core')) {
    npm.cmd ci --ignore-scripts --no-audit --no-fund
    if ($LASTEXITCODE -ne 0) { throw "npm ci failed" }
}
New-Item -ItemType Directory -Force -Path .cache | Out-Null
npm.cmd test
if ($LASTEXITCODE -ne 0) { throw 'UI or catalog checks failed' }
$bundleRuntime = $SelfContained.IsPresent.ToString().ToLowerInvariant()
dotnet publish App/TftDesk.csproj -c Release -r win-x64 --self-contained $bundleRuntime -o $OutputDir -p:DebugType=None
if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }
$binary = (Resolve-Path -LiteralPath (Join-Path $OutputDir 'AmeeTFT.exe')).Path
$env:NHIPCO_CHECK = Join-Path (Get-Location).Path '.cache/check'
try {
    $process = Start-Process -FilePath $binary -ArgumentList '--smoke' -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Windows smoke check failed with code $($process.ExitCode)" }
    Get-Content -LiteralPath '.cache/check/ok.txt'
} finally {
    Remove-Item -LiteralPath Env:NHIPCO_CHECK -ErrorAction SilentlyContinue
}
if (Test-Path -LiteralPath 'HUONG_DAN.md') { Copy-Item -LiteralPath 'HUONG_DAN.md' -Destination (Join-Path $OutputDir 'HUONG_DAN.md') }
Write-Output $binary
