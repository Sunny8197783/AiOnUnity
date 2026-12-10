@echo off
rem Builds ..\bin\aionctl.exe from AionCtl.cs with the .NET Framework 4 C# compiler (C# 5).
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found under %WINDIR%\Microsoft.NET 1>&2
  exit /b 1
)
set "HERE=%~dp0"
set "OUT=%HERE%..\bin"
if not exist "%OUT%" mkdir "%OUT%"
"%CSC%" /nologo /utf8output /codepage:65001 /optimize+ /platform:x64 /target:exe /r:System.Drawing.dll /out:"%OUT%\aionctl.exe" "%HERE%AionCtl.cs"
if errorlevel 1 (
  echo build failed 1>&2
  exit /b 1
)
echo built "%OUT%\aionctl.exe"
exit /b 0
