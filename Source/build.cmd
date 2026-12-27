@echo off
setlocal
pushd "%~dp0" || exit /b 1
set "compiler=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "common=/nologo /platform:x64 /codepage:65001 /optimize+ /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /r:System.Web.Extensions.dll"
if /i "%~1"=="tests" goto tests
"%compiler%" %common% /target:winexe /out:"..\ModSync\NDIV-ModSync.exe" /r:System.Windows.Forms.dll /r:System.Drawing.dll Mods.cs Diagnostics.cs Profile.cs Keep.cs KeepBridge.cs Package.cs Window.cs Bridge.cs Setup.cs
goto end
:tests
if "%~2"=="" exit /b 2
"%compiler%" %common% /target:exe /out:"%~2\SyncTests.exe" Mods.cs Diagnostics.cs Profile.cs Keep.cs KeepBridge.cs Package.cs Bridge.cs Setup.cs Tests.cs
:end
set "result=%errorlevel%"
popd
exit /b %result%
