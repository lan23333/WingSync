@echo off
setlocal
"%~dp0NDIV-ModSync.exe" --install
if errorlevel 1 (
 echo Install failed. Close NDIV and see ModSync\last-error.txt
 pause
 exit /b 1
)
echo Wing Sync installed. Start NDIV normally and press F9 (default) at the main menu.
pause
