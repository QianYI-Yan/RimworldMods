@echo off
chcp 65001 >nul
echo ============================================
echo   MoonLightQoL - Build ^& Deploy
echo ============================================
echo.

dotnet build Source\MoonLightQoL\MoonLightQoL.csproj -c Release
if %ERRORLEVEL% NEQ 0 (
    echo.
    echo Build failed.
    if /I not "%MLQ_NO_PAUSE%"=="1" pause
    exit /b 1
)

echo.
echo Build succeeded. Deploying to RimWorld Mods...
set TARGET=D:\app\game\steam\steamapps\common\RimWorld\Mods\MoonLightQoL

if not exist "%TARGET%\Assemblies" mkdir "%TARGET%\Assemblies"
if not exist "%TARGET%\About" mkdir "%TARGET%\About"
if not exist "%TARGET%\Languages" mkdir "%TARGET%\Languages"
if not exist "%TARGET%\Textures" mkdir "%TARGET%\Textures"
if exist "Defs" (
    if not exist "%TARGET%\Defs" mkdir "%TARGET%\Defs"
    xcopy /E /Y /Q /I "Defs\*" "%TARGET%\Defs\"
)

xcopy /Y /Q "Assemblies\MoonLightQoL.dll" "%TARGET%\Assemblies\"
xcopy /E /Y /Q /I "About\*" "%TARGET%\About\"
xcopy /E /Y /Q /I "Languages\*" "%TARGET%\Languages\"
xcopy /E /Y /Q /I "Textures\*" "%TARGET%\Textures\"

if exist "%TARGET%\Source" rd /s /q "%TARGET%\Source"
robocopy "Source" "%TARGET%\Source" /E /XD bin obj /NFL /NDL /NJH /NJS >nul

echo Deployed to %TARGET%
if /I not "%MLQ_NO_PAUSE%"=="1" pause
exit /b 0
