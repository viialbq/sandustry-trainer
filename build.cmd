@echo off
setlocal
set "ROOT=%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
    echo [ERROR] .NET Framework 4.x not found.
    exit /b 1
)

"%CSC%" /nologo /target:winexe /optimize+ /out:"%ROOT%SandustryTrainer.exe" ^
 /r:System.dll /r:System.Core.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Web.Extensions.dll ^
 /resource:"%ROOT%src\resources\bootstrap.js",bootstrap.js ^
 /resource:"%ROOT%src\resources\gold.js",gold.js ^
 /resource:"%ROOT%src\resources\fluxite.js",fluxite.js ^
 /resource:"%ROOT%src\resources\spawn.js",spawn.js ^
 /resource:"%ROOT%src\resources\tick.js",tick.js ^
 /resource:"%ROOT%src\resources\list_elements.js",list_elements.js ^
 /resource:"%ROOT%src\resources\elements.json",elements.json ^
 "%ROOT%src\Trainer.cs"

if errorlevel 1 (
    echo [ERROR] Build failed.
    exit /b 1
)
echo Built: %ROOT%SandustryTrainer.exe
