@echo off
setlocal
cd /d "%~dp0"
set "OUT=%LOCALAPPDATA%\RolcsysTavern"

where dotnet >nul 2>nul
if errorlevel 1 (
  echo The .NET SDK was not found.
  echo Install the .NET 8 SDK from https://dotnet.microsoft.com/download and run build.bat again.
  pause
  exit /b 1
)

echo Closing Rolcsy's Tavern if it is running...
taskkill /im RolcsysTavern.exe /f >nul 2>nul

echo Building...
dotnet build RolcsysTavern.csproj -c Release -o "%OUT%" -nologo -v minimal
if errorlevel 1 (
  echo.
  echo Build failed. Copy the errors above and send them over.
  pause
  exit /b 1
)

echo Starting %OUT%\RolcsysTavern.exe
start "" "%OUT%\RolcsysTavern.exe"
echo Done. The app runs in the tray, next to the clock.
timeout /t 4 >nul
