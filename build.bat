@echo off
rem Compila o PilotApp usando o compilador C# que ja vem no Windows (.NET Framework 4.x).
rem Nao precisa instalar nada.
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo Compilador C# do .NET Framework 4 nao encontrado.
  pause
  exit /b 1
)
set SPEECH=%WINDIR%\Microsoft.NET\assembly\GAC_MSIL\System.Speech\v4.0_4.0.0.0__31bf3856ad364e35\System.Speech.dll
if not exist bin mkdir bin
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:bin\PilotApp.exe ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:"%SPEECH%" ^
  /recurse:src\*.cs
if errorlevel 1 (
  echo.
  echo *** Falha na compilacao ***
  pause
  exit /b 1
)
copy /y LEIA-ME.md bin\LEIA-ME.md >nul
echo.
echo OK: bin\PilotApp.exe
endlocal
