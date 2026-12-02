@echo off
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -Command ^
 "$g = (Get-Location).Path; $b = Join-Path $g 'BepInEx';" ^
 "$out = Join-Path $g ('PlayroomsAP_report_' + (Get-Date -Format 'yyyy-MM-dd_HHmm') + '.txt');" ^
 "function Add($title, $path, $tail) { Add-Content $out ('');  Add-Content $out ('==================== ' + $title + ' ====================');" ^
 "  if (Test-Path $path) { if ($tail) { Get-Content $path -Tail $tail | Add-Content $out } else { Get-Content $path | Add-Content $out } } else { Add-Content $out ('(not found: ' + $path + ')') } }" ^
 "Set-Content $out ('Playrooms Archipelago report  ' + (Get-Date) + '  PC: ' + $env:COMPUTERNAME);" ^
 "Add-Content $out ('Mod files: ' + ((Get-ChildItem (Join-Path $b 'plugins') -Recurse -Filter 'PlayroomsAP_*.dll' -ErrorAction SilentlyContinue | ForEach-Object Name) -join ', '));" ^
 "Add 'Scare survey (playroomsap_scares.txt)' (Join-Path $b 'playroomsap_scares.txt') 0;" ^
 "Add 'Mod log, last 4000 lines (playroomsap.log)' (Join-Path $b 'playroomsap.log') 4000;" ^
 "Add 'BepInEx log (LogOutput.log)' (Join-Path $b 'LogOutput.log') 3000;" ^
 "Add 'Mod crumbs' (Join-Path $b 'playroomsap_crumbs.txt') 300;" ^
 "$pl = Get-ChildItem (Join-Path $env:USERPROFILE 'AppData\LocalLow') -Recurse -Filter 'Player.log' -Depth 2 -ErrorAction SilentlyContinue | Where-Object { $_.DirectoryName -like '*Playrooms*' } | Select-Object -First 1;" ^
 "if ($pl) { Add 'Unity Player.log' $pl.FullName 1500 };" ^
 "Write-Host ''; Write-Host ('Report saved to: ' + $out); Write-Host 'Send that file back. (Your AP password is NOT included.)'; Start-Process explorer.exe ('/select,\"' + $out + '\"')"
echo.
pause
