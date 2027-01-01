@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" exit /b 2
set "FLAGS=/nologo /resource:src\checker.py,checker.py /optimize+ /codepage:65001 /r:System.Numerics.dll /r:System.Net.Http.dll /r:System.Web.Extensions.dll"
"%CSC%" %FLAGS% /target:winexe /out:NexusCore.exe src\*.cs
if errorlevel 1 exit /b 1
"%CSC%" %FLAGS% /target:exe /out:Check.exe /main:Tests src\*.cs tests\Check.cs
if errorlevel 1 exit /b 1
".\Check.exe"
exit /b %errorlevel%
