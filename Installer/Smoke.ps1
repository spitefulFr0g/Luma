# Run only in the disposable installer test account. Test both data migration
# and a real application launch against the Windows desktop.
param([string]$Exe, [string]$State, [string]$Photos)
$ErrorActionPreference = 'Stop'
$config = "$State\settings.json"
@{
    Folder = $Photos
    Daily = $true
    Schedule = @{ Mode = 'time'; LocalTime = '08:00:00' }
    KeepDays = 14
    LastDaily = $null
    AppliedPath = $null
    Downloads = @()
    Photos = @()
    ShouldApply = $false
} | ConvertTo-Json -Depth 5 | Set-Content $config
$env:LUMA_TRACE = '1'
$log = Join-Path $env:RUNNER_TEMP 'Luma.log'
$process = Start-Process $Exe -PassThru -RedirectStandardError $log
try {
    for ($i = 0; $i -lt 65; $i++) {
        Start-Sleep 1
        $process.Refresh()
        if ($process.HasExited) { throw "Luma exited with code $($process.ExitCode)" }
        $saved = Get-Content $config -Raw | ConvertFrom-Json
        if ($saved.AppliedPath -and $process.MainWindowTitle -like 'Luma - *') { break }
        if ($i % 15 -eq 9) { Write-Host "Waiting for wallpaper and preview. Window '$($process.MainWindowTitle)' Pictures $($saved.Photos.Count)" }
    }
    if (!$saved.AppliedPath -or !(Test-Path $saved.AppliedPath)) { throw 'Missing applied wallpaper.' }
    if ($saved.KeepDays -ne 14 -or $saved.Schedule.Mode -ne 'time') { throw 'Lost settings during migration.' }
    $actual = (Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallPaper
    if ($actual -ne $saved.AppliedPath) { throw "Unexpected desktop wallpaper $actual" }
    if ((Get-FileHash $actual).Hash -ne $saved.Downloads[0].Digest) { throw 'Unexpected JPEG digest.' }
    Write-Host "Windows applied $actual with $($saved.Photos.Count) photos available."
    if ($process.MainWindowTitle -notlike 'Luma - *') { throw 'Preview did not display the photo.' }
    Write-Host "WebView preview rendered $($process.MainWindowTitle)."
    $copies = @(Get-ChildItem "$State\Thumbnails\*.jpg" -ErrorAction SilentlyContinue)
    if (!$copies) { throw 'No thumbnails were saved for the next opening.' }
    Write-Host "Saved $($copies.Count) reduced images."
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id; $process.WaitForExit() }
    Get-Content $log | Select-Object -First 100
}
$process = Start-Process $Exe -ArgumentList '--tray' -PassThru
try {
    Start-Sleep 6
    $after = Get-Content $config -Raw | ConvertFrom-Json
    if ($process.HasExited -or $after.Downloads.Count -ne 1 -or $after.AppliedPath -ne $saved.AppliedPath) {
        throw 'Restart did not preserve the wallpaper.'
    }
    Write-Host 'Restart kept the current wallpaper and download.'
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id; $process.WaitForExit() }
}
