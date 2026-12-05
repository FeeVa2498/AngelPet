@echo off
echo === Running Angel Pet ===
where dotnet >nul 2>nul
if errorlevel 1 (
  echo .NET 8 SDK is not installed. Download: https://dotnet.microsoft.com/download/dotnet/8.0
  pause
  exit /b 1
)
dotnet run --project "%~dp0AngelPet\AngelPet.csproj" -c Debug
if errorlevel 1 pause
