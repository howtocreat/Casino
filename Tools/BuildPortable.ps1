param([string]$OutputPath = 'Casino-Portable.exe')

$ErrorActionPreference = 'Stop'

$project = Split-Path -Parent $PSScriptRoot
$unityBuild = Join-Path $project 'Builds/Windows'
$launcherSource = Join-Path $PSScriptRoot 'PortableLauncher.cs'
$output = if ([IO.Path]::IsPathRooted($OutputPath)) { [IO.Path]::GetFullPath($OutputPath) } else {
    [IO.Path]::GetFullPath((Join-Path $project $OutputPath))
}
$outputDirectory = Split-Path -Parent $output
if ([IO.Path]::GetExtension($output) -ine '.exe' -or !(Test-Path -LiteralPath $outputDirectory -PathType Container)) {
    throw "The output path must name an EXE in an existing directory: $output"
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$compression = Join-Path $framework 'System.IO.Compression.dll'
$windowsForms = Join-Path $framework 'System.Windows.Forms.dll'

foreach ($relativePath in @(
    'Casino.exe',
    'UnityPlayer.dll',
    'Casino_Data/globalgamemanagers',
    'Casino_Data/Managed/Assembly-CSharp.dll',
    'Casino_Data/Managed/Casino.Core.dll',
    'MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll'
)) {
    $requiredFile = Join-Path $unityBuild $relativePath
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Windows build is missing $requiredFile. Build Casino for Windows x64 in Unity first."
    }
}

foreach ($requiredFile in @($launcherSource, $compiler, $compression, $windowsForms)) {
    if (-not (Test-Path -LiteralPath $requiredFile -PathType Leaf)) {
        throw "Portable packaging requires $requiredFile."
    }
}

Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

$logs = Join-Path $project 'Logs'
New-Item -Path $logs -ItemType Directory -Force | Out-Null
$stage = Join-Path $logs ('portable-build-' + [Guid]::NewGuid().ToString('N'))
New-Item -Path $stage -ItemType Directory | Out-Null
$payload = Join-Path $stage 'Casino.Windows.zip'
$stagedLauncher = Join-Path $stage 'Casino-Portable.exe'
$previousLauncher = Join-Path $stage 'Casino-Portable.previous.exe'

try {
    [System.IO.Compression.ZipFile]::CreateFromDirectory(
        $unityBuild, $payload, [System.IO.Compression.CompressionLevel]::Optimal, $false)

    $compilerArguments = @(
        '/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/codepage:65001',
        "/reference:$compression", "/reference:$windowsForms", "/out:$stagedLauncher",
        "/resource:$payload,Casino.Windows.zip", $launcherSource
    )
    & $compiler @compilerArguments
    if ($LASTEXITCODE -ne 0) {
        throw "Portable launcher compilation failed (exit code $LASTEXITCODE)."
    }

    if ([System.IO.File]::Exists($output)) {
        [System.IO.File]::Replace($stagedLauncher, $output, $previousLauncher)
    }
    else {
        [System.IO.File]::Move($stagedLauncher, $output)
    }

    Get-Item -LiteralPath $output
}
finally {
    foreach ($temporaryFile in @($payload, $stagedLauncher, $previousLauncher)) {
        if (Test-Path -LiteralPath $temporaryFile -PathType Leaf) {
            Remove-Item -LiteralPath $temporaryFile
        }
    }
    Remove-Item -LiteralPath $stage
}
