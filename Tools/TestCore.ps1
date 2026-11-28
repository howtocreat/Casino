$ErrorActionPreference = 'Stop'

$project = Split-Path -Parent $PSScriptRoot
$tempRoot = Join-Path $project 'Temp/dotnet'
New-Item -Path $tempRoot -ItemType Directory -Force | Out-Null
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_HOME = $tempRoot
$env:APPDATA = $tempRoot
$env:NUGET_PACKAGES = Join-Path $tempRoot 'packages'

dotnet run --project (Join-Path $project 'Tests/Casino.Core.Tests/Casino.Core.Tests.csproj') -c Release
if ($LASTEXITCODE -ne 0) {
    throw "Casino.Core unit tests failed (exit code $LASTEXITCODE)."
}
