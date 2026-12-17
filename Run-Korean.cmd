@echo off
setlocal
set "APP=%~dp0work\ko-only-release-win\poe2pricer.exe"
if not exist "%APP%" (
    echo Missing Korean-only Release: "%APP%"
    exit /b 1
)
if exist "%~dp0.local-dotnet\dotnet.exe" (
    set "DOTNET_ROOT=%~dp0.local-dotnet"
    set "DOTNET_ROOT_X64=%~dp0.local-dotnet"
)
if "%~1"=="" (
    start "" "%APP%"
) else (
    start "" /wait "%APP%" %*
)
exit /b %ERRORLEVEL%
