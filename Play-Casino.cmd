@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
set "casino_project=%CD%"
set "casino_version="
set "casino_editor="

for /f "tokens=1,2" %%A in (ProjectSettings\ProjectVersion.txt) do (
    if "%%A"=="m_EditorVersion:" set "casino_version=%%B"
)
if not defined casino_version goto missing_version

if defined UNITY_EDITOR_PATH (
    set "casino_editor=%UNITY_EDITOR_PATH:"=%"
) else (
    set "casino_editor=%ProgramFiles%\Unity\Hub\Editor\%casino_version%\Editor\Unity.exe"
)
if not exist "%casino_editor%" goto missing_editor
set "casino_options="
if "%~1"=="-casino-smoke" if "%~2"=="solo" set "casino_options=-casino-smoke solo"

rem Unity independently enforces its project lock if another editor starts at the same time.
if not exist "%casino_project%\Temp\UnityLockfile" goto launch
powershell.exe -NoLogo -NoProfile -NonInteractive -Command "$lock = Join-Path $env:casino_project 'Temp\UnityLockfile'; try { $probe = [IO.File]::Open($lock, 'Open', 'Read', 'None'); $probe.Dispose() } catch [IO.IOException] { if ([IO.File]::Exists($lock)) { exit 11 } }; exit 0"
if errorlevel 11 if not errorlevel 12 goto already_open

:launch
if not exist "%casino_project%\Logs" mkdir "%casino_project%\Logs"
start "" /WAIT /D "%casino_project%" "%casino_editor%" -projectPath "%casino_project%" -executeMethod Casino.CasinoPlay.StartLobby -logFile "%casino_project%\Logs\play-casino.log" %casino_options%
if errorlevel 198 if not errorlevel 199 goto license_required
if errorlevel 1 goto launch_failed
popd
exit /b 0

:already_open
echo This Casino project is already open in Unity.
echo In that Unity window, choose Casino ^> Play Lobby, or open Lobby.unity and press Ctrl+P.
pause
popd
exit /b 0

:missing_version
echo Could not read ProjectSettings\ProjectVersion.txt. Keep this launcher in the Casino project folder.
goto failed

:missing_editor
echo Unity Editor %casino_version% was not found at "%casino_editor%".
echo Install that version with Unity Hub, or set UNITY_EDITOR_PATH to the full path to Unity.exe.
goto failed

:license_required
findstr /L /C:"Unsupported protocol version" "%casino_project%\Logs\play-casino.log" >nul 2>&1
if errorlevel 1 goto license_check
echo Unity Hub and Unity Editor could not agree on a licensing protocol.
echo Update Unity Hub through its official update channel, then try launching Casino again.
goto license_log

:license_check
echo Unity Editor could not read its license. Check Preferences ^> Licenses in Unity Hub.
echo If your Personal license is active, try opening Casino from Unity Hub Projects.

:license_log
echo Launch log: "%casino_project%\Logs\play-casino.log"
goto failed

:launch_failed
echo Unity exited with an error. Launch log: "%casino_project%\Logs\play-casino.log"

:failed
pause
popd
exit /b 1
