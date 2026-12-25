@echo off
setlocal
echo Closing any running GlideDeckHost instance...
taskkill /f /im GlideDeckHost.exe >nul 2>&1
echo Building GlideDeckHost.exe using built-in Windows .NET Framework compiler...

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "%CSC%" (
  echo ERROR: Built-in csc.exe was not found on this PC.
  echo Install .NET Framework 4.8 Developer Pack or open Program.cs in Visual Studio.
  pause
  exit /b 1
)

"%CSC%" /nologo /optimize+ /target:winexe /out:GlideDeckHost.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll Program.cs
if errorlevel 1 (
  echo.
  echo Build failed. See errors above.
  pause
  exit /b 1
)

echo.
echo Built GlideDeckHost.exe successfully!
start "" "%~dp0GlideDeckHost.exe"
