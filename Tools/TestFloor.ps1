$ErrorActionPreference = 'Stop'

$project = Split-Path -Parent $PSScriptRoot
$versionLine = Select-String -LiteralPath (Join-Path $project 'ProjectSettings/ProjectVersion.txt') -Pattern '^m_EditorVersion: (.+)$'
$version = $versionLine.Matches[0].Groups[1].Value
$editor = if ($env:UNITY_EDITOR_PATH) { $env:UNITY_EDITOR_PATH.Trim('"') } else {
    Join-Path $env:ProgramFiles "Unity/Hub/Editor/$version/Editor/Unity.exe"
}
if (!(Test-Path -LiteralPath $editor -PathType Leaf)) { throw "Unity $version was not found at $editor" }

$logs = Join-Path $project 'Logs'
New-Item -Path $logs -ItemType Directory -Force | Out-Null
$log = Join-Path $logs 'floor-smoke.log'
$options = '-batchmode -nographics -quit -projectPath "{0}" -executeMethod Casino.FloorSmoke.Run -logFile "{1}"' -f $project,$log
$run = Start-Process -FilePath $editor -ArgumentList $options -WorkingDirectory $project -WindowStyle Hidden -PassThru -Wait
if ($run.ExitCode -ne 0 -or !(Select-String -LiteralPath $log -SimpleMatch 'CASINO_FLOOR_SMOKE PASS' -Quiet)) {
    Get-Content -LiteralPath $log -Tail 50
    throw "Casino smoke test failed. Log: $log"
}
Select-String -LiteralPath $log -Pattern 'CASINO_FLOOR_SMOKE|Shove benchmark' | ForEach-Object Line
