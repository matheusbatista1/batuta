@echo off
rem Builds and runs the unit tests. Needs nothing beyond Windows itself.
setlocal
set "MSBUILD=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\MSBuild.exe"
if not exist "%MSBUILD%" (
  echo MSBuild was not found at "%MSBUILD%". Batuta builds with the .NET Framework 4.8 that ships with Windows 10 and 11.
  exit /b 1
)
"%MSBUILD%" "%~dp0tests\Batuta.Tests\Batuta.Tests.csproj" /nologo /verbosity:minimal /p:Configuration=Release || exit /b 1
"%~dp0artifacts\tests\Batuta.Tests.exe" %*
