@echo off
setlocal
cd /d "%~dp0"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo .NET 10 SDK was not found.
    echo Install the .NET 10 SDK from https://dotnet.microsoft.com/download/dotnet/10.0
    pause
    exit /b 1
)

echo Restoring packages...
dotnet restore NeonBrowser.csproj
if errorlevel 1 goto failed

echo Building browser...
dotnet publish NeonBrowser.csproj -c Release -r win-x64 --self-contained true
if errorlevel 1 goto failed

echo Publishing search backend...
dotnet publish SearchEngine\src\BrowserSearch.Api\BrowserSearch.Api.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o bin\Release\net10.0-windows\win-x64\publish\search
if errorlevel 1 goto failed

echo.
echo Build complete.
echo Output: bin\Release\net10.0-windows\win-x64\publish\Browser.exe
echo Backend: bin\Release\net10.0-windows\win-x64\publish\search\browsersearch-api.exe
pause
exit /b 0

:failed
echo.
echo Build failed. See the error messages above.
pause
exit /b 1
