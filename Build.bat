@echo off
rem Builds src\BelieverTweaksFree.exe with the C# compiler that ships with Windows (.NET Framework 4).
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo The C# compiler of .NET Framework 4 was not found. Turn on .NET Framework 4.8 in "Turn Windows features on or off".
  pause
  exit /b 1
)
cd /d "%~dp0src"
echo Building BelieverTweaksFree.exe ...
"%CSC%" /nologo /target:winexe /optimize+ /codepage:65001 /win32manifest:app.manifest /win32icon:app.ico /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:System.Web.Extensions.dll /r:System.Security.dll /resource:fonts\Poppins-Regular.ttf,Poppins-Regular.ttf /resource:fonts\Poppins-Medium.ttf,Poppins-Medium.ttf /resource:fonts\Poppins-SemiBold.ttf,Poppins-SemiBold.ttf /resource:fonts\Poppins-Bold.ttf,Poppins-Bold.ttf /resource:catalog.js,catalog.js /out:BelieverTweaksFree.exe *.cs
if errorlevel 1 (
  echo.
  echo BUILD FAILED.
  pause
  exit /b 1
)
echo.
echo DONE: src\BelieverTweaksFree.exe
echo Self-test without changing anything: src\BelieverTweaksFree.exe --selftest
pause
