# Run only in the disposable installer test account. Test data migration, a real
# wallpaper change, and the panel by clicking in it.
param([string]$Exe, [string]$State, [string]$Photos)
$ErrorActionPreference = 'Stop'
$config = "$State\settings.json"
Add-Type -Namespace Win -Name Api -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
'@
function Settings { Get-Content $config -Raw | ConvertFrom-Json }
function Panel { Get-Process Luma -ErrorAction SilentlyContinue | Where-Object { $_.Id -ne $process.Id -and $_.MainWindowHandle -ne 0 } | Select-Object -First 1 }
function Wait-For([string]$What, [scriptblock]$Test, [int]$Seconds = 20) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while (!(& $Test)) {
        if ($process.HasExited) { throw "Luma exited with code $($process.ExitCode)" }
        if ($clock.Elapsed.TotalSeconds -gt $Seconds) { throw "Timed out: $What. Panel '$((Panel).MainWindowTitle)'" }
        Start-Sleep -Milliseconds 200
    }
    Write-Host ("{0} after {1:n1} s." -f $What, $clock.Elapsed.TotalSeconds)
}
function Click([int]$X, [int]$Y) {
    $at = [IntPtr](($Y -shl 16) -bor $X)
    foreach ($step in @(0x200,0),@(0x201,1),@(0x202,0)) { [void][Win.Api]::PostMessage($window, $step[0], $step[1], $at) }
    Start-Sleep -Milliseconds 400
}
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
$process = Start-Process $Exe -PassThru
try {
    Wait-For 'Wallpaper applied' { (Settings).AppliedPath } 65
    Wait-For 'Panel showed the photo' { (Panel).MainWindowTitle -like 'Luma - *' } 45
    $saved = Settings
    if (!(Test-Path $saved.AppliedPath)) { throw 'Missing applied wallpaper.' }
    if ($saved.KeepDays -ne 14 -or $saved.Schedule.Mode -ne 'time') { throw 'Lost settings during migration.' }
    $actual = (Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallPaper
    if ($actual -ne $saved.AppliedPath) { throw "Unexpected desktop wallpaper $actual" }
    if ((Get-FileHash $actual).Hash -ne $saved.Downloads[0].Digest) { throw 'Unexpected JPEG digest.' }
    if (!(Get-ChildItem "$State\Thumbnails\*-large.jpg","$State\Thumbnails\*-archive.jpg" -ErrorAction SilentlyContinue)) { throw 'No reduced copies were saved for the next opening.' }
    Write-Host "Windows applied $actual with $($saved.Photos.Count) photos available."

    # Choose the second photo and set it.
    $window = (Panel).MainWindowHandle
    $first = (Panel).MainWindowTitle
    Click 127 435
    Wait-For 'Second photo previewed' { $t = (Panel).MainWindowTitle; $t -like 'Luma - *' -and $t -ne $first } 45
    Click 466 498
    Wait-For 'Second photo applied' { (Settings).AppliedPath -ne $actual } 60
    $chosen = (Settings).AppliedPath
    if ((Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallPaper -ne $chosen) { throw 'The chosen photo is not on the desktop.' }

    # Open the backlog, go to December 2012 and set its last photo.
    $first = (Panel).MainWindowTitle
    Click 406 42
    Click 180 98
    Wait-For 'A month of older photos loaded' { @(Get-ChildItem "$State\Thumbnails\2012-12-*.jpg" -ErrorAction SilentlyContinue).Count -ge 31 } 60
    Click 72 224
    Wait-For 'Older photo previewed' { $t = (Panel).MainWindowTitle; $t -like 'Luma - *' -and $t -ne $first } 45
    Click 466 498
    Wait-For 'Older photo applied' { (Settings).AppliedPath -like '*Luma-2012-12-31*' } 60
    if ((Get-ItemProperty 'HKCU:\Control Panel\Desktop').WallPaper -ne (Settings).AppliedPath) { throw 'The older photo is not on the desktop.' }

    # Change settings in the panel.
    Click 498 42
    Click 80 157
    Wait-For 'Hourly schedule saved' { (Settings).Schedule.Mode -eq 'hourly' }
    Click 66 415
    Wait-For 'Retention saved' { (Settings).KeepDays -eq 1 }

    # Remove every download except the wallpaper in use.
    $chosen = (Settings).AppliedPath
    if (@((Settings).Downloads).Count -lt 2) { throw 'Expected more than one download.' }
    Click 488 480
    Click 78 120
    Click 458 494
    Wait-For 'Storage cleared' { @((Settings).Downloads).Count -eq 1 }
    $files = @(Get-ChildItem $Photos -Filter 'Luma-*.jpg')
    if ($files.Count -ne 1 -or $files[0].FullName -ne $chosen) { throw 'Clearing storage did not keep exactly the wallpaper in use.' }

    # Closing the panel must end its process and leave the tray running.
    [void][Win.Api]::PostMessage($window, 0x10, 0, 0)
    Wait-For 'Panel process ended' { !(Panel) -and @(Get-Process Luma).Count -eq 1 }
    $process.Refresh()
    Write-Host "Tray memory after closing: $([int]($process.WorkingSet64 / 1MB)) MB."

    # A second launch opens the panel of the running copy.
    Start-Process $Exe -Wait:$false
    Wait-For 'Second launch reopened the panel' { (Panel).MainWindowTitle -like 'Luma - *' }
} finally {
    Get-Process Luma -ErrorAction SilentlyContinue | Stop-Process -Force
    $process.WaitForExit()
}
$saved = Settings
$process = Start-Process $Exe -ArgumentList '--tray' -PassThru
try {
    Start-Sleep 6
    $after = Settings
    if ($process.HasExited -or $after.Downloads.Count -ne $saved.Downloads.Count -or $after.AppliedPath -ne $saved.AppliedPath) {
        throw 'Restart did not preserve the wallpaper.'
    }
    Write-Host 'Restart kept the current wallpaper and downloads.'
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id; $process.WaitForExit() }
}
