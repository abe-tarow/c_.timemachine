@echo off
setlocal
if not exist bin mkdir bin
set CSC=C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" (
    echo Error: C# compiler not found at %CSC%
    exit /b 1
)
"%CSC%" /nologo /target:winexe /optimize+ /out:bin\TimePilot.exe /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll src\Program.cs src\EraConfig.cs src\Entities.cs src\SoundEngine.cs src\GameEngine.cs src\GameRenderer.cs src\MainForm.cs
if errorlevel 1 (
    echo Build failed.
    exit /b 1
)
echo Build succeeded: bin\TimePilot.exe
endlocal
