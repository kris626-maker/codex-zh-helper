$ErrorActionPreference = "Stop"

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$SrcDir = Join-Path $Root "src"
$AssetsDir = Join-Path $Root "assets"
$InstallerDir = Join-Path $Root "installer"
$DistDir = Join-Path $Root "dist"
$BuildDir = Join-Path $Root "build"

New-Item -ItemType Directory -Force -Path $DistDir, $BuildDir | Out-Null

$Csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $Csc)) {
    throw "Cannot find .NET Framework 4.x C# compiler at $Csc"
}

$FwDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$WpfDir = Join-Path $FwDir "WPF"
$OutExe = Join-Path $DistDir "DuApiCodexZh.exe"

$Sources = Get-ChildItem -Path $SrcDir -Filter "*.cs" | ForEach-Object { $_.FullName }

$ArgsList = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/utf8output",
    "/out:$OutExe",
    "/win32icon:$(Join-Path $AssetsDir 'AppIcon.ico')",
    "/win32manifest:$(Join-Path $AssetsDir 'app.manifest')",
    "/reference:$FwDir\System.dll",
    "/reference:$FwDir\System.Core.dll",
    "/reference:$FwDir\System.Xml.dll",
    "/reference:$FwDir\System.Xml.Linq.dll",
    "/reference:$FwDir\System.Xaml.dll",
    "/reference:$FwDir\System.Web.Extensions.dll",
    "/reference:$WpfDir\WindowsBase.dll",
    "/reference:$WpfDir\PresentationCore.dll",
    "/reference:$WpfDir\PresentationFramework.dll",
    "/resource:$(Join-Path $AssetsDir 'AppIcon.png'),AppIcon.png",
    "/resource:$(Join-Path $AssetsDir 'scripts\i18n-bootstrap.js'),i18n-bootstrap.js",
    "/resource:$(Join-Path $AssetsDir 'scripts\apply-locale.js'),apply-locale.js",
    "/resource:$(Join-Path $AssetsDir 'scripts\menu-patch.js'),menu-patch.js",
    "/resource:$(Join-Path $AssetsDir 'scripts\menu-dict.json'),menu-dict.json"
) + $Sources

Write-Host "[1/2] Compiling DuApiCodexZh.exe..."
& $Csc @ArgsList
if ($LASTEXITCODE -ne 0) {
    throw "csc.exe failed with exit code $LASTEXITCODE"
}
$fi = Get-Item $OutExe
Write-Host ("      Built: {0} ({1:N0} bytes)" -f $fi.FullName, $fi.Length)

# Ensure UTF-8 with BOM for Inno Setup Unicode Chinese files
$utf8Bom = New-Object System.Text.UTF8Encoding($true)
foreach ($f in @("ChineseSimplified.isl", "DuApiCodexZh.iss")) {
    $fp = Join-Path $InstallerDir $f
    if (Test-Path $fp) {
        $txt = [System.IO.File]::ReadAllText($fp, [System.Text.Encoding]::UTF8)
        [System.IO.File]::WriteAllText($fp, $txt, $utf8Bom)
    }
}

$Iscc = Join-Path $Root "tools\node_modules\innosetup-compiler\bin\ISCC.exe"
if (-not (Test-Path $Iscc)) {
    throw "Cannot find Inno Setup compiler at $Iscc"
}

Write-Host "[2/2] Building Windows Installer with Inno Setup 6..."
& $Iscc (Join-Path $InstallerDir "DuApiCodexZh.iss")
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE"
}

$setupExe = Join-Path $DistDir "DuApiCodexZh-Setup-1.0.0.exe"
if (-not (Test-Path $setupExe)) {
    throw "Installer was not produced at $setupExe"
}
$sfi = Get-Item $setupExe
$hash = (Get-FileHash -Algorithm SHA256 -Path $setupExe).Hash
Write-Host ("      Installer ready: {0} ({1:N0} bytes)" -f $sfi.FullName, $sfi.Length)
Write-Host ("      SHA-256: {0}" -f $hash)
