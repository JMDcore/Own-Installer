@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%SystemRoot%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "build" mkdir "build"
set "COMMON=/nologo /codepage:65001 /optimize+ /r:System.Web.Extensions.dll"
"%CSC%" %COMMON% /target:exe /out:build\runner.exe /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll src\InstallerSkin.cs src\Recipe.cs src\Engine.cs src\Runner.cs
if errorlevel 1 exit /b 1
set "PACK=/r:System.Drawing.dll /resource:build\runner.exe,runner /resource:src\installer.iss,wizard /resource:src\run.ps1,driver /resource:recursos\skins\arcade.png,skin.arcade /resource:recursos\skins\formal.png,skin.formal /resource:recursos\skins\crypto.png,skin.crypto"
if /i "%~1"=="test" goto test
if not defined OWN_INSTALLER_EDITOR_OUTPUT set "OWN_INSTALLER_EDITOR_OUTPUT=Own-Installer.exe"
"%CSC%" %COMMON% %PACK% /resource:recursos\galeria\classic.png,gallery.classic /resource:recursos\galeria\arcade.png,gallery.arcade /resource:recursos\galeria\formal.png,gallery.formal /resource:recursos\galeria\crypto.png,gallery.crypto /target:winexe /win32icon:recursos\own-installer.ico /win32manifest:src\editor.manifest /out:"%OWN_INSTALLER_EDITOR_OUTPUT%" /r:System.Windows.Forms.dll src\InstallerSkin.cs src\Recipe.cs src\Compiler.cs src\Generation.cs src\EditorLanguage.cs src\Editor.cs src\BuildPanel.cs src\ThemeGallery.cs src\Workspace.cs src\StepDialog.cs
exit /b %errorlevel%
:test
"%CSC%" %COMMON% %PACK% /target:exe /out:build\Smoke.exe /r:Microsoft.CSharp.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll src\InstallerSkin.cs src\Recipe.cs src\Engine.cs src\Compiler.cs src\Generation.cs tests\Smoke.cs
exit /b %errorlevel%

