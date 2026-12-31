# Run from an x64 VS developer shell in PowerShell 7 with LLVM and Inno Setup.
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (!(Test-Path $compiler)) { $compiler = (Get-Command ISCC.exe).Source }
$version = (Select-String 'version: "([^"]+)"' package.blood).Matches[0].Groups[1].Value

function Download-Checked($url, $file, $sha) {
    if (!(Test-Path $file)) { Invoke-WebRequest $url -OutFile $file }
    if ((Get-FileHash $file).Hash -ne $sha) { throw "Checksum mismatch for $file" }
}
New-Item -Type Directory -Force native/sdk | Out-Null
Download-Checked 'https://github.com/anomalyco/blood/releases/download/v0.0.28/blood-0.0.28-windows-x86_64.zip' 'native/sdk/blood.zip' '096ab95093b94792736121437f43f5eed7a240d14030196c126db79dd1f6aa0b'
Download-Checked 'https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/1.0.3912.50/microsoft.web.webview2.1.0.3912.50.nupkg' 'native/sdk/webview.zip' '8dd696301d8e5ad8389f26b636329bbf35754b793974e82168b1f6dda234eb07'
foreach ($name in 'blood','webview') {
    Expand-Archive "native/sdk/$name.zip" -DestinationPath "native/sdk/$name" -Force
}
$env:PATH = "$pwd\native\sdk\blood\bin;$env:PATH"
$env:BLOOD_STD_STORE = "$pwd\native\sdk\blood\share\blood\std-store"
$env:BLOOD_CPU = 'generic'
blood --version
$env:BLOOD_CC = (Get-Command clang.exe).Source

if (Test-Path publish/Luma) { throw 'Use a clean publish/Luma directory for packaging.' }
New-Item -Type Directory -Force publish/Luma | Out-Null
$mark = [Convert]::ToBase64String([IO.File]::ReadAllBytes("$pwd/Desktop/mark.png"))
$html = (Get-Content Desktop/Panel.html -Raw).Replace('ICON_BASE64',$mark)
[IO.File]::WriteAllText("$pwd/native/sdk/Panel.html",$html)
'101 RCDATA "native/sdk/Panel.html"' | Set-Content native/sdk/Panel.rc -Encoding ascii
rc.exe /nologo /fo native/sdk/Panel.res native/sdk/Panel.rc
if ($LASTEXITCODE) { throw 'Could not compile the panel resource.' }
$wv = 'native/sdk/webview/build/native'
cl.exe /nologo /std:c++17 /utf-8 /O2 /MT /EHsc /LD "/I$wv/include" native/LumaWin.cpp /Fonative/sdk/ /link /OUT:publish/Luma/LumaWin.dll /IMPLIB:native/LumaWin.lib native/sdk/Panel.res "$wv/x64/WebView2LoaderStatic.lib" shell32.lib user32.lib gdi32.lib advapi32.lib ole32.lib oleaut32.lib uuid.lib shlwapi.lib gdiplus.lib dwmapi.lib winhttp.lib version.lib
if ($LASTEXITCODE) { throw 'Native Windows bindings failed to build.' }
$env:PATH = "$pwd\publish\Luma;$env:PATH"
blood test
if ($LASTEXITCODE) { throw 'Blood tests failed.' }
blood build luma.main --release -o publish/Luma/Luma.exe
if ($LASTEXITCODE) { throw 'Blood compilation failed.' }
& $compiler /Qp "/DDisplayVersion=$version" Installer/Luma.iss
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }

$setup = "Luma-v$version-Setup-x64.exe"
$portable = "Luma-v$version-win-x64.zip"
Compress-Archive -Path publish/Luma -DestinationPath "dist/$portable" -Force
$setup, $portable | ForEach-Object {
    $hash = (Get-FileHash "dist/$_" -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $_"
} | Set-Content dist/SHA256SUMS.txt -Encoding ascii
