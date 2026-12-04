@echo off
cd /d "%~dp0"
set "screencompiler=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%screencompiler%" /nologo /codepage:65001 /platform:x64 /target:exe /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /out:engine\ScreenBridge.exe engine\ScreenBridge.cs
if errorlevel 1 exit /b 1
"%screencompiler%" /nologo /codepage:65001 /platform:x64 /target:winexe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll /win32icon:ScreenStudio.ico /out:ScreenStudio.exe ScreenStudio.cs Themes.cs Lighting.cs Startup.cs Monitor.cs Scenes.cs SceneEditor.cs
