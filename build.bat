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

"%CSC%" /nologo /optimize+ /target:winexe %UI% /out:BarracudaBattery.exe TrayApp.cs Headset.cs Protocol.cs Hid.cs IconArt.cs || goto :failed
"%CSC%" /nologo /optimize+ /target:exe /out:BarracudaProbe.exe BarracudaProbe.cs Protocol.cs Hid.cs || goto :failed
"%CSC%" /nologo /target:exe %UI% /out:Tests.exe Tests.cs Headset.cs Protocol.cs Hid.cs IconArt.cs || goto :failed
"%~dp0Tests.exe" || goto :failed

echo.
echo Built BarracudaBattery.exe
exit /b 0

:failed
echo.
echo Build failed.
exit /b 1
