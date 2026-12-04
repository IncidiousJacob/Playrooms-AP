@echo off
setlocal EnableExtensions
cd /d "%~dp0"
set "B=%~dp0BepInEx"

set "STAMP=%DATE%_%TIME%"
set "STAMP=%STAMP:/=-%"
set "STAMP=%STAMP:\=-%"
set "STAMP=%STAMP::=-%"
set "STAMP=%STAMP:.=-%"
set "STAMP=%STAMP:,=-%"
set "STAMP=%STAMP: =%"
set "OUT=%~dp0PlayroomsAP_report_%STAMP%.txt"

> "%OUT%" echo Playrooms Archipelago report  %DATE% %TIME%  PC: %COMPUTERNAME%
>>"%OUT%" echo Mod files:
dir /b "%B%\plugins\PlayroomsAP\PlayroomsAP_*.dll" >>"%OUT%" 2>nul

call :section "Scare survey (playroomsap_scares.txt)" "%B%\playroomsap_scares.txt" 0
call :section "Mod log, last 4000 lines (playroomsap.log)" "%B%\playroomsap.log" 4000
call :section "BepInEx log (LogOutput.log)" "%B%\LogOutput.log" 3000
call :section "Mod crumbs" "%B%\playroomsap_crumbs.txt" 300
for /d %%D in ("%USERPROFILE%\AppData\LocalLow\*") do (
  if exist "%%~D\Playrooms\Player.log" call :section "Unity Player.log" "%%~D\Playrooms\Player.log" 1500
)

echo.
echo Report saved to:
echo   %OUT%
echo Send that file back. (Your AP password is NOT included.)
start "" explorer.exe /select,"%OUT%"
echo.
pause
exit /b

:section
>>"%OUT%" echo.
>>"%OUT%" echo ==================== %~1 ====================
if not exist "%~2" (
  >>"%OUT%" echo (not found: %~2^)
  exit /b
)
set "SKIP=0"
if not "%~3"=="0" (
  for /f %%N in ('type "%~2" ^| find /c /v ""') do set /a SKIP=%%N-%~3
)
if %SKIP% LEQ 0 (
  type "%~2" >>"%OUT%"
) else (
  more +%SKIP% "%~2" >>"%OUT%"
)
exit /b
