param(
    [string]$PortablePath = 'Casino-Portable.exe',
    [switch]$Smoke,
    [switch]$Direct
)

$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$portable = if ([IO.Path]::IsPathRooted($PortablePath)) { $PortablePath } else { Join-Path $project $PortablePath }
$portable = [IO.Path]::GetFullPath($portable)

if (!(Test-Path -LiteralPath $portable -PathType Leaf)) {
    $editor = if ($env:UNITY_EDITOR_PATH) { $env:UNITY_EDITOR_PATH.Trim('"') } else {
        $version = (Select-String -LiteralPath (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$').Matches[0].Groups[1].Value
        Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
    }
    if (!(Test-Path -LiteralPath $editor -PathType Leaf)) { throw "Unity editor not found at $editor" }
    $logs = Join-Path $project 'Logs'
    New-Item -Path $logs -ItemType Directory -Force | Out-Null
    $buildLog = Join-Path $logs 'dual-lan-build.log'
    $build = Start-Process -FilePath $editor -ArgumentList (
        '-batchmode -nographics -quit -projectPath "{0}" -executeMethod Casino.CasinoBuild.Windows -logFile "{1}"' -f $project, $buildLog
    ) -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
    if ($build.ExitCode -ne 0) { throw "Windows build failed. See $buildLog" }
    & (Join-Path $PSScriptRoot 'BuildPortable.ps1') -OutputPath $portable | Out-Null
}

Add-Type -AssemblyName System.Windows.Forms
$screen = [System.Windows.Forms.Screen]::PrimaryScreen
$area = $screen.WorkingArea
$half = [int][Math]::Floor($area.Width / 2)
$width = $half - 20
$height = $area.Height - 48
if ($width -lt 300 -or $height -lt 300) { throw 'The primary display is too small to show two Casino windows side by side.' }
$x = $area.Left - $screen.Bounds.Left + 6
$y = $area.Top - $screen.Bounds.Top + 5
$left = "$x,$y,$width,$height"
$right = "$($x + $half),$y,$width,$height"

if (!$Smoke) {
    Start-Process -FilePath $portable -ArgumentList "-profile 1 -casino-window $left" -WorkingDirectory (Split-Path -Parent $portable)
    Start-Process -FilePath $portable -ArgumentList "-profile 2 -casino-window $right" -WorkingDirectory (Split-Path -Parent $portable)
    return
}

$run = Join-Path $project ('Logs/dual-lan-' + [Guid]::NewGuid().ToString('N'))
New-Item -Path $run -ItemType Directory -Force | Out-Null
$ownerLog = Join-Path $run 'host.log'
$guestLog = Join-Path $run 'guest.log'
$guestMode = if ($Direct) { 'lan-direct' } else { 'lan-guest' }
Start-Process -FilePath $portable -ArgumentList ('-profile 1 -casino-window {0} -casino-smoke lan-host -logFile "{1}"' -f $left, $ownerLog)
$started = [Diagnostics.Stopwatch]::StartNew()
$boundPort = $null
while ($started.Elapsed.TotalSeconds -lt 20) {
    if (Test-Path -LiteralPath $ownerLog) {
        $boundPort = Select-String -LiteralPath $ownerLog -Pattern 'CASINO_LAUNCH_SMOKE listening at TCP ([0-9]+)' | Select-Object -First 1
        if ($boundPort) { break }
    }
    Start-Sleep -Milliseconds 200
}
if (!$boundPort) { throw "LAN host did not open its room. See $ownerLog" }
$port = $boundPort.Matches[0].Groups[1].Value
Start-Process -FilePath $portable -ArgumentList ('-profile 2 -casino-window {0} -casino-smoke {1} -logFile "{2}" -casino-lan-port {3}' -f $right, $guestMode, $guestLog, $port)

$started.Restart()
while ($started.Elapsed.TotalSeconds -lt 85) {
    $outcomes = @(foreach ($log in $ownerLog, $guestLog) {
        if (Test-Path -LiteralPath $log) { Select-String -LiteralPath $log -Pattern 'CASINO_LAUNCH_SMOKE (?:PASS|FAIL):' }
    })
    if ($outcomes.Line -match ' FAIL:') { throw ("Dual-client smoke failed. See $run" + [Environment]::NewLine + ($outcomes -join [Environment]::NewLine)) }
    if ($outcomes.Count -eq 2) {
        $outcomes | ForEach-Object Line
        Write-Output $run
        return
    }
    Start-Sleep -Milliseconds 250
}
throw "Dual-client smoke timed out. See $run"
