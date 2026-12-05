@echo off
echo === Building AngelPet.exe to share with friends ===
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK is not installed. Download: https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)
dotnet publish "%~dp0AngelPet\AngelPet.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o "%~dp0publish"
if errorlevel 1 (
  echo.
  echo Build failed. Take a screenshot of the error and send it over.
  pause
  exit /b 1
)
echo.
echo Done! Your file is at: %~dp0publish\AngelPet.exe
explorer "%~dp0publish"
pause
