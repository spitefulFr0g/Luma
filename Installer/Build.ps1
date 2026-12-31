# Run from PowerShell 7 on Windows with .NET 10 and Inno Setup 6.3+ installed.
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (!(Test-Path $compiler)) { $compiler = (Get-Command ISCC.exe).Source }

$version = ([xml](Get-Content Desktop/Luma.csproj -Raw)).Project.PropertyGroup.Version
if (Test-Path publish/Luma) { throw 'Use a clean publish/Luma directory for packaging.' }
dotnet publish Desktop/Luma.csproj -c Release -r win-x64 --self-contained true -o publish/Luma -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw 'Publishing Luma failed.' }

& $compiler /Qp "/DDisplayVersion=$version" Installer/Luma.iss
if ($LASTEXITCODE -ne 0) { throw 'Setup compilation failed.' }

$setup = "Luma-v$version-Setup-x64.exe"
$portable = "Luma-v$version-win-x64.zip"
Compress-Archive -Path publish/Luma -DestinationPath "dist/$portable" -Force
$setup, $portable | ForEach-Object {
    $hash = (Get-FileHash "dist/$_" -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $_"
} | Set-Content dist/SHA256SUMS.txt -Encoding ascii
