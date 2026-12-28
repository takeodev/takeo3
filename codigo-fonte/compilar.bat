rem Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde
@echo off
rem Take3 - criado por Takeo. Compila o Take3.exe com o compilador C# que ja vem no Windows (.NET Framework 4.x).
rem Nao precisa instalar nada. Feche o Take3 antes de compilar.
setlocal
set OUT=%~1
if "%OUT%"=="" set OUT=..\Take3.exe
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (echo Compilador do .NET Framework 4 nao encontrado. & exit /b 1)
rem A pasta app vai dentro do executavel, que a recria onde estiver.
set RSP=%TEMP%\take3-recursos-%RANDOM%.rsp
set RAIZ=%CD%\..\
for %%I in ("%RAIZ%.") do set RAIZ=%%~fI\
if exist "%RSP%" del "%RSP%"
setlocal EnableDelayedExpansion
for /f "delims=" %%F in ('dir /s /b /a-d "%RAIZ%app"') do (
  set "F=%%F"
  set "N=!F:%RAIZ%=!"
  if /i not "%%~nxF"=="instalado.json" >>"%RSP%" echo /resource:"!F!",!N!
)
endlocal
"%CSC%" /nologo @"%RSP%" /codepage:65001 /target:winexe /platform:anycpu /optimize+ /out:"%OUT%" ^
  /win32icon:recursos\take3.ico /win32manifest:recursos\Take3.manifest ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  /reference:System.Web.Extensions.dll src\*.cs
set RES=%ERRORLEVEL%
del "%RSP%" 2>nul
if not "%RES%"=="0" (echo. & echo FALHOU a compilacao. & exit /b 1)
echo Gerado: %OUT%
rem Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
