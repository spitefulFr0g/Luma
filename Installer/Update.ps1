# Run only in the disposable installer test account. An installed copy that thinks
# it is old must replace itself with the newest published release.
param([string]$Exe, [string]$Setup, [string]$Key, [string]$Version)
$ErrorActionPreference = 'Stop'
Add-Type -Namespace Win -Name Input -MemberDefinition @'
[DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
'@
function Wait-Until([string]$What, [scriptblock]$Test, [int]$Seconds = 60) {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    while (!(& $Test)) {
        if ($clock.Elapsed.TotalSeconds -gt $Seconds) { throw "Timed out: $What" }
        Start-Sleep -Milliseconds 500
    }
    Write-Host ("{0} after {1:n1} s." -f $What, $clock.Elapsed.TotalSeconds)
}
function Panel { Get-Process Luma -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like 'Luma*' } | Select-Object -First 1 }

$sums = (Invoke-WebRequest 'https://github.com/spitefulFr0g/Luma/releases/latest/download/SHA256SUMS.txt').Content
if ($sums -is [byte[]]) { $sums = [Text.Encoding]::ASCII.GetString($sums) }
$latest = [regex]::Match($sums, 'Luma-v([\d.]+)-Setup').Groups[1].Value
$bytes = [IO.File]::ReadAllBytes($Exe)
$text = [Text.Encoding]::Latin1.GetString($bytes)
if ([regex]::Matches($text, [regex]::Escape($Version)).Count -ne 1) { throw 'Expected one version in the program.' }
$old = '0.0.1'.PadRight($Version.Length, '0')
[IO.File]::WriteAllBytes($Exe, [Text.Encoding]::Latin1.GetBytes($text.Replace($Version, $old)))
$oldHash = (Get-FileHash $Exe).Hash

$tray = Start-Process $Exe -PassThru
Wait-Until 'Old copy opened' { Panel }
$at = [IntPtr]((42 -shl 16) -bor 330)
Wait-Until 'Update button closed the old copy' {
    $panel = Panel
    if ($panel) { foreach ($step in @(0x200,0),@(0x201,1),@(0x202,0)) { [void][Win.Input]::PostMessage($panel.MainWindowHandle, $step[0], $step[1], $at) } }
    $tray.HasExited
}
Wait-Until "Update installed Luma $latest" { !(Get-Process 'Luma-v*' -ErrorAction SilentlyContinue) -and (Get-ItemProperty $Key).DisplayVersion -eq $latest -and (Get-FileHash $Exe).Hash -ne $oldHash }
Start-Sleep 2
Get-Process Luma -ErrorAction SilentlyContinue | Stop-Process -Force -PassThru | Wait-Process

# This version's Setup opens Luma again after an update.
$process = Start-Process $Setup -ArgumentList "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /SP- /REOPEN=`"$Exe`"" -PassThru
Wait-Until 'Setup opened Luma again' { $process.HasExited -and (Panel) }
if ((Get-ItemProperty $Key).DisplayVersion -ne $Version) { throw 'Setup did not install this version.' }
Get-Process Luma | Stop-Process -Force -PassThru | Wait-Process
