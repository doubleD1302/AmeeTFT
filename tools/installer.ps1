param([string]$Compiler = $env:ISCC)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
if (!$Compiler) {
    $Compiler = (Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -First 1).Source
    if (!$Compiler) {
        $Compiler = @(
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe"
            (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe')
        ) | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
}
if (!$Compiler -or !(Test-Path -LiteralPath $Compiler -PathType Leaf)) {
    throw 'Provide Inno Setup 6.4+ via -Compiler <path to ISCC.exe> or the ISCC environment variable.'
}

$work = Join-Path (Get-Location).Path '.cache'
New-Item -ItemType Directory -Path $work -Force | Out-Null
$bootstrapper = Join-Path $work 'MicrosoftEdgeWebview2Setup.exe'
if (!(Test-Path -LiteralPath $bootstrapper)) {
    Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrapper -UseBasicParsing
}
$signature = Get-AuthenticodeSignature -LiteralPath $bootstrapper
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch '^CN=Microsoft Corporation,') {
    throw 'Invalid Microsoft WebView2 bootstrapper signature.'
}

# A fresh publish directory keeps obsolete files and local test profiles out of the package.
$payload = Join-Path $work ('setup-' + [guid]::NewGuid().ToString('N'))
& "$PSScriptRoot\build.ps1" -OutputDir $payload -SelfContained
foreach ($file in 'AmeeTFT.exe','coreclr.dll','PresentationFramework.dll','www\data\catalog.json','www\index.html') {
    if (!(Test-Path -LiteralPath (Join-Path $payload $file))) { throw "Missing $file" }
}
$assets = Get-Content -LiteralPath 'App/obj/project.assets.json' -Raw | ConvertFrom-Json
$config = Get-Content -LiteralPath "$payload\AmeeTFT.runtimeconfig.json" -Raw | ConvertFrom-Json
$notices = New-Item -ItemType Directory -Path "$payload\licenses" -Force
function Copy-PackageNotice([string]$Package, [string]$Version, [string]$File) {
    foreach ($root in $assets.packageFolders.PSObject.Properties.Name) {
        $source = Join-Path $root "$Package\$Version\$File"
        if (Test-Path -LiteralPath $source) {
            Copy-Item -LiteralPath $source -Destination (Join-Path $notices.FullName "$Package-$File")
            return
        }
    }
    throw "Missing $File in $Package"
}
foreach ($framework in $config.runtimeOptions.includedFrameworks) {
    $package = $framework.name + '.Runtime.win-x64'
    if ($framework.name -eq 'Microsoft.NETCore.App') {
        Copy-PackageNotice $package $framework.version 'LICENSE.TXT'
        Copy-PackageNotice $package $framework.version 'THIRD-PARTY-NOTICES.TXT'
    } elseif ($framework.name -eq 'Microsoft.WindowsDesktop.App') {
        Copy-PackageNotice $package $framework.version 'LICENSE'
    }
}
$webview = $assets.libraries.PSObject.Properties.Name | Where-Object { $_ -like 'Microsoft.Web.WebView2/*' } | Select-Object -First 1
foreach ($file in 'LICENSE.txt','NOTICE.txt') {
    Copy-PackageNotice 'Microsoft.Web.WebView2' ($webview.Split('/')[1]) $file
}

# The native wizard uses a BMP for the header. Reuse the application icon.
Add-Type -AssemblyName System.Drawing
$logo = Join-Path $work 'setup-logo.bmp'
$icon = [Drawing.Icon]::new("$payload\www\brand\amee.ico", 48, 48)
$bitmap = $icon.ToBitmap()
try { $bitmap.Save($logo, [Drawing.Imaging.ImageFormat]::Bmp) }
finally { $bitmap.Dispose(); $icon.Dispose() }

$output = (New-Item -ItemType Directory -Path 'Release' -Force).FullName
& $Compiler /Q "/O$output" "/DPayload=$payload" "/DBootstrapper=$bootstrapper" "/DHeaderLogo=$logo" "$PSScriptRoot\AmeeTFT.iss"
if ($LASTEXITCODE -ne 0) { throw 'Inno Setup compilation failed' }
$version = (Get-Item -LiteralPath "$payload\AmeeTFT.exe").VersionInfo.ProductVersion
$setup = Join-Path $output "AmeeTFT-Setup-$version-win-x64.exe"
Get-FileHash -LiteralPath $setup -Algorithm SHA256 | Format-List Path,Hash
