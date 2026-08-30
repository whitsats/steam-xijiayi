@echo off
rem Build with the in-box C# compiler (no SDK install needed).
rem Output: SteamXiJiaYi.exe (.NET Framework 4.8 runtime is built into Win10/11)
rem NOTE: keep this file ASCII-only to avoid codepage issues.

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
set FX=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319

"%CSC%" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32icon:app.ico ^
  /out:SteamXiJiaYi.exe ^
  /r:"%FX%\WPF\PresentationCore.dll" ^
  /r:"%FX%\WPF\PresentationFramework.dll" ^
  /r:"%FX%\WPF\WindowsBase.dll" ^
  /r:"%FX%\System.Xaml.dll" ^
  /r:"%FX%\System.dll" ^
  /r:"%FX%\System.Core.dll" ^
  /r:"%FX%\System.Windows.Forms.dll" ^
  /r:"%FX%\System.Drawing.dll" ^
  /r:"%FX%\System.Net.Http.dll" ^
  /r:"%FX%\System.Web.Extensions.dll" ^
  SteamXiJiaYi.cs

if %errorlevel%==0 (echo Build OK: SteamXiJiaYi.exe) else (echo Build FAILED)
