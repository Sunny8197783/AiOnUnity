@echo off
rem Builds ..\bin\loopback.exe from Loopback.cs with the .NET Framework 4 C# compiler (C# 5).
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found under %WINDIR%\Microsoft.NET 1>&2
  exit /b 1
)
set "HERE=%~dp0"
if not exist "%HERE%..\bin" mkdir "%HERE%..\bin"
"%CSC%" /nologo /optimize+ /platform:x64 /target:exe /out:"%HERE%..\bin\loopback.exe" "%HERE%Loopback.cs"
if errorlevel 1 (
  echo build failed 1>&2
  exit /b 1
)
echo built %HERE%..\bin\loopback.exe
endlocal
