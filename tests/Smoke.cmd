@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
"%CSC%" /nologo /codepage:65001 /resource:src\checker.py,checker.py /r:System.Numerics.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll /target:winexe /out:SmokeClient.exe src\*.cs
if errorlevel 1 exit /b 1
"%CSC%" /nologo /codepage:65001 /r:System.Numerics.dll /out:VerifyMath.exe src\Sigma.cs tests\VerifyMath.cs
if errorlevel 1 exit /b 1
.\VerifyMath.exe
exit /b %errorlevel%
