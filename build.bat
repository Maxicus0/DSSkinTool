@echo off
setlocal
cd /d "%~dp0"
set "GAME=D:\SteamLibrary\steamapps\common\DUNGEON SLASHER"
if not "%~1"=="" set "GAME=%~1"
set "OUT=%GAME%\BepInEx\plugins\SkinTool"

where dotnet >nul 2>nul
if errorlevel 1 (
    echo The .NET SDK was not found. Install .NET SDK 6 or newer.
    goto :fail
)
if not exist "%GAME%\BepInEx\core\BepInEx.Core.dll" (
    echo BepInEx was not found in "%GAME%".
    goto :fail
)
if not exist "%GAME%\BepInEx\interop\Assembly-CSharp.dll" (
    echo Interop files are missing. Start the game once with BepInEx, close it, then run this again.
    goto :fail
)

dotnet build SkinTool.csproj -c Release -p:GameDir="%GAME%"
if errorlevel 1 goto :fail

if not exist "%OUT%" mkdir "%OUT%"
copy /y "bin\Release\net6.0\SkinTool.dll" "%OUT%\" >nul
if errorlevel 1 (
    echo Could not copy the DLL. Close the game and try again.
    goto :fail
)
echo.
echo Installed to "%OUT%".
pause
exit /b 0

:fail
echo.
echo Build failed.
pause
exit /b 1
