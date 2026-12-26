@echo off
setlocal
"%~dp0NDIV-ModSync.exe" --uninstall
if errorlevel 1 (
 echo Uninstall failed. Close NDIV and see ModSync\last-error.txt
 pause
 exit /b 1
)
echo Wing Sync disabled. You can now remove the ModSync folder.
pause
