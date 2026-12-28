rem Hash: 6486f78bf8412240c6e10e7c4027919d: 8e171bda1389bf6a88fbb32757b77fff | e3fe6d057f44794ab6098de4ada86d80: 4f6a086bc020299bc1605cd6b8ac1cde
@echo off
rem Take3 - criado por Takeo. Compila e roda os testes de regressao (nao usa nem altera a pasta dados).
setlocal
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
rem O programa de testes fica na raiz do pacote para achar app\perfis, e e apagado no fim.
set OUT=..\Take3.Testes.tmp.exe
"%CSC%" /nologo /codepage:65001 /target:exe /main:Take3.Testes /out:"%OUT%" ^
  /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll ^
  /reference:System.Web.Extensions.dll src\*.cs testes\*.cs
if errorlevel 1 (echo FALHOU a compilacao. & exit /b 1)
"%OUT%"
set RES=%ERRORLEVEL%
del "%OUT%"
exit /b %RES%
rem Hash: a1acd94f9aa84f55e775a45efebc9cc2: 6db3a0d37641ce96c2ccd86fd5c24af0 | bac953e88f6d79514b0b6fc42eb6f3b7: 43a6da8ce435f585b4e067c2b153bc99
