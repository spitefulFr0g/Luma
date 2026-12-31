# Run from an x64 VS developer shell in PowerShell 7 with LLVM and Inno Setup.
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$compiler = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
if (!(Test-Path $compiler)) { $compiler = (Get-Command ISCC.exe).Source }
$version = (Select-String 'version: "([^"]+)"' package.blood).Matches[0].Groups[1].Value
if (!(Select-String "VERSION: str = `"$version`"" src/release.blood -SimpleMatch)) { throw 'Set the same version in src/release.blood.' }

function Download-Checked($url, $file, $sha) {
    if (!(Test-Path $file)) { Invoke-WebRequest $url -OutFile $file }
    if ((Get-FileHash $file).Hash -ne $sha) { throw "Checksum mismatch for $file" }
}
New-Item -Type Directory -Force sdk | Out-Null
Download-Checked 'https://github.com/anomalyco/blood/releases/download/v0.0.28/blood-0.0.28-windows-x86_64.zip' 'sdk/blood.zip' '096ab95093b94792736121437f43f5eed7a240d14030196c126db79dd1f6aa0b'
Expand-Archive sdk/blood.zip -DestinationPath sdk/blood -Force
$env:PATH = "$pwd\sdk\blood\bin;$env:PATH"
$env:BLOOD_STD_STORE = "$pwd\sdk\blood\share\blood\std-store"
$env:BLOOD_CPU = 'generic'
blood --version
$env:BLOOD_CC = (Get-Command clang.exe).Source

if (Test-Path publish/Luma) { throw 'Use a clean publish/Luma directory for packaging.' }
New-Item -Type Directory -Force publish/Luma | Out-Null
# Check first, then run the tests and the release build side by side.
blood check
if ($LASTEXITCODE) { throw 'Blood check failed.' }
$jobs = @(
    Start-Process blood 'test' -NoNewWindow -PassThru
    Start-Process blood 'build luma.main --release -o publish/Luma/Luma.exe' -NoNewWindow -PassThru
)
$null = $jobs.Handle # Keeps the exit codes readable.
$jobs | Wait-Process
if ($jobs[0].ExitCode) { throw 'Blood tests failed.' }
if ($jobs[1].ExitCode) { throw 'Blood compilation failed.' }
& $compiler /Qp "/DDisplayVersion=$version" Installer/Luma.iss
if ($LASTEXITCODE) { throw 'Setup compilation failed.' }

$setup = "Luma-v$version-Setup-x64.exe"
$portable = "Luma-v$version-win-x64.zip"
Compress-Archive -Path publish/Luma -DestinationPath "dist/$portable" -Force
$setup, $portable | ForEach-Object {
    $hash = (Get-FileHash "dist/$_" -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $_"
} | Set-Content dist/SHA256SUMS.txt -Encoding ascii
