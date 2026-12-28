@echo off
rem Builds with the C# compiler that ships with Windows (.NET Framework 4.x). Nothing to install.

cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo Could not find csc.exe. Is .NET Framework 4.x installed?
    exit /b 1
)

set "UI=/r:System.Windows.Forms.dll /r:System.Drawing.dll"
set "SHARED=src\Headset.cs src\Protocol.cs src\Hid.cs src\IconArt.cs"
if not exist dist mkdir dist

"%CSC%" /nologo /optimize+ /target:winexe %UI% /out:dist\BarracudaBattery.exe src\TrayApp.cs %SHARED% || goto :failed
"%CSC%" /nologo /optimize+ /target:exe /out:dist\BarracudaProbe.exe tools\BarracudaProbe.cs src\Protocol.cs src\Hid.cs || goto :failed
"%CSC%" /nologo /target:exe %UI% /out:dist\Tests.exe tests\Tests.cs %SHARED% || goto :failed
dist\Tests.exe || goto :failed

echo.
echo Built dist\BarracudaBattery.exe
exit /b 0

:failed
echo.
echo Build failed.
exit /b 1
