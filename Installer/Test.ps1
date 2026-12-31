# Only run on a disposable Windows runner. This exercises real per-user setup.
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$version = (Select-String 'version: "([^"]+)"' package.blood).Matches[0].Groups[1].Value
$setup = (Resolve-Path "dist/Luma-v$version-Setup-x64.exe").Path
$folder = "$env:LOCALAPPDATA\Programs\Luma"
$exe = "$folder\Luma.exe"
$key = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{8B28A128-37C3-486E-A21B-D1BEED68F3AD}_is1'
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$link = Join-Path ([Environment]::GetFolderPath('Programs')) 'Luma.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Luma.lnk'
$state = "$env:LOCALAPPDATA\Luma"
$photos = Join-Path ([Environment]::GetFolderPath('MyPictures')) 'Luma'
function Run-Setup([string]$File, [string]$Options = '') {
    $process = Start-Process -FilePath $File -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- $Options" -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Setup failed with code $($process.ExitCode)" }
}
if ((Test-Path $folder) -or (Test-Path $state) -or (Test-Path $photos) -or (Test-Path $key) -or
    ((Get-ItemProperty -LiteralPath $run -ErrorAction SilentlyContinue).Luma)) { throw 'Expected a clean runner.' }

# Exercise the transition from the last .NET installer to the native build.
$previous = Join-Path $env:TEMP 'Luma-v0.1.1-Setup-x64.exe'
Invoke-WebRequest 'https://github.com/spitefulFr0g/Luma/releases/download/v0.1.1/Luma-v0.1.1-Setup-x64.exe' -OutFile $previous
if ((Get-FileHash $previous).Hash -ne '4dc2cf6f03f1a37886a3830b0153b358bd9978b9a16e5eb3a8a1063f3943ae08') {
    throw 'Unexpected v0.1.1 installer checksum.'
}
Run-Setup $previous
if ((Get-ItemProperty $key).DisplayVersion -ne '0.1.1') { throw 'Previous release missing.' }
Run-Setup $setup '/TASKS=desktopicon'
$entry = Get-ItemProperty $key
if ($entry.DisplayVersion -ne $version -or $entry.DisplayName -ne 'Luma') { throw 'Wrong Installed apps registration.' }
$uninstaller = $entry.UninstallString.Trim('"')
foreach ($path in $exe,$link,$desktop,$uninstaller) {
    if (!(Test-Path $path)) { throw "Expected $path" }
}
if ((Get-FileHash $exe).Hash -ne (Get-FileHash 'publish/Luma/Luma.exe').Hash) {
    throw 'Upgrade did not install the tested executable.'
}
$extra = @(Get-ChildItem $folder | Where-Object { $_.Name -ne 'Luma.exe' -and $_.Name -notlike 'unins*' })
if ($extra) { throw "Luma should install as a single program. Found $($extra.Name -join ', ')" }
Write-Host "Upgraded Luma 0.1.1 to $version with shortcuts and an uninstaller."

New-Item -ItemType Directory -Path $state,$photos,"$state\WebView" -Force | Out-Null
@{ Daily = $false; Folder = $photos } | ConvertTo-Json | Set-Content "$state\settings.json"
Set-Content "$photos\preserved.jpg" 'user file'
if (!(Test-Path $run)) { New-Item $run -Force | Out-Null }
Set-ItemProperty $run Luma ('"' + $exe + '" --tray')
$process = Start-Process $exe -ArgumentList '--tray' -PassThru
try {
    Start-Sleep 5
    if ($process.HasExited) { throw 'Installed application exited unexpectedly.' }
    $mutex = [Threading.Mutex]::OpenExisting('Local\Luma.Bing.Wallpapers')
    $mutex.Dispose()
    if (Test-Path "$state\WebView") { throw 'Old browser data was not removed.' }
    Write-Host 'Installed application started in the tray.'
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id; $process.WaitForExit() }
}
& "$PSScriptRoot/Smoke.ps1" -Exe $exe -State $state -Photos $photos
& "$PSScriptRoot/Update.ps1" -Exe $exe -Setup $setup -Key $key -Version $version
Run-Setup $setup '/TASKS=desktopicon'
Run-Setup $uninstaller
foreach ($path in $exe,$link,$desktop,$uninstaller,$key) {
    if (Test-Path $path) { throw "Unexpected leftover $path" }
}
if ((Get-ItemProperty -LiteralPath $run -ErrorAction SilentlyContinue).Luma) { throw 'Startup entry still present.' }
if (!(Test-Path "$state\settings.json") -or (Get-Content "$photos\preserved.jpg") -ne 'user file') {
    throw 'User data was not preserved.'
}
Write-Host 'Reinstall and uninstall passed. Startup removed and user data preserved.'

Run-Setup $setup
$other = '"C:\Portable\Luma.exe" --tray'
Set-ItemProperty $run Luma $other
Run-Setup $uninstaller
if ((Get-ItemPropertyValue $run Luma) -ne $other) { throw 'Uninstall changed the portable startup command.' }
Write-Host 'Portable startup command preserved.'
